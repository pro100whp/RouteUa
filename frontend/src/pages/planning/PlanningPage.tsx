import { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Affix, Badge, Button, Checkbox, Grid, Group, Loader, Menu, ActionIcon, Paper, Stack, Tabs, Text, Tooltip } from '@mantine/core';
import { DateInput } from '@mantine/dates';
import { IconArrowBackUp, IconDotsVertical, IconRoute, IconSend } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { PlanningDay } from '../../api/types';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataState } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { formatKg, todayIso } from '../../utils/format';
import { BalanceCard, DayOrders, ExplanationsPanel, PlanMetrics } from './PlanPanels';
import { DayDataStatus } from './DayDataStatus';
import { PlanningMap } from './PlanningMap';
import { RefusalDialog } from './PlanDialogs';
import { RouteCards } from './RouteCards';
import { UnplacedBlock } from './UnplacedBlock';
import { usePlanEdits } from './usePlanEdits';
import { ShiftsPanel } from './ShiftsPanel';
import { useShiftsEditor } from './useShiftsEditor';
import { AttentionBlock } from './AttentionBlock';
import { ReplanButton } from './ReplanModal';

const statusLabels = { Draft: 'Чернетка', Dispatched: 'Відправлено кур\'єрам', Completed: 'Завершено' };

