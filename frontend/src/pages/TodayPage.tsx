import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Alert, Badge, Button, Card, Grid, Group, Progress, Stack, Text, Title } from '@mantine/core';
import { api, errorText } from '../api/client';
import type { DatabaseHealth, PlanningDay, PlanRoute } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { DataState } from '../components/DataState';
import { formatDate, todayIso } from '../utils/format';
import { PlanningMap } from './planning/PlanningMap';
import { CourierMenu, DropNote } from './planning/DropCourier';
import { ReplanButton } from './planning/ReplanModal';
import { ago, courierColor, routeProgress } from './planning/planningUtils';

// «Сьогодні» — стартова сторінка диспетчера/власника: як ідуть маршрути дня
// (статуси зупинок, остання позиція кур'єрів на карті) і стан системи. Оновлюється сама кожні 15 с.
export function TodayPage() {
  const { user } = useAuth();
  const date = todayIso();
  const [focus, setFocus] = useState<{ orderId: number; at: number } | null>(null);
  const day = useQuery({
    queryKey: ['planning', date],
    queryFn: () => api<PlanningDay>(`/api/planning/${date}`),
    refetchInterval: 15_000,
  });
  const plan = day.data?.plan ?? null;
  const isSent = plan != null && plan.status !== 'Draft';

  return (
    <Stack>
      <Group justify="space-between">
        <Title order={2}>Вітаємо, {user?.fullName}!</Title>
        <Group gap="sm">
          {plan?.status === 'Dispatched' && <ReplanButton date={date} routes={plan.routes} />}
          <DatabaseBadge />
        </Group>
      </Group>
      <Text c="dimmed">Маршрути на {formatDate(date)}</Text>

      <DataState isLoading={day.isLoading} error={day.error} isEmpty={!day.data}>
        {day.data && !isSent && (
          <Alert color="blue">
            {plan ? 'План на сьогодні ще чернетка — кур\'єри його не бачать.' : 'План на сьогодні ще не сформовано.'}{' '}
            <Button component={Link} to="/planning" size="xs" variant="light" ml="sm">До планування</Button>
          </Alert>
        )}
        {day.data && isSent && (
          <Grid>
            <Grid.Col span={{ base: 12, lg: 8 }} mih={560}>
              <PlanningMap day={day.data} focus={focus} />
            </Grid.Col>
            <Grid.Col span={{ base: 12, lg: 4 }}>
              <Stack gap="sm">
                {plan.routes.map((route) => (
                  <CourierProgress key={route.id} route={route} date={date} color={courierColor(route.courierId)}
                    onFocus={() => {
                      const next = route.stops.find((s) => s.statusCode === 'Planned' || s.statusCode === 'Arrived' || s.statusCode === 'InDelivery') ?? route.stops.at(-1);
                      if (next) setFocus({ orderId: next.orderId, at: Date.now() });
                    }} />
                ))}
              </Stack>
            </Grid.Col>
          </Grid>
        )}
      </DataState>
    </Stack>
  );
}

// Картка кур'єра: прогрес «5 з 12», доставлено / не вдалося, коли була остання позиція.
function CourierProgress({ route, date, color, onFocus }: { route: PlanRoute; date: string; color: string; onFocus: () => void }) {
  const progress = routeProgress(route.stops);
  return (
    <Card withBorder padding="sm" style={{ cursor: 'pointer' }} onClick={onFocus}>
      <Group justify="space-between" wrap="nowrap">
        <Group gap={8} wrap="nowrap">
          <div style={{ width: 12, height: 12, borderRadius: '50%', background: color }} />
          <Text fw={600}>{route.courierName}</Text>
        </Group>
        <Group gap={4} wrap="nowrap">
          {route.actualEnd
            ? <Badge color="green" variant="light">Завершено</Badge>
            : !route.dropNote && <Badge color={route.actualStart ? 'blue' : 'gray'} variant="light">{route.actualStart ? 'В дорозі' : 'Ще не почав'}</Badge>}
          {!route.actualEnd && !route.dropNote && <CourierMenu date={date} route={route} />}
        </Group>
      </Group>
      <DropNote route={route} date={date} />
      <Text size="sm" mt={6}>{progress.done} з {progress.total} · доставлено {progress.delivered}{progress.failed ? ` · не вдалося ${progress.failed}` : ''}</Text>
      <Progress.Root size="md" mt={4}>
        <Progress.Section value={(progress.delivered / Math.max(progress.total, 1)) * 100} color="green" />
        <Progress.Section value={(progress.failed / Math.max(progress.total, 1)) * 100} color="red" />
      </Progress.Root>
      <Text size="xs" c="dimmed" mt={4}>
        {route.lastPosition ? `📍 позиція ${ago(route.lastPosition.recordedAt)}` : 'Позиція невідома (геолокацію не ввімкнено)'}
      </Text>
    </Card>
  );
}

// Стан бази даних — маленьким значком (раніше це була вся сторінка).
function DatabaseBadge() {
  // Без повторів усередині запиту: невдача видна одразу, а перевірка повторюється сама раз на 15 с.
  const health = useQuery({ queryKey: ['health-db'], queryFn: () => api<DatabaseHealth>('/api/health/db'), retry: false, refetchInterval: 15_000 });
  if (health.isPending) return <Badge color="gray">БД: підключення…</Badge>;
  if (health.isError) return <Badge color="red" title={errorText(health.error)}>БД недоступна — перевіряємо знову</Badge>;
  return <Badge color="green" variant="light">БД працює · замовлень {health.data?.ordersCount ?? 0}</Badge>;
}
