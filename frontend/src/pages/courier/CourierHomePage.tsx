import { useCallback, useEffect, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Badge, Button, Card, Group, RingProgress, Stack, Text } from '@mantine/core';
import { useNetwork } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { IconClockPause, IconCurrentLocation, IconMap, IconWifiOff } from '@tabler/icons-react';
import { LoadingRows } from '../../components/DataState';
import { EmptyState } from '../../components/EmptyState';
import { ErrorAlert } from '../../components/ErrorAlert';
import { api } from '../../api/client';
import type { CourierRoute, CourierToday } from '../../api/types';
import { formatTime, num } from '../../utils/format';
import { loadCachedToday, saveCachedToday } from './courierCache';
import { CourierRouteMap } from './CourierRouteMap';
import { applyQueue, enqueue, flushQueue, isOpenStatus, useQueue } from './offlineQueue';
import { RouteFinished } from './RouteFinished';
import { StopActions, type StopActionRequest } from './StopActions';
import { StopCard } from './StopCard';
import { useCourierLocation, type GeoPermission } from './useCourierLocation';

const TODAY_KEY = ['courier-today'];

// «Мій маршрут» кур'єра (мобільний, PWA): прогрес, поточна зупинка великою карткою, решта — рядками, дії — внизу екрана.
// Маршрут кешується в телефоні; статуси без інтернету стають у чергу і відправляються, коли з'явиться зв'язок.
export function CourierHomePage() {
  const queryClient = useQueryClient();
  const { online } = useNetwork();
  const pending = useQueue();
  const [expandedId, setExpandedId] = useState<number | null>(null);
  const [mapOpen, setMapOpen] = useState(false);

  const today = useQuery({
    queryKey: TODAY_KEY,
    queryFn: async () => {
      const data = await api<CourierToday>('/api/courier/today');
      saveCachedToday(data);
      return data;
    },
    initialData: loadCachedToday,
    initialDataUpdatedAt: 0,      // збережений маршрут показуємо одразу, але все одно оновлюємо з сервера
    refetchInterval: 60_000,      // диспетчер міг змінити план
  });

  // Відправити чергу статусів; свіжий маршрут з відповіді сервера — у кеш.
  const sync = useCallback(async () => {
    const { today: fresh, errors } = await flushQueue();
    errors.forEach((message) => notifications.show({ color: 'red', title: 'Статус не прийнято', message, autoClose: 8000 }));
    if (fresh) {
      saveCachedToday(fresh);
      queryClient.setQueryData(TODAY_KEY, fresh);
    }
    if (errors.length) queryClient.invalidateQueries({ queryKey: TODAY_KEY });
  }, [queryClient]);

  // Пробуємо відправити чергу при відкритті, коли з'явився зв'язок, і раз на 20 с.
  useEffect(() => {
    sync();
    const timer = setInterval(sync, 20_000);
    window.addEventListener('online', sync);
    return () => {
      clearInterval(timer);
      window.removeEventListener('online', sync);
    };
  }, [sync]);

  const view = today.data ? applyQueue(today.data, pending) : undefined;
  const route = view?.route ?? null;
  const finishedLocally = route != null && route.stops.every((s) => !isOpen(s.statusCode));
  const location = useCourierLocation(route != null && !finishedLocally && route.actualEnd == null);
  const current = route?.stops.find((s) => isOpen(s.statusCode)) ?? null;

  // Кнопки внизу екрана стосуються розгорнутої зупинки (за замовчуванням — поточної).
  const active = route?.stops.find((s) => s.id === (expandedId ?? current?.id) && isOpen(s.statusCode)) ?? null;

  const act = (request: StopActionRequest) => {
    const position = location.latest.current;
    enqueue({
      stopId: request.stop.id, kind: request.kind, reason: request.reason, comment: request.comment,
      latitude: position?.latitude ?? null, longitude: position?.longitude ?? null,
    });
    // Після «Доставлено»/«Не вдалося» розгортаємо наступну зупинку.
    if (request.kind !== 'arrived') setExpandedId(null);
    sync();
  };

  if (!view) {
    if (today.isError) return <ErrorAlert error={today.error} />;
    return <LoadingRows />;
  }

  return (
    <Stack gap="sm" pb={active ? 190 : 'xl'}>
      {!online && (
        <Alert color="orange" icon={<IconWifiOff size={18} />} p="xs">
          Немає інтернету — показано збережений маршрут. Статуси відправляться, коли з'явиться зв'язок.
        </Alert>
      )}
      <CourierHeader today={view} route={route} pendingCount={pending.length} />

      {!route && (
        <Card>
          {view.isWorking
            ? <EmptyState icon={<IconMap size={24} />} title="Маршруту на сьогодні ще немає" text="Сторінка оновиться сама, щойно диспетчер його відправить." />
            : <EmptyState title="Сьогодні у вас вихідний" text="Гарного відпочинку!" />}
        </Card>
      )}

      {route && (
        <>
          {finishedLocally && (
            <RouteFinished route={route} hasPending={pending.length > 0}
              delivered={route.stops.filter((s) => s.statusCode === 'Delivered').length}
              failed={route.stops.filter((s) => s.statusCode === 'Failed').length} />
          )}
          {!finishedLocally && <LocationHint permission={location.permission} onEnable={location.enable} />}

          <Button variant="default" leftSection={<IconMap size={18} />} onClick={() => setMapOpen((o) => !o)}>
            {mapOpen ? 'Сховати карту' : 'Показати карту маршруту'}
          </Button>
          {mapOpen && <CourierRouteMap route={route} currentStopId={current?.id ?? null} position={location.position} />}

          {route.stops.map((stop) => (
            <StopCard
              key={stop.id}
              stop={stop}
              isCurrent={stop.id === current?.id}
              expanded={stop.id === (expandedId ?? current?.id)}
              isPending={pending.some((a) => a.stopId === stop.id)}
              online={online}
              onToggle={() => setExpandedId(stop.id === expandedId ? null : stop.id)}
            />
          ))}
          {active && <StopActions key={active.id} stop={active} onAction={act} />}
        </>
      )}
    </Stack>
  );
}

