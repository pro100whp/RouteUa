import { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Badge, Button, Grid, Group, Stack, Tabs, Text } from '@mantine/core';
import { DateInput } from '@mantine/dates';
import { IconRoute, IconSend } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { PlanningDay } from '../../api/types';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataState } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { formatKg, todayIso } from '../../utils/format';
import { BalanceCard, DayOrders, ExplanationsPanel, PlanMetrics, UnplacedBlock } from './PlanPanels';
import { PlanningMap } from './PlanningMap';
import { RouteCards, type MoveRequest } from './RouteCards';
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
  const [confirm, setConfirm] = useState<'rebuild' | 'dispatch' | null>(null);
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

  // Сервер повертає оновлений день — кладемо його в кеш замість повторного запиту.
  const showDay = (data: PlanningDay) => queryClient.setQueryData(['planning', date], data);
  // Спершу зберегти блок «Хто працює» (якщо змінювали), потім будувати план — алгоритм бере зміни з БД.
  const build = useApiMutation(async () => {
    if (shifts.isDirty) await shifts.save();
    return api<PlanningDay>(`/api/planning/${date}/build`, { method: 'POST' });
  }, {
    invalidate: ['orders'],
    success: 'Маршрути сформовано',
    onSuccess: (data) => { showDay(data); setConfirm(null); setTab('routes'); },
  });
  const saveShifts = useApiMutation(() => shifts.save(), { invalidate: [], success: "Зміни кур'єрів збережено" });
  const dispatch = useApiMutation(() => api<PlanningDay>(`/api/planning/${date}/dispatch`, { method: 'POST' }), {
    invalidate: [],
    success: 'План відправлено кур\'єрам',
    onSuccess: (data) => { showDay(data); setConfirm(null); },
  });
  const move = useApiMutation(
    (m: MoveRequest) => api<PlanningDay>(`/api/planning/stops/${m.stopId}/move`, { method: 'POST', body: { courierId: m.courierId, position: m.position } }),
    { invalidate: [], success: 'Зупинку перенесено, час перераховано', onSuccess: showDay },
  );

  const isDraft = plan?.status === 'Draft';
  const isPast = !!date && date < todayIso();
  const orders = day.data?.orders ?? [];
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
        {isDraft && (
          <Button color="green" leftSection={<IconSend size={16} />} onClick={() => setConfirm('dispatch')}>Відправити кур'єрам</Button>
        )}
        {plan?.status === 'Dispatched' && date === todayIso() && <ReplanButton date={date} routes={plan.routes} />}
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
                        <UnplacedBlock plan={plan} orders={orders} onFocus={showOnMap} />
                        <RouteCards routes={plan.routes} canEdit={isDraft} isMoving={move.isPending} onMove={move.mutate} onFocus={showOnMap} />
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
          message="Поточну чернетку разом з ручними правками буде замінено новим планом."
          confirmLabel="Перебудувати"
          color="blue"
          isLoading={build.isPending}
          onConfirm={() => build.mutate(undefined)}
          onClose={() => setConfirm(null)}
        />
      )}
      {confirm === 'dispatch' && (
        <ConfirmModal
          title="Відправити маршрути кур'єрам?"
          message="Після відправлення план не можна перебудувати чи змінити."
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
