import { useCallback, useEffect, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Badge, Button, Card, Center, Collapse, Group, Loader, Progress, Stack, Text, Title } from '@mantine/core';
import { useNetwork } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { IconCurrentLocation, IconMap, IconWifiOff } from '@tabler/icons-react';
import { api, errorText } from '../../api/client';
import type { CourierRoute, CourierToday } from '../../api/types';
import { formatTime } from '../../utils/format';
import { loadCachedToday, saveCachedToday } from './courierCache';
import { CourierRouteMap } from './CourierRouteMap';
import { applyQueue, enqueue, flushQueue, useQueue } from './offlineQueue';
import { RouteFinished } from './RouteFinished';
import { StopCard, type StopActionRequest } from './StopCard';
import { useCourierLocation, type GeoPermission } from './useCourierLocation';

const TODAY_KEY = ['courier-today'];

// «Мій маршрут» кур'єра (мобільний, PWA): шапка з прогресом, міні-карта, картки зупинок (поточна — розгорнута).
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
    if (today.isError) return <Alert color="red" mt="md">{errorText(today.error)}</Alert>;
    return <Center h="50vh"><Loader /></Center>;
  }

  return (
    <Stack gap="sm" pb="xl">
      {!online && (
        <Alert color="orange" icon={<IconWifiOff size={18} />} p="xs">
          Немає інтернету — показано збережений маршрут. Статуси відправляться, коли з'явиться зв'язок.
        </Alert>
      )}
      <CourierHeader today={view} route={route} pendingCount={pending.length} />

      {!route && (
        <Alert color="blue">
          {view.isWorking ? 'Маршрут на сьогодні ще не відправлено. Сторінка оновиться сама, щойно диспетчер його відправить.' : 'Сьогодні у вас вихідний.'}
        </Alert>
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
          <Collapse expanded={mapOpen}>
            {mapOpen && <CourierRouteMap route={route} currentStopId={current?.id ?? null} position={location.position} />}
          </Collapse>

          {route.stops.map((stop) => (
            <StopCard
              key={stop.id}
              stop={stop}
              isCurrent={stop.id === current?.id}
              expanded={stop.id === (expandedId ?? current?.id)}
              isPending={pending.some((a) => a.stopId === stop.id)}
              online={online}
              onToggle={() => setExpandedId(stop.id === expandedId ? null : stop.id)}
              onAction={act}
            />
          ))}
        </>
      )}
    </Stack>
  );
}

const isOpen = (status: string) => status === 'Planned' || status === 'InDelivery';

// Шапка: ім'я, зміна, машина, прогрес «5 з 12».
function CourierHeader({ today, route, pendingCount }: { today: CourierToday; route: CourierRoute | null; pendingCount: number }) {
  const stops = route?.stops.filter((s) => s.statusCode !== 'Cancelled') ?? [];
  const done = stops.filter((s) => !isOpen(s.statusCode)).length;
  return (
    <Card withBorder radius="md" padding="md">
      <Group justify="space-between" align="flex-start" wrap="nowrap">
        <div>
          <Title order={3}>{today.courierName}</Title>
          <Text size="sm" c="dimmed">
            Зміна {formatTime(today.shiftStart)}–{formatTime(today.shiftEnd)}
            {route ? ` · ${route.vehicleName}${route.vehiclePlate ? ` (${route.vehiclePlate})` : ''}` : ''}
          </Text>
        </div>
        {pendingCount > 0 && <Badge color="orange" variant="light">⏳ {pendingCount} не відправлено</Badge>}
      </Group>
      {route && (
        <>
          <Group justify="space-between" mt="sm" mb={4}>
            <Text fw={600}>{done} з {stops.length}</Text>
            <Text size="sm" c="dimmed">{route.plannedKm ?? 0} км за планом</Text>
          </Group>
          <Progress value={stops.length ? (done / stops.length) * 100 : 0} size="lg" radius="xl" color="green" />
        </>
      )}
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
          <Button size="xs" leftSection={<IconCurrentLocation size={14} />} onClick={onEnable}>Увімкнути</Button>
        </Group>
      </Alert>
    );
  }
  if (permission === 'denied') {
    return <Text size="xs" c="dimmed">Геолокацію вимкнено в браузері — позиція диспетчеру не передається.</Text>;
  }
  return null;
}