// «Планування»: дата → замовлення дня → «Сформувати маршрути» → карта, картки маршрутів, «Чому так», до/після → «Відправити кур'єрам».
export function PlanningPage() {
  const [date, setDate] = useState<string | null>(todayIso());
  const [tab, setTab] = useState<string | null>('routes');
  const [focus, setFocus] = useState<{ orderId: number; at: number } | null>(null);
  const [confirm, setConfirm] = useState<'rebuild' | 'dispatch' | 'recall' | null>(null);
  const [resetManual, setResetManual] = useState(false);
  const [isRefreshingLight, setIsRefreshingLight] = useState(false);
  const queryClient = useQueryClient();

  const shifts = useShiftsEditor(date);
  // Поки кур'єри їздять (план відправлено) — оновлюємо раз на хвилину: статуси зупинок і позиції кур'єрів.
  const day = useQuery({
    queryKey: ['planning', date],
    queryFn: () => api<PlanningDay>(`/api/planning/${date}`),
    enabled: !!date,
    refetchInterval: (query) => (query.state.data?.plan?.status === 'Dispatched' ? 60_000 : false),
  });
  const plan = day.data?.plan ?? null;
  const edits = usePlanEdits(date, day.data);

  // Сервер повертає оновлений день — кладемо його в кеш замість повторного запиту.
  const showDay = (data: PlanningDay) => queryClient.setQueryData(['planning', date], data);
  // Спершу зберегти блок «Хто працює» (якщо змінювали), потім будувати план — алгоритм бере зміни з БД.
  // Графіки світла, старші за 6 год, оновлюємо перед розрахунком; джерело не відповіло — плануємо з тим, що є (банер це покаже).
  const build = useApiMutation(async () => {
    if (shifts.isDirty) await shifts.save();
    if (day.data?.light.canRefresh) {
      setIsRefreshingLight(true);
      await api(`/api/outages/${date}/refresh?auto=true`, { method: 'POST' }).catch(() => undefined);
      setIsRefreshingLight(false);
    }
    return api<PlanningDay>(`/api/planning/${date}/build?resetManual=${resetManual}`, { method: 'POST' });
  }, {
    invalidate: ['orders', 'outages'],
    success: 'Маршрути сформовано',
    onSuccess: (data) => { showDay(data); setConfirm(null); setResetManual(false); setTab('routes'); },
  });
  const saveShifts = useApiMutation(() => shifts.save(), { invalidate: [], success: "Зміни кур'єрів збережено" });
  const dispatch = useApiMutation(() => api<PlanningDay>(`/api/planning/${date}/dispatch`, { method: 'POST' }), {
    invalidate: [],
    success: 'План відправлено кур\'єрам',
    onSuccess: (data) => { showDay(data); setConfirm(null); },
  });
  const recall = useApiMutation(() => api<PlanningDay>(`/api/planning/${date}/recall`, { method: 'POST' }), {
    invalidate: [],
    success: 'План знову чернетка — кур\'єри його не бачать, маршрути можна змінювати',
    onSuccess: (data) => { showDay(data); setConfirm(null); },
  });

  const isDraft = plan?.status === 'Draft';
  const isPast = !!date && date < todayIso();
  const orders = day.data?.orders ?? [];
  const decisions = day.data?.decisions.length ?? 0;
  const showOnMap = (orderId: number) => setFocus({ orderId, at: Date.now() });

  return (
    <Stack gap="md">
      <PageHeader title="Планування">
        {plan && <Badge size="lg" variant="light" color={isDraft ? 'blue' : 'green'}>{statusLabels[plan.status]}</Badge>}
        <Button
          leftSection={<IconRoute size={16} />}
          variant={plan ? 'default' : 'filled'}
          disabled={!day.data || orders.length === 0 || isPast || (plan != null && !isDraft) || shifts.hasErrors}
          loading={build.isPending}
          onClick={() => (plan ? setConfirm('rebuild') : build.mutate(undefined))}
        >
          {plan ? 'Перебудувати' : 'Сформувати маршрути'}
        </Button>
        {isDraft && plan.undoAction && (
          <Tooltip label={`Скасувати: ${plan.undoAction}`} multiline maw={320}>
            <Button variant="default" leftSection={<IconArrowBackUp size={16} />} loading={edits.isBusy} onClick={edits.undo}>Скасувати останню дію</Button>
          </Tooltip>
        )}
        {isDraft && (
          <Button color="green" leftSection={<IconSend size={16} />} onClick={() => setConfirm('dispatch')}>Відправити кур'єрам</Button>
        )}
        {plan?.status === 'Dispatched' && date === todayIso() && <ReplanButton date={date} routes={plan.routes} />}
        {plan?.status === 'Dispatched' && !isPast && (
          <Menu position="bottom-end">
            <Menu.Target><ActionIcon variant="default" size="lg" aria-label="Інші дії з планом"><IconDotsVertical size={16} /></ActionIcon></Menu.Target>
            <Menu.Dropdown>
              <Menu.Item leftSection={<IconArrowBackUp size={14} />} onClick={() => setConfirm('recall')}>Повернути в чернетку</Menu.Item>
            </Menu.Dropdown>
          </Menu>
        )}
      </PageHeader>

      <Group align="flex-end">
        <DateInput label="Дата" value={date} onChange={setDate} valueFormat="DD.MM.YYYY" w={150} />
        <Text size="sm" c="dimmed" pb={6}>
          Замовлень: {orders.length} · {formatKg(orders.reduce((sum, o) => sum + o.totalWeightKg, 0))}
          {plan ? ` · маршрутів: ${plan.routes.length}` : ''}
        </Text>
      </Group>

      <AttentionBlock />

      <DataState isLoading={day.isLoading} error={day.error} isEmpty={!day.data}>
        {day.data && (
          <>
            {date && !shifts.isLoading && (
              <ShiftsPanel editor={shifts} date={date} disabled={isPast} isSaving={saveShifts.isPending} onSave={() => saveShifts.mutate(undefined)} />
            )}
            <DayDataStatus day={day.data} />
            {plan && <PlanMetrics plan={plan} />}
            {plan && <BalanceCard plan={plan} />}
            <Grid>
              <Grid.Col span={{ base: 12, lg: 7 }} mih={560}>
                <PlanningMap day={day.data} focus={focus} />
              </Grid.Col>
              <Grid.Col span={{ base: 12, lg: 5 }}>
                <Tabs value={tab} onChange={setTab}>
                  <Tabs.List mb="sm">
                    <Tabs.Tab value="routes">Маршрути{plan ? ` (${plan.routes.length})` : ''}</Tabs.Tab>
                    <Tabs.Tab value="why" disabled={!plan}>Чому так</Tabs.Tab>
                    <Tabs.Tab value="orders">Замовлення дня ({orders.length})</Tabs.Tab>
                  </Tabs.List>
                  <Tabs.Panel value="routes">
                    {plan ? (
                      <Stack gap="sm">
                        <UnplacedBlock day={day.data} edits={edits} onFocus={showOnMap} />
                        <RouteCards day={day.data} edits={edits} onFocus={showOnMap} />
                      </Stack>
                    ) : (
                      <Text c="dimmed" ta="center" p="md">
                        {orders.length === 0 ? 'На цю дату замовлень немає.' : 'План ще не сформовано — натисніть «Сформувати маршрути».'}
                      </Text>
                    )}
                  </Tabs.Panel>
                  <Tabs.Panel value="why">{plan && <ExplanationsPanel explanations={plan.explanations} onFocus={showOnMap} />}</Tabs.Panel>
                  <Tabs.Panel value="orders"><DayOrders orders={orders} onFocus={showOnMap} /></Tabs.Panel>
                </Tabs>
              </Grid.Col>
            </Grid>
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
          onConfirm={() => build.mutate(undefined)}
          onClose={() => setConfirm(null)}
        >
          {decisions > 0 && (
            <Checkbox checked={resetManual} onChange={(e) => setResetManual(e.currentTarget.checked)}
              label="Забути мої рішення — хай алгоритм вирішує все сам" />
          )}
        </ConfirmModal>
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
          color="green"
          isLoading={dispatch.isPending}
          onConfirm={() => dispatch.mutate(undefined)}
          onClose={() => setConfirm(null)}
        />
      )}
    </Stack>
  );
}
