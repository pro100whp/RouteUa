import { Accordion, ActionIcon, Badge, Group, Progress, Select, Stack, Text, Tooltip } from '@mantine/core';
import { IconArrowDown, IconArrowUp } from '@tabler/icons-react';
import type { PlanRoute, PlanStop } from '../../api/types';
import { formatKg, formatWindow } from '../../utils/format';
import { clock, duration, minutesBetween, routeColor } from './planningUtils';

// Переміщення зупинки: інший кур'єр і/або позиція (з 1). Без переоптимізації — сервер лише перераховує час.
export interface MoveRequest {
  stopId: number;
  courierId: number;
  position: number | null;
}

// Картки маршрутів: кур'єр, транспорт, кількість точок, км, час, завантаження; розгорнута — зупинки з ETA.
export function RouteCards({ routes, canEdit, isMoving, onMove, onFocus }: {
  routes: PlanRoute[];
  canEdit: boolean;
  isMoving: boolean;
  onMove: (move: MoveRequest) => void;
  onFocus: (orderId: number) => void;
}) {
  const couriers = routes.map((r) => ({ value: String(r.courierId), label: r.courierName }));

  return (
    <Accordion multiple variant="separated" chevronPosition="left">
      {routes.map((route, index) => (
        <Accordion.Item key={route.id} value={String(route.id)}>
          <Accordion.Control>
            <RouteHeader route={route} color={routeColor(index)} />
          </Accordion.Control>
          <Accordion.Panel>
            <Stack gap={6}>
              {route.stops.map((stop, stopIndex) => (
                <StopRow
                  key={stop.id}
                  stop={stop}
                  route={route}
                  isFirst={stopIndex === 0}
                  isLast={stopIndex === route.stops.length - 1}
                  couriers={couriers}
                  canEdit={canEdit && !isMoving}
                  onMove={onMove}
                  onFocus={onFocus}
                />
              ))}
            </Stack>
          </Accordion.Panel>
        </Accordion.Item>
      ))}
    </Accordion>
  );
}

function RouteHeader({ route, color }: { route: PlanRoute; color: string }) {
  const noPower = route.stops.filter((s) => s.noPowerWarning).length;
  return (
    <Stack gap={4}>
      <Group justify="space-between" wrap="nowrap">
        <Group gap={8} wrap="nowrap">
          <div style={{ width: 12, height: 12, borderRadius: '50%', background: color, flexShrink: 0 }} />
          <Text fw={600} size="sm">{route.courierName}</Text>
        </Group>
        {noPower > 0 && <Badge color="gray" size="xs" variant="light" title="Зупинки без світла, де ліфт не потрібен">ℹ️ {noPower}</Badge>}
      </Group>
      <Text size="xs" c="dimmed">
        {route.vehicleName} · {route.stops.length} точок · {route.plannedKm ?? 0} км · {clock(route.plannedStart)}–{clock(route.plannedEnd)}{' '}
        ({duration(minutesBetween(route.plannedStart, route.plannedEnd))})
      </Text>
      <Text size="xs" c="dimmed">
        Зміна {route.shiftStart.slice(0, 5)}–{route.shiftEnd.slice(0, 5)} · використано{' '}
        <Text span size="xs" fw={600} c={route.shiftUsagePercent > 100 ? 'red' : undefined}>{route.shiftUsagePercent}%</Text> зміни
      </Text>
      <Tooltip label={`${formatKg(route.loadKg)} з ${formatKg(route.capacityKg)}, ${route.loadSeats} з ${route.capacitySeats} місць`}>
        <Progress value={Math.min(route.loadPercent, 100)} color={route.loadPercent > 90 ? 'orange' : 'teal'} size="sm" />
      </Tooltip>
      <Text size="xs" c="dimmed">Завантаження {route.loadPercent}%</Text>
    </Stack>
  );
}

function StopRow({ stop, route, isFirst, isLast, couriers, canEdit, onMove, onFocus }: {
  stop: PlanStop;
  route: PlanRoute;
  isFirst: boolean;
  isLast: boolean;
  couriers: { value: string; label: string }[];
  canEdit: boolean;
  onMove: (move: MoveRequest) => void;
  onFocus: (orderId: number) => void;
}) {
  const shift = (delta: number) => onMove({ stopId: stop.id, courierId: route.courierId, position: stop.sequence + delta });

  return (
    <Group gap={8} wrap="nowrap" align="flex-start" style={{ borderBottom: '1px solid var(--mantine-color-gray-2)', paddingBottom: 6 }}>
      <Text fw={600} size="sm" w={44}>{clock(stop.plannedArrival)}</Text>
      <Stack gap={2} style={{ flex: 1, cursor: 'pointer' }} onClick={() => onFocus(stop.orderId)}>
        <Text size="sm">
          {stop.sequence}. №{stop.orderId} {stop.noPowerWarning && <span title="Світла немає, але ліфт не потрібен">ℹ️</span>}
        </Text>
        <Text size="xs" c="dimmed">{stop.addressText} · {stop.customerName}</Text>
        <Group gap={4}>
          <Badge size="xs" variant="light" color="gray">{formatKg(stop.weightKg)}</Badge>
          {stop.windowFrom && <Badge size="xs" variant="light" color="violet">{formatWindow(stop.windowFrom, stop.windowTo)}</Badge>}
          {stop.needsLift && <Badge size="xs" variant="light" color="yellow">🛗 ліфт, {stop.floor} пов.</Badge>}
        </Group>
      </Stack>
      <Stack gap={4} align="flex-end">
        <Group gap={2}>
          <ActionIcon size="sm" variant="subtle" disabled={!canEdit || isFirst} onClick={() => shift(-1)} aria-label="Раніше"><IconArrowUp size={14} /></ActionIcon>
          <ActionIcon size="sm" variant="subtle" disabled={!canEdit || isLast} onClick={() => shift(1)} aria-label="Пізніше"><IconArrowDown size={14} /></ActionIcon>
        </Group>
        <Select
          size="xs"
          w={150}
          aria-label="Перенести іншому кур'єру"
          data={couriers}
          value={String(route.courierId)}
          disabled={!canEdit}
          allowDeselect={false}
          onChange={(value) => value && value !== String(route.courierId) && onMove({ stopId: stop.id, courierId: Number(value), position: null })}
        />
      </Stack>
    </Group>
  );
}
