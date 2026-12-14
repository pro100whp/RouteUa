import { useState } from 'react';
import { Badge, Button, Card, Collapse, Group, Progress, Stack, Text, Tooltip, UnstyledButton } from '@mantine/core';
import { IconChevronDown, IconChevronRight, IconPlus, IconPrinter } from '@tabler/icons-react';
import { downloadFile } from '../../api/client';
import type { IdleCourier, PlanningDay, PlanRoute } from '../../api/types';
import { formatKg, todayIso } from '../../utils/format';
import { notifyError } from '../../utils/notify';
import { AddOrderModal } from './PlanDialogs';
import { CourierMenu, DropNote } from './DropCourier';
import { useDropTarget } from './dragOrder';
import { CourierAvatar } from '../../components/CourierAvatar';
import { num } from '../../utils/format';
import { ago, clock, courierColor, duration, routeProgress, usageColor } from './planningUtils';
import { StopRow } from './StopRow';
import type { PlanEdits } from './usePlanEdits';

// Картка для КОЖНОГО кур'єра на зміні: спершу з маршрутами, внизу — без маршруту (з причиною).
// На картку можна кинути замовлення — воно стане в найкраще місце маршруту.
export function RouteCards({ day, edits, onFocus }: { day: PlanningDay; edits: PlanEdits; onFocus: (orderId: number) => void }) {
  const plan = day.plan!;
  return (
    <Stack gap="sm">
      {plan.routes.map((route) => <RouteCard key={route.courierId} route={route} day={day} edits={edits} onFocus={onFocus} />)}
      {plan.idleCouriers.map((courier) => <IdleCard key={courier.courierId} courier={courier} day={day} edits={edits} />)}
    </Stack>
  );
}

function RouteCard({ route, day, edits, onFocus }: { route: PlanRoute; day: PlanningDay; edits: PlanEdits; onFocus: (orderId: number) => void }) {
  const [opened, setOpened] = useState(false);
  const canEdit = edits.canEdit && !edits.isBusy;
  return (
    <CourierCard courierId={route.courierId} edits={edits}>
      <Group gap={4} wrap="nowrap" align="flex-start">
      <UnstyledButton onClick={() => setOpened(!opened)} aria-expanded={opened} style={{ flex: 1, minWidth: 0 }}>
        <Group gap={8} wrap="nowrap" align="flex-start">
          {opened ? <IconChevronDown size={16} style={{ marginTop: 2 }} /> : <IconChevronRight size={16} style={{ marginTop: 2 }} />}
          <RouteHeader route={route} />
        </Group>
      </UnstyledButton>
      {day.date >= todayIso() && !route.actualEnd && !route.dropNote && <CourierMenu date={day.date} route={route} />}
      </Group>
      <DropNote date={day.date} route={route} />
      <Collapse expanded={opened}>
        <Stack gap={6} mt="sm">
          {route.stops.map((stop) => (
            <StopRow key={stop.id} stop={stop} route={route} date={day.date} edits={edits} canEdit={canEdit} onFocus={onFocus}
              order={day.orders.find((o) => o.id === stop.orderId)}
              decision={day.decisions.find((d) => d.orderId === stop.orderId)}
              isLightUnknown={day.power.some((p) => p.orderId === stop.orderId && p.isUnknown)} />
          ))}
        </Stack>
      </Collapse>
      <Group justify="space-between" mt={6}>
        {edits.canEdit ? <AddOrderButton day={day} edits={edits} courierId={route.courierId} courierName={route.courierName} /> : <span />}
        <Button size="compact-xs" variant="subtle" color="gray" leftSection={<IconPrinter size={14} />} onClick={() => printSheet(route.id)}>
          Маршрутний лист
        </Button>
      </Group>
    </CourierCard>
  );
}

// Кур'єр на зміні без маршруту: чому і куди кинути для нього замовлення.
function IdleCard({ courier, day, edits }: { courier: IdleCourier; day: PlanningDay; edits: PlanEdits }) {
  return (
    <CourierCard courierId={courier.courierId} edits={edits} dashed>
      <Group gap={8} wrap="nowrap">
        <CourierAvatar courierId={courier.courierId} name={courier.courierName} size={26} />
        <Text fw={600} size="sm">{courier.courierName}</Text>
      </Group>
      <Text size="xs" c="dimmed">
        {courier.vehicleName} (до {formatKg(courier.capacityKg)}) · зміна {courier.shiftStart.slice(0, 5)}–{courier.shiftEnd.slice(0, 5)}
      </Text>
      <Text size="sm" mt={4}><b>Маршруту немає.</b> {courier.reason}</Text>
      {edits.canEdit && (
        <Group mt={6} gap="xs">
          <AddOrderButton day={day} edits={edits} courierId={courier.courierId} courierName={courier.courierName} />
          <Text size="xs" c="dimmed">або перетягніть замовлення сюди</Text>
        </Group>
      )}
    </CourierCard>
  );
}

