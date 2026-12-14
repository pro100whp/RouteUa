import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Badge, Button, Group, Paper, Progress, ScrollArea, SimpleGrid, Stack, Text, Tooltip, UnstyledButton } from '@mantine/core';
import { IconAlertTriangle, IconCash, IconPackage, IconRoute, IconTruck } from '@tabler/icons-react';
import dayjs from 'dayjs';
import { api, errorText } from '../../api/client';
import type { DatabaseHealth, PlanningDay, PlanRoute, RoutePlan } from '../../api/types';
import { CourierAvatar } from '../../components/CourierAvatar';
import { DataState } from '../../components/DataState';
import { EmptyState } from '../../components/EmptyState';
import { PageHeader } from '../../components/PageHeader';
import { StatCard } from '../../components/StatCard';
import { num, plural, todayIso } from '../../utils/format';
import { CourierMenu, DropNote } from '../planning/DropCourier';
import { ago, clock, routeProgress } from '../planning/planningUtils';
import { PlanningMap } from '../planning/PlanningMap';
import { ReplanButton } from '../planning/ReplanModal';
import { dayFeed } from './dayFeed';

// «Сьогодні» — стартова сторінка диспетчера/власника: 4 головні числа, карта з кур'єрами, хід маршрутів і стрічка подій.
// Оновлюється сама кожні 15 с.
export function TodayPage() {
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
  const showOnMap = (orderId: number) => setFocus({ orderId, at: Date.now() });

  return (
    <Stack gap="sm">
      <PageHeader title="Сьогодні">
        <Text size="sm" c="dimmed">{dayjs(date).format('dddd, D MMMM')}</Text>
        <SystemBadge />
        {plan?.status === 'Dispatched' && <ReplanButton date={date} routes={plan.routes} />}
      </PageHeader>

      <DataState isLoading={day.isLoading} error={day.error} isEmpty={!day.data}>
        {day.data && !isSent && (
          <Paper withBorder>
            <EmptyState icon={<IconRoute size={24} />}
              title={plan ? 'Маршрути складено, але кур\'єри їх ще не бачать' : orders === 0 ? 'На сьогодні замовлень немає' : 'Маршрути на сьогодні ще не складено'}
              text={plan
                ? 'План — чернетка. Перевірте його й натисніть «Відправити кур\'єрам»: тут з\'явиться карта і хід доставок.'
                : orders === 0
                  ? 'Додайте замовлення — вручну або з файлу Excel.'
                  : `Чекають на розподіл: ${orders} ${plural(orders, 'замовлення', 'замовлення', 'замовлень')}. Відкрийте «Планування» і натисніть «Сформувати маршрути».`}>
              <Button component={Link} to={!plan && orders === 0 ? '/orders' : '/planning'} size="sm">{!plan && orders === 0 ? 'До замовлень' : 'До планування'}</Button>
            </EmptyState>
          </Paper>
        )}
        {day.data && isSent && (
          <>
            <DayStats plan={plan} />
            <div style={{ display: 'flex', gap: 12, height: 'calc(100dvh - 254px)', minHeight: 520 }}>
              <div style={{ flex: 1, minWidth: 0 }}><PlanningMap day={day.data} focus={focus} /></div>
              <ScrollArea w={372} type="auto" offsetScrollbars="present" style={{ flexShrink: 0 }}>
                <Stack gap="sm">
                  <Paper withBorder px="sm">
                    {plan.routes.map((route, index) => (
                      <CourierProgress key={route.id} route={route} date={date} isFirst={index === 0}
                        onFocus={() => {
                          const next = route.stops.find((s) => s.statusCode === 'Planned' || s.statusCode === 'Arrived' || s.statusCode === 'InDelivery') ?? route.stops.at(-1);
                          if (next) showOnMap(next.orderId);
                        }} />
                    ))}
                  </Paper>
                  <DayFeed routes={plan.routes} onFocus={showOnMap} />
                </Stack>
              </ScrollArea>
            </div>
          </>
        )}
      </DataState>
    </Stack>
  );
}

function DayStats({ plan }: { plan: RoutePlan }) {
  const progress = routeProgress(plan.routes.flatMap((r) => r.stops));
  const onRoad = plan.routes.filter((r) => r.actualStart && !r.actualEnd).length;
  const finished = plan.routes.filter((r) => r.actualEnd).length;
  const dropped = plan.routes.filter((r) => r.dropNote).length;
  const problems = progress.failed + dropped + plan.unplacedOrderIds.length;
  return (
    <SimpleGrid cols={{ base: 2, md: 4 }} spacing="sm">
      <StatCard icon={<IconPackage size={16} />} label="Доставлено" value={`${progress.delivered} з ${progress.total}`}
        note={<Progress value={(progress.delivered / Math.max(progress.total, 1)) * 100} color="green" size="sm" mt={6} aria-label="Частка доставлених" />} />
      <StatCard icon={<IconTruck size={16} />} label="У дорозі" value={`${onRoad} з ${plan.routes.length}`}
        note={finished > 0 ? `завершили маршрут: ${finished}` : onRoad === 0 ? 'кур\'єри ще не виїхали' : 'кур\'єри на маршрутах'} />
      <StatCard icon={<IconAlertTriangle size={16} />} label="Проблеми" value={problems} color={problems > 0 ? 'red' : undefined}
        note={problems === 0 ? 'усе йде за планом'
          : [progress.failed && `не вдалося: ${progress.failed}`, plan.unplacedOrderIds.length && `не розміщено: ${plan.unplacedOrderIds.length}`, dropped && `вибули: ${dropped}`].filter(Boolean).join(' · ')} />
      <StatCard icon={<IconCash size={16} />} label="Економія" color={(plan.savedFuelUah ?? 0) >= 0 ? 'green' : 'yellow'}
        hint="Скільки коштує пальне, яке не витратимо завдяки цьому плану, — порівняно з поділом замовлень порівну в порядку надходження."
        value={plan.savedFuelUah == null ? '—' : `${num(plan.savedFuelUah, 0)} ₴`}
        note={`${num((plan.naiveKm ?? 0) - (plan.optimizedKm ?? 0))} км менше, ніж без оптимізації`} />
    </SimpleGrid>
  );
}

