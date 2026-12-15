import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Affix, Badge, Button, Checkbox, Group, Loader, Menu, ActionIcon, Paper, ScrollArea, Stack, Tabs, Text, Tooltip } from '@mantine/core';
import { IconArrowBackUp, IconDotsVertical, IconRestore, IconRoute, IconSend } from '@tabler/icons-react';
import { api, ApiError } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { PlanningDay } from '../../api/types';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataState } from '../../components/DataState';
import { EmptyState } from '../../components/EmptyState';
import { PageHeader } from '../../components/PageHeader';
import { useWorkDate } from '../../layouts/workDate';
import { formatDate, formatKg, plural, todayIso } from '../../utils/format';
import { BalanceWarning, DayOrders, ExplanationsPanel, PlanMetrics } from './PlanPanels';
import { DayDataStatus } from './DayDataStatus';
import { PlanningMap } from './PlanningMap';
import { RefusalDialog } from './PlanDialogs';
import { RouteCards } from './RouteCards';
import { Timeline } from './Timeline';
import { UnplacedBlock } from './UnplacedBlock';
import { usePlanEdits } from './usePlanEdits';
import { ShiftsPanel } from './ShiftsPanel';
import { useShiftsEditor } from './useShiftsEditor';
import { ReplanButton } from './ReplanModal';
import { PlanStateDialog } from './PlanStateDialog';

const statuses = {
  Draft: { label: 'Чернетка', color: 'gray', hint: 'Кур\'єри ще не бачать цих маршрутів. Перевірте їх і натисніть «Відправити кур\'єрам».' },
  Dispatched: { label: 'Відправлено', color: 'green', hint: 'Маршрути вже в телефонах кур\'єрів. Щоб щось змінити: доки ніхто не почав маршрут — «Повернути в чернетку», після — «Перепланувати залишок дня».' },
  Completed: { label: 'Завершено', color: 'indigo', hint: 'Усі кур\'єри закінчили маршрути. Підсумки — на сторінці «Звіти».' },
};

// Що вийшло після «Сформувати маршрути» — людською мовою.
function builtMessage({ plan }: PlanningDay) {
  if (!plan) return 'Маршрути сформовано';
  const placed = plan.routes.reduce((sum, r) => sum + r.stops.length, 0);
  const left = plan.unplacedOrderIds.length;
  return `Маршрути сформовано: ${plan.routes.length} ${plural(plan.routes.length, 'кур\'єр повезе', 'кур\'єри повезуть', 'кур\'єрів повезуть')} ${placed} ${plural(placed, 'замовлення', 'замовлення', 'замовлень')}.` +
    (left > 0 ? ` Не розміщено: ${left} — причини й дії угорі вкладки «Маршрути».` : ' Розміщено все.');
}