const isOpen = isOpenStatus;

// Прогрес маршруту кільцем, зміна і машина.
function CourierHeader({ today, route, pendingCount }: { today: CourierToday; route: CourierRoute | null; pendingCount: number }) {
  const stops = route?.stops.filter((s) => s.statusCode !== 'Cancelled') ?? [];
  const done = stops.filter((s) => !isOpen(s.statusCode)).length;
  return (
    <Card padding="sm">
      <Group gap="md" wrap="nowrap">
        {route && (
          <RingProgress size={76} thickness={7} roundCaps sections={[{ value: stops.length ? (done / stops.length) * 100 : 0, color: 'green' }]}
            aria-label={`Виконано ${done} з ${stops.length}`} label={<Text ta="center" fw={700} size="sm" className="num">{done}/{stops.length}</Text>} />
        )}
        <div>
          <Text fw={650} fz={18} lh={1.25}>
            {!route ? today.courierName : done === stops.length ? 'Усі зупинки пройдено' : `Залишилось зупинок: ${stops.length - done}`}
          </Text>
          <Text size="sm" c="dimmed">
            Зміна {formatTime(today.shiftStart)}–{formatTime(today.shiftEnd)}{route && ` · ${num(route.plannedKm ?? 0)} км`}
          </Text>
          {route && <Text size="sm" c="dimmed">{route.vehicleName}{route.vehiclePlate ? `, ${route.vehiclePlate}` : ''}</Text>}
          {pendingCount > 0 && <Badge color="yellow" mt={4} leftSection={<IconClockPause size={12} />}>чекають інтернету: {pendingCount}</Badge>}
        </div>
      </Group>
    </Card>
  );
}

// Підказка про геолокацію: позицію бачить диспетчер, лише поки маршрут не завершено.
function LocationHint({ permission, onEnable }: { permission: GeoPermission; onEnable: () => void }) {
  if (permission === 'prompt') {
    return (
      <Alert color="blue" p="xs">
        <Group justify="space-between" wrap="nowrap">
          <Text size="sm">Дозвольте геолокацію — диспетчер бачитиме, де ви, поки маршрут не завершено.</Text>
          <Button size="xs" style={{ flexShrink: 0 }} leftSection={<IconCurrentLocation size={14} />} onClick={onEnable}>Увімкнути</Button>
        </Group>
      </Alert>
    );
  }
  if (permission === 'denied') {
    return <Text size="xs" c="dimmed">Геолокацію вимкнено в браузері — позиція диспетчеру не передається.</Text>;
  }
  return null;
}