// Рядок кур'єра: прогрес «5 з 12», доставлено / не вдалося, коли була остання позиція.
function CourierProgress({ route, date, isFirst, onFocus }: { route: PlanRoute; date: string; isFirst: boolean; onFocus: () => void }) {
  const progress = routeProgress(route.stops);
  const total = Math.max(progress.total, 1);
  return (
    <div style={{ padding: '10px 0', borderTop: isFirst ? undefined : '1px solid var(--mantine-color-default-border)' }}>
      <Group justify="space-between" wrap="nowrap">
        <UnstyledButton onClick={onFocus} title="Показати на карті" style={{ flex: 1, minWidth: 0 }}>
          <Group gap={8} wrap="nowrap">
            <CourierAvatar courierId={route.courierId} name={route.courierName} size={30} />
            <div style={{ minWidth: 0 }}>
              <Text fw={600} size="sm" truncate>{route.courierName}</Text>
              <Text size="xs" c="dimmed">{route.lastPosition ? `на карті — ${ago(route.lastPosition.recordedAt)}` : 'геолокацію не ввімкнено'}</Text>
            </div>
          </Group>
        </UnstyledButton>
        <Group gap={4} wrap="nowrap">
          {route.actualEnd
            ? <Badge color="green">Завершено</Badge>
            : !route.dropNote && <Badge color={route.actualStart ? 'indigo' : 'gray'}>{route.actualStart ? 'В дорозі' : 'Ще не почав'}</Badge>}
          {!route.actualEnd && !route.dropNote && <CourierMenu date={date} route={route} />}
        </Group>
      </Group>
      <DropNote route={route} date={date} />
      <Group gap="sm" wrap="nowrap" mt={8}>
        <Progress.Root size="sm" style={{ flex: 1 }}>
          <Progress.Section value={(progress.delivered / total) * 100} color="green" aria-label="Доставлено" />
          <Progress.Section value={(progress.failed / total) * 100} color="red" aria-label="Не вдалося" />
        </Progress.Root>
        <Text size="xs" c="dimmed">{progress.done} з {progress.total}{progress.failed > 0 && `, не вдалося ${progress.failed}`}</Text>
      </Group>
    </div>
  );
}

const FEED_LIMIT = 30;

function DayFeed({ routes, onFocus }: { routes: PlanRoute[]; onFocus: (orderId: number) => void }) {
  const events = dayFeed(routes).slice(0, FEED_LIMIT);
  return (
    <Paper withBorder p="sm">
      <Text fw={600} size="sm" mb={6}>Стрічка подій</Text>
      {events.length === 0 && <Text size="sm" c="dimmed">Тут з'являтимуться виїзди, прибуття й доставки — щойно кур'єри почнуть маршрути.</Text>}
      {events.map((event) => {
        const row = (
          <Group gap={10} wrap="nowrap" align="flex-start" py={6}>
            <Text size="xs" c="dimmed" className="mono" mt={2}>{clock(event.at)}</Text>
            <CourierAvatar courierId={event.courierId} name={event.courierName} size={20} />
            <div style={{ minWidth: 0 }}>
              <Text size="sm" lh={1.3}><Text span fw={600} c={event.color === 'gray' ? undefined : event.color}>{event.title}</Text> · {event.courierName}</Text>
              <Text size="xs" c="dimmed" truncate>{event.text}</Text>
            </div>
          </Group>
        );
        return event.orderId
          ? <UnstyledButton key={event.key} w="100%" onClick={() => onFocus(event.orderId!)}>{row}</UnstyledButton>
          : <div key={event.key}>{row}</div>;
      })}
    </Paper>
  );
}

// Чи працює система — маленьким значком (перевіряємо базу даних раз на 15 с).
function SystemBadge() {
  // Без повторів усередині запиту: невдача видна одразу, а перевірка повторюється сама раз на 15 с.
  const health = useQuery({ queryKey: ['health-db'], queryFn: () => api<DatabaseHealth>('/api/health/db'), retry: false, refetchInterval: 15_000 });
  if (health.isPending) return null;
  if (health.isError) {
    return (
      <Tooltip multiline w={280} label={`Дані тимчасово недоступні: ${errorText(health.error)} Пробуємо знову кожні 15 секунд — нічого натискати не треба.`}>
        <Badge color="red" variant="filled" tabIndex={0}>Немає зв'язку з базою даних</Badge>
      </Tooltip>
    );
  }
  return <Badge color="green">Система працює</Badge>;
}