// «Планування» — робоче місце диспетчера: угорі підсумок, ліворуч картки маршрутів, праворуч карта, внизу часова шкала дня.
// Замовлення дня → «Сформувати маршрути» → ручні правки → «Відправити кур'єрам». Дата — у верхній панелі.
export function PlanningPage() {
  const { date } = useWorkDate();
  const [tab, setTab] = useState<string | null>('routes');
  const [focus, setFocus] = useState<{ orderId: number; at: number } | null>(null);
  const [confirm, setConfirm] = useState<'rebuild' | 'recall-rebuild' | 'dispatch' | 'recall' | 'demo-reset' | null>(null);
  const [conflict, setConflict] = useState<string | null>(null);   // «План уже відправлено…» — показуємо діалогом з діями
  const [resetManual, setResetManual] = useState(false);
  const [isRefreshingLight, setIsRefreshingLight] = useState(false);
  const queryClient = useQueryClient();

  const shifts = useShiftsEditor(date);
  // Поки кур'єри їздять (план відправлено) — оновлюємо раз на хвилину: статуси зупинок і позиції кур'єрів.
  const day = useQuery({
    queryKey: ['planning', date],
    queryFn: () => api<PlanningDay>(`/api/planning/${date}`),
    refetchInterval: (query) => (query.state.data?.plan?.status === 'Dispatched' ? 60_000 : false),
    refetchOnWindowFocus: true,   // план могли відправити з іншої вкладки — статус на сторінці має бути свіжим
  });
  // Демо-режим (запуск для розробки або DEMO_MODE=true): у меню «⋯» з'являється «Скинути день (демо)».
  const demoMode = useQuery({ queryKey: ['demo-mode'], queryFn: () => api<boolean>('/api/auth/demo-mode'), staleTime: Infinity });
  const plan = day.data?.plan ?? null;
  const edits = usePlanEdits(date, day.data);

  // Сервер повертає оновлений день — кладемо його в кеш замість повторного запиту.
  const showDay = (data: PlanningDay) => queryClient.setQueryData(['planning', date], data);
  // 409 від сервера (план уже відправлено / кур'єри вже виїхали) означає, що сторінка показувала застарілий стан:
  // перезавантажуємо день і замість помилки показуємо діалог з тим, що можна зробити.
  // Інша помилка (наприклад, відповідь не дійшла за час очікування) — теж перечитуємо день: дія могла виконатись на сервері.
  const handleConflict = (error: unknown) => {
    void day.refetch();
    if (!(error instanceof ApiError) || error.status !== 409) return false;
    setConfirm(null);
    setConflict(error.message);
    return true;
  };
  // Спершу зберегти блок «Хто працює» (якщо змінювали), потім будувати план — алгоритм бере зміни з БД.
  // Графіки світла, старші за 6 год, оновлюємо перед розрахунком; джерело не відповіло — плануємо з тим, що є (банер це покаже).
  // recallFirst — план уже відправлено: спершу повернути його в чернетку («Повернути в чернетку і перебудувати?»).
  const build = useApiMutation(async ({ recallFirst }: { recallFirst: boolean }) => {
    if (recallFirst) await api(`/api/planning/${date}/recall`, { method: 'POST' });
    if (shifts.isDirty) await shifts.save();
    if (day.data?.light.canRefresh) {
      setIsRefreshingLight(true);
      await api(`/api/outages/${date}/refresh?auto=true`, { method: 'POST' }).catch(() => undefined);
      setIsRefreshingLight(false);
    }
    return api<PlanningDay>(`/api/planning/${date}/build?resetManual=${resetManual}`, { method: 'POST' });
  }, {
    invalidate: ['orders', 'outages'],
    success: builtMessage,
    onSuccess: (data) => { showDay(data); setConfirm(null); setConflict(null); setResetManual(false); setTab('routes'); },
    onError: handleConflict,
  });
  const saveShifts = useApiMutation(() => shifts.save(), { invalidate: [], success: "Зміни кур'єрів збережено" });
  const dispatch = useApiMutation(() => api<PlanningDay>(`/api/planning/${date}/dispatch`, { method: 'POST' }), {
    invalidate: [],
    success: (data) => ({
      text: `Маршрути відправлено: їх бачать кур'єри (${data.plan?.routes.length ?? 0}), клієнти отримують час доставки.`,
      link: { to: '/', label: 'Стежити за доставкою' },
    }),
    onSuccess: (data) => { showDay(data); setConfirm(null); },
    onError: handleConflict,
  });
  const recall = useApiMutation(() => api<PlanningDay>(`/api/planning/${date}/recall`, { method: 'POST' }), {
    invalidate: [],
    success: 'План знову чернетка — кур\'єри його не бачать, маршрути можна змінювати',
    onSuccess: (data) => { showDay(data); setConfirm(null); setConflict(null); },
    onError: handleConflict,
  });
  const demoReset = useApiMutation(() => api<PlanningDay>(`/api/planning/${date}/demo-reset`, { method: 'POST' }), {
    invalidate: ['orders', 'reports'],
    success: 'День скинуто: план, маршрути, статуси доставок і виплати видалено, замовлення знову «Нові»',
    onSuccess: (data) => { showDay(data); setConfirm(null); setTab('routes'); },
  });

  const isDraft = plan?.status === 'Draft';
  const isDispatched = plan?.status === 'Dispatched';
  // Перебудувати можна чернетку, а відправлений план — лише доки ніхто з кур'єрів не почав маршрут (спершу повернемо в чернетку).
  const canRebuild = plan == null || isDraft || (isDispatched && plan.canRecall);
  const isPast = date < todayIso();
  const orders = day.data?.orders ?? [];
  const decisions = day.data?.decisions.length ?? 0;
  const showOnMap = (orderId: number) => setFocus({ orderId, at: Date.now() });

  return (
    <Stack gap="sm">
      <PageHeader title="Планування">
        <Text size="sm" c="dimmed">
          {orders.length} {plural(orders.length, 'замовлення', 'замовлення', 'замовлень')} · {formatKg(orders.reduce((sum, o) => sum + o.totalWeightKg, 0))}
        </Text>
        {plan && (
          <Tooltip label={statuses[plan.status].hint} multiline w={300}>
            <Badge size="lg" variant="light" color={statuses[plan.status].color} tabIndex={0}>{statuses[plan.status].label}</Badge>
          </Tooltip>
        )}
        <Button
          leftSection={<IconRoute size={16} />}
          variant={plan ? 'default' : 'filled'}
          disabled={!day.data || orders.length === 0 || isPast || !canRebuild || shifts.hasErrors}
          loading={build.isPending}
          onClick={() => (isDispatched ? setConfirm('recall-rebuild') : plan ? setConfirm('rebuild') : build.mutate({ recallFirst: false }))}
        >
          {plan ? 'Перебудувати' : 'Сформувати маршрути'}
        </Button>
        {isDraft && plan.undoAction && (
          <Tooltip label={`Скасувати: ${plan.undoAction}`} multiline maw={320}>
            <Button variant="default" leftSection={<IconArrowBackUp size={16} />} loading={edits.isBusy} onClick={edits.undo}>Скасувати останню дію</Button>
          </Tooltip>
        )}
        {isDraft && (
          <Button leftSection={<IconSend size={16} />} onClick={() => setConfirm('dispatch')}>Відправити кур'єрам</Button>
        )}
        {/* Відправлений план: доки ніхто не почав маршрут — повернути в чернетку; після — лише перепланувати залишок дня */}
        {isDispatched && !isPast && plan.canRecall && (
          <Button variant="default" leftSection={<IconArrowBackUp size={16} />} onClick={() => setConfirm('recall')}>Повернути в чернетку</Button>
        )}
        {isDispatched && !plan.canRecall && date === todayIso() && <ReplanButton date={date} routes={plan.routes} />}
        {demoMode.data && (
          <Menu position="bottom-end">
            <Menu.Target><ActionIcon variant="default" size={36} aria-label="Інші дії з планом"><IconDotsVertical size={16} /></ActionIcon></Menu.Target>
            <Menu.Dropdown>
              <Menu.Item color="red" leftSection={<IconRestore size={14} />} onClick={() => setConfirm('demo-reset')}>Скинути день (демо)</Menu.Item>
            </Menu.Dropdown>
          </Menu>
        )}
      </PageHeader>

      <DataState isLoading={day.isLoading} error={day.error} isEmpty={!day.data}>
        {day.data && (
          <>
            <DayDataStatus day={day.data} />
            {plan && <PlanMetrics plan={plan} />}
            {/* Карта й шкала займають решту екрана (усе разом видно без прокрутки): прокручується лише список ліворуч */}
            <div style={{ display: 'flex', gap: 12, height: `calc(100dvh - ${plan ? 292 : 174}px)`, minHeight: 560 }}>
              <Paper withBorder w={384} style={{ flexShrink: 0, display: 'flex', flexDirection: 'column', overflow: 'hidden' }}>
                <Tabs value={tab} onChange={setTab} display="flex" style={{ flexDirection: 'column', minHeight: 0, flex: 1 }}
                  styles={{ tab: { paddingInline: 9, fontSize: 13 } }}>
                  <Tabs.List>
                    <Tabs.Tab value="routes">Маршрути</Tabs.Tab>
                    <Tabs.Tab value="shifts">Хто працює</Tabs.Tab>
                    <Tabs.Tab value="why" disabled={!plan}>Чому так</Tabs.Tab>
                    <Tabs.Tab value="orders">Замовлення</Tabs.Tab>
                  </Tabs.List>
                  <ScrollArea style={{ flex: 1 }} type="auto" scrollbars="y" offsetScrollbars="present">
                    <Tabs.Panel value="routes" p="sm">
                      {plan ? (
                        <Stack gap="sm">
                          <UnplacedBlock day={day.data} edits={edits} onFocus={showOnMap} />
                          <BalanceWarning plan={plan} canEdit={edits.canEdit} />
                          <RouteCards day={day.data} edits={edits} onFocus={showOnMap} />
                        </Stack>
                      ) : (
                        <EmptyState icon={<IconRoute size={24} />}
                          title={orders.length === 0 ? `На ${formatDate(day.data.date)} замовлень немає` : 'Маршрутів ще немає'}
                          text={orders.length === 0
                            ? 'Немає чого розподіляти: виберіть іншу дату у верхній панелі або додайте замовлення.'
                            : isPast ? 'Цей день уже минув, тому скласти маршрути не можна.' : 'Перевірте, хто працює, і натисніть «Сформувати маршрути» угорі сторінки.'}>
                          {orders.length === 0
                            ? <Button size="xs" variant="light" component={Link} to="/orders">До замовлень</Button>
                            : !isPast && <Button size="xs" variant="light" onClick={() => setTab('shifts')}>Перевірити, хто працює</Button>}
                        </EmptyState>
                      )}
                    </Tabs.Panel>
                    <Tabs.Panel value="shifts" p="sm">
                      {!shifts.isLoading && <ShiftsPanel editor={shifts} disabled={isPast} isSaving={saveShifts.isPending} onSave={() => saveShifts.mutate(undefined)} />}
                    </Tabs.Panel>
                    <Tabs.Panel value="why" p="sm">{plan && <ExplanationsPanel explanations={plan.explanations} onFocus={showOnMap} />}</Tabs.Panel>
                    <Tabs.Panel value="orders" p="sm"><DayOrders orders={orders} onFocus={showOnMap} /></Tabs.Panel>
                  </ScrollArea>
                </Tabs>
              </Paper>
              <div style={{ flex: 1, minWidth: 0, display: 'flex', flexDirection: 'column', gap: 12 }}>
                <div style={{ flex: 1, minHeight: 0 }}><PlanningMap day={day.data} focus={focus} minHeight={240} /></div>
                {plan && <Timeline day={day.data} edits={edits} onFocus={showOnMap} />}
              </div>
            </div>
          </>
        )}
      </DataState>

      {confirm === 'rebuild' && (
        <ConfirmModal
          title="Перебудувати маршрути?"
          message={decisions > 0
            ? `Алгоритм складе маршрути заново. Ваші рішення щодо ${decisions} замовлень (закріплений кур'єр, «нести пішки», «прибрано») він збереже.`
            : 'Алгоритм складе маршрути заново. Порядок зупинок, змінений вручну, не збережеться.'}
          confirmLabel="Перебудувати"
          color="blue"
          isLoading={build.isPending}
          onConfirm={() => build.mutate({ recallFirst: false })}
          onClose={() => setConfirm(null)}
        >
          {decisions > 0 && (
            <Checkbox checked={resetManual} onChange={(e) => setResetManual(e.currentTarget.checked)}
              label="Забути мої рішення — хай алгоритм вирішує все сам" />
          )}
        </ConfirmModal>
      )}
      {confirm === 'recall-rebuild' && (
        <ConfirmModal
          title="Повернути в чернетку і перебудувати?"
          message="План уже відправлено кур'єрам. Його буде повернуто в чернетку (кур'єри перестануть бачити маршрути) і складено заново. Потім перевірте маршрути й натисніть «Відправити кур'єрам» — клієнти отримають новий час доставки."
          confirmLabel="Повернути і перебудувати"
          color="blue"
          isLoading={build.isPending}
          onConfirm={() => build.mutate({ recallFirst: true })}
          onClose={() => setConfirm(null)}
        />
      )}
      {confirm === 'demo-reset' && (
        <ConfirmModal
          title={`Скинути день ${formatDate(date)}? (демо)`}
          message="Буде видалено план, маршрути, статуси доставок, позиції кур'єрів і виплати на цю дату, а також повторні спроби, створені з цих замовлень. Усі замовлення дня знову стануть «Новими». Скасувати це не можна."
          confirmLabel="Скинути день"
          isLoading={demoReset.isPending}
          onConfirm={() => demoReset.mutate(undefined)}
          onClose={() => setConfirm(null)}
        />
      )}
      {conflict && (
        <PlanStateDialog
          message={conflict}
          day={day.data}
          isBusy={recall.isPending || build.isPending}
          onRecall={() => recall.mutate(undefined)}
          onRecallAndRebuild={() => build.mutate({ recallFirst: true })}
          onClose={() => setConflict(null)}
        />
      )}
      {confirm === 'recall' && (
        <ConfirmModal
          title="Повернути план у чернетку?"
          message="Кур'єри перестануть бачити маршрути, доки ви не відправите план знову. Можливо лише до виїзду першого кур'єра. Клієнти, яким уже надіслано час доставки, отримають нове повідомлення після повторного відправлення."
          confirmLabel="Повернути в чернетку"
          color="blue"
          isLoading={recall.isPending}
          onConfirm={() => recall.mutate(undefined)}
          onClose={() => setConfirm(null)}
        />
      )}
      {build.isPending && (
        <Affix position={{ bottom: 24, left: '50%' }} style={{ transform: 'translateX(-50%)' }}>
          <Paper withBorder shadow="md" px="md" py="sm">
            <Group gap="sm"><Loader size="sm" /><Text size="sm">{isRefreshingLight ? 'Оновлюю графіки світла…' : 'Складаю маршрути…'}</Text></Group>
          </Paper>
        </Affix>
      )}
      <RefusalDialog edits={edits} />
      {confirm === 'dispatch' && (
        <ConfirmModal
          title="Відправити маршрути кур'єрам?"
          message="Кур'єри побачать маршрути в телефоні, а клієнти отримають час доставки. Змінити план можна буде лише через «Повернути в чернетку» (до виїзду) або «Перепланувати залишок дня»."
          confirmLabel="Відправити"
          color="indigo"
          isLoading={dispatch.isPending}
          onConfirm={() => dispatch.mutate(undefined)}
          onClose={() => setConfirm(null)}
        />
      )}
    </Stack>
  );
}
