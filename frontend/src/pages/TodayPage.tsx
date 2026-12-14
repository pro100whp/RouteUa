import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Badge, Button, Card, Grid, Group, Progress, Stack, Text, Tooltip } from '@mantine/core';
import { IconRoute } from '@tabler/icons-react';
import { api, errorText } from '../api/client';
import type { DatabaseHealth, PlanningDay, PlanRoute } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { DataState } from '../components/DataState';
import { EmptyState } from '../components/EmptyState';
import { PageHeader } from '../components/PageHeader';
import { formatDate, plural, todayIso } from '../utils/format';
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
  const orders = day.data?.orders.filter((o) => o.statusCode !== 'Cancelled').length ?? 0;
  const isSent = plan != null && plan.status !== 'Draft';

  return (
    <Stack>
      <PageHeader title="Сьогодні">
        {plan?.status === 'Dispatched' && <ReplanButton date={date} routes={plan.routes} />}
        <SystemBadge />
      </PageHeader>
      <Text c="dimmed">Вітаємо, {user?.fullName}! Маршрути на {formatDate(date)}.</Text>

      <DataState isLoading={day.isLoading} error={day.error} isEmpty={!day.data}>
        {day.data && !isSent && (
          <EmptyState icon={<IconRoute size={24} />}
            title={plan ? 'Маршрути складено, але кур\'єри їх ще не бачать' : orders === 0 ? 'На сьогодні замовлень немає' : 'Маршрути на сьогодні ще не складено'}
            text={plan
              ? 'План — чернетка. Перевірте його й натисніть «Відправити кур\'єрам»: тут з\'явиться карта і хід доставок.'
              : orders === 0
                ? 'Додайте замовлення — вручну або з файлу Excel.'
                : `Чекають на розподіл: ${orders} ${plural(orders, 'замовлення', 'замовлення', 'замовлень')}. Відкрийте «Планування» і натисніть «Сформувати маршрути».`}>
            <Button component={Link} to={!plan && orders === 0 ? '/orders' : '/planning'} size="sm">{!plan && orders === 0 ? 'До замовлень' : 'До планування'}</Button>
          </EmptyState>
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
        {route.lastPosition ? `📍 позиція ${ago(route.lastPosition.recordedAt)}` : 'Де кур\'єр — невідомо: геолокацію в його телефоні не ввімкнено'}
      </Text>
    </Card>
  );
}

// Чи працює система — маленьким значком (перевіряємо базу даних раз на 15 с).
function SystemBadge() {
  // Без повторів усередині запиту: невдача видна одразу, а перевірка повторюється сама раз на 15 с.
  const health = useQuery({ queryKey: ['health-db'], queryFn: () => api<DatabaseHealth>('/api/health/db'), retry: false, refetchInterval: 15_000 });
  if (health.isPending) return <Badge color="gray" variant="light">Перевіряємо зв'язок…</Badge>;
  if (health.isError) {
    return (
      <Tooltip multiline w={280} label={`Дані тимчасово недоступні: ${errorText(health.error)} Пробуємо знову кожні 15 секунд — нічого натискати не треба.`}>
        <Badge color="red" tabIndex={0}>Немає зв'язку з базою даних</Badge>
      </Tooltip>
    );
  }
  return <Badge color="green" variant="light">Система працює</Badge>;
}