// Рамка картки, на яку можна кинути замовлення: під час наведення підказує, чи стане воно до цього кур'єра.
function CourierCard({ courierId, edits, dashed, children }: { courierId: number; edits: PlanEdits; dashed?: boolean; children: React.ReactNode }) {
  const drop = useDropTarget((orderId) => edits.place({ orderId, courierId }), edits.canEdit && !edits.isBusy);
  const option = drop.over ? edits.optionsOf(drop.over)?.couriers.find((c) => c.courierId === courierId) : undefined;
  return (
    <Card withBorder padding="sm" {...drop.props}
      style={{
        borderStyle: dashed ? 'dashed' : undefined,
        borderLeft: `3px ${dashed ? 'dashed' : 'solid'} ${courierColor(courierId)}`,
        flexShrink: 0,
        outline: drop.over ? `2px solid ${option && !option.fits ? 'var(--mantine-color-orange-6)' : 'var(--mantine-color-teal-6)'}` : undefined,
      }}>
      {drop.over && (
        <Text size="xs" fw={600} c={option && !option.fits ? 'orange' : 'teal'}>
          №{drop.over} → сюди{option ? `: ${option.fits ? option.text : `порушить правило — ${option.text}`}` : ''}
        </Text>
      )}
      {children}
    </Card>
  );
}

function AddOrderButton({ day, edits, courierId, courierName }: { day: PlanningDay; edits: PlanEdits; courierId: number; courierName: string }) {
  const [opened, setOpened] = useState(false);
  return (
    <>
      <Button size="compact-xs" variant="light" leftSection={<IconPlus size={14} />} disabled={edits.isBusy} onClick={() => setOpened(true)}>
        Додати замовлення
      </Button>
      {opened && <AddOrderModal day={day} edits={edits} courierId={courierId} courierName={courierName} onClose={() => setOpened(false)} />}
    </>
  );
}

function RouteHeader({ route }: { route: PlanRoute }) {
  return (
    <Stack gap={4} style={{ flex: 1, minWidth: 0 }}>
      <Group gap={8} wrap="nowrap">
        <CourierAvatar courierId={route.courierId} name={route.courierName} size={26} />
        <div style={{ minWidth: 0 }}>
          <Text fw={600} size="sm" truncate>{route.courierName}</Text>
          <Text size="xs" c="dimmed" truncate>{route.vehicleName}</Text>
        </div>
      </Group>
      <Text size="sm">
        <span className="mono">{clock(route.plannedStart)}–{clock(route.plannedEnd)}</span> · {num(route.plannedKm ?? 0)} км · {route.stops.length} зуп.
      </Text>
      <Text size="xs" c="dimmed">
        Вантаж {formatKg(route.loadKg)}{route.waitMinutes > 0 && ` · чекає ${duration(route.waitMinutes)}`}{route.trips > 1 && ` · рейсів: ${route.trips}`}
      </Text>
      <UsageBar label="Зміна" percent={route.shiftUsagePercent} color={usageColor(route.shiftUsagePercent)}
        hint={`Робочий час (дорога й обслуговування) — ${route.shiftUsagePercent}% зміни ${route.shiftStart.slice(0, 5)}–${route.shiftEnd.slice(0, 5)}`} />
      <UsageBar label="Вантаж" percent={route.loadPercent} color={route.loadPercent > 100 ? 'red' : route.loadPercent > 90 ? 'orange' : 'indigo'}
        hint={`Усього ${formatKg(route.loadKg)} за ${route.trips || 1} рейс(и), транспорт вміщує ${formatKg(route.capacityKg)} і ${route.capacitySeats} бутлів`} />
      <RouteExecution route={route} />
    </Stack>
  );
}

function UsageBar({ label, percent, color, hint }: { label: string; percent: number; color: string; hint: string }) {
  return (
    <Tooltip label={hint} multiline maw={300}>
      <Group gap={8} wrap="nowrap">
        <Text size="xs" c="dimmed" w={46}>{label}</Text>
        <Progress value={Math.min(percent, 100)} color={color} size="sm" style={{ flex: 1 }} aria-label={label} />
        <Text size="xs" w={36} ta="right">{percent}%</Text>
      </Group>
    </Tooltip>
  );
}

// Виконання маршруту кур'єром (після відправлення): «Виконано 5 з 12», остання позиція, «Завершено».
// Для чернетки нічого не показуємо — кур'єр її ще не бачить.
function RouteExecution({ route }: { route: PlanRoute }) {
  const progress = routeProgress(route.stops);
  if (!route.actualStart && !route.lastPosition && progress.done === 0) return null;
  return (
    <Group gap={6}>
      <Badge size="sm" variant="light" color={route.actualEnd ? 'green' : 'blue'}>
        {route.actualEnd ? 'Завершено' : 'Виконано'} {progress.done} з {progress.total}
      </Badge>
      {progress.failed > 0 && <Badge size="sm" variant="light" color="red">не вдалося: {progress.failed}</Badge>}
      {route.lastPosition && <Text size="xs" c="dimmed">на карті {ago(route.lastPosition.recordedAt)}</Text>}
    </Group>
  );
}

// Маршрутний лист кур'єра в PDF (для друку): зупинки по порядку і QR-код маршруту в Google Maps.
function printSheet(routeId: number) {
  downloadFile(`/api/planning/routes/${routeId}/sheet`, `route-${routeId}.pdf`).catch(notifyError);
}
