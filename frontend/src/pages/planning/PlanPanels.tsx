import { useState } from 'react';
import { Alert, Badge, Card, Chip, Group, Stack, Table, Text } from '@mantine/core';
import type { OrderListItem, PlanExplanation, RoutePlan } from '../../api/types';
import { SourceBadge, StatusBadge } from '../../components/Badges';
import { EmptyState } from '../../components/EmptyState';
import { Hint } from '../../components/Hint';
import { formatKg, formatWindow, num } from '../../utils/format';
import { duration, explanationKinds } from './planningUtils';

// Підсумок плану одним рядком: «Економія» проти плану без оптимізації (км, час, ₴), рівномірність, скільки розміщено.
export function PlanMetrics({ plan }: { plan: RoutePlan }) {
  const { balance } = plan;
  const savedKm = (plan.naiveKm ?? 0) - (plan.optimizedKm ?? 0);
  const savedMinutes = (plan.naiveMinutes ?? 0) - (plan.optimizedMinutes ?? 0);
  const placed = plan.routes.reduce((sum, route) => sum + route.stops.length, 0);
  const left = plan.unplacedOrderIds.length;
  const price = balance.priceKm != null && Math.abs(balance.priceKm) >= 0.1 ? balance.priceKm : null;
  const balanceHint = [
    'Скільки відсотків своєї зміни кур\'єри в роботі: їдуть і обслуговують клієнтів. Що менша різниця між ними, то справедливіше поділено день.',
    balance.economySpreadPercent != null && `Без вирівнювання різниця була б ${balance.economySpreadPercent}%.`,
    price != null && `Вирівнювання коштує ${price > 0 ? '+' : ''}${num(price)} км.`,
  ].filter(Boolean).join(' ');
  return (
    <Card padding="xs" px="md">
      <Group gap="lg" wrap="nowrap" justify="space-between" align="flex-start">
        <Metric label="Економія відстані" hint={`Порівняно з планом без оптимізації, де замовлення ділять порівну в порядку надходження, не дивлячись на карту.${plan.savingNote ? ` ${plan.savingNote}` : ''}`}
          value={`${num(savedKm)} км`} color={savedKm >= 0 ? 'green' : 'yellow'} note={`${num(plan.optimizedKm ?? 0)} замість ${num(plan.naiveKm ?? 0)} км`} />
        <Metric label="Економія часу" value={savedMinutes < 0 ? `−${duration(-savedMinutes)}` : duration(savedMinutes)} color={savedMinutes >= 0 ? 'green' : 'yellow'}
          note={`${duration(plan.optimizedMinutes)} замість ${duration(plan.naiveMinutes)}`} />
        {plan.savedFuelUah != null && (
          <Metric label="Економія на пальному" hint="Зекономлені кілометри × середня витрата машин плану × ціна літра з «Налаштувань»."
            value={`${num(plan.savedFuelUah, 0)} ₴`} color={plan.savedFuelUah >= 0 ? 'green' : 'yellow'} note="за цей день" />
        )}
        <Metric label="Різниця між кур'єрами" hint={balanceHint} value={`${balance.spreadPercent}%`} color={balance.warning ? 'yellow' : undefined}
          note={`завантажені в середньому на ${balance.averagePercent}%`} />
        <Metric label="Розміщено" value={`${placed} з ${placed + left}`} color={left > 0 ? 'red' : undefined}
          note={left > 0 ? `${left} чекають рішення` : 'усі замовлення дня'} />
      </Group>
    </Card>
  );
}

const Metric = ({ label, hint, value, note, color }: { label: string; hint?: string; value: string; note: string; color?: string }) => (
  <div style={{ whiteSpace: 'nowrap' }}>
    <Text size="xs" c="dimmed">{label} {hint && <Hint text={hint} label={label} />}</Text>
    <Text fz={22} fw={650} lh={1.2} c={color} className="num">{value}</Text>
    <Text size="xs" c="dimmed">{note}</Text>
  </div>
);

// Чому кур'єри завантажені нерівномірно (лише якщо різниця понад 20 %).
export function BalanceWarning({ plan, canEdit }: { plan: RoutePlan; canEdit: boolean }) {
  const { balance } = plan;
  if (!balance.warning) return null;
  return (
    <Alert color="yellow" p="xs">
      Кур'єри завантажені нерівномірно (різниця {balance.spreadPercent}%): {balance.warning}.
      {canEdit && ' Щоб вирівняти вручну, перетягніть замовлення менш завантаженому кур\'єру.'}
    </Alert>
  );
}

// Панель «Чому так»: усі пояснення алгоритму з фільтром за видом. Клік по поясненню зупинки — показати її на карті.
export function ExplanationsPanel({ explanations, onFocus }: { explanations: PlanExplanation[]; onFocus: (orderId: number) => void }) {
  const kinds = Object.keys(explanationKinds).filter((kind) => explanations.some((e) => e.kind === kind));
  const [selected, setSelected] = useState<string[]>([]);
  const visible = explanations.filter((e) => selected.length === 0 || selected.includes(e.kind));

  return (
    <Stack gap="sm">
      <Chip.Group multiple value={selected} onChange={setSelected}>
        <Group gap={6}>
          {kinds.map((kind) => (
            <Chip key={kind} value={kind} size="xs" color={explanationKinds[kind].color}>
              {explanationKinds[kind].label} ({explanations.filter((e) => e.kind === kind).length})
            </Chip>
          ))}
        </Group>
      </Chip.Group>
      <Stack gap={6}>
        {visible.map((e) => (
            <Group key={e.id} gap={8} wrap="nowrap" align="flex-start"
              style={{ cursor: e.orderId ? 'pointer' : undefined }} onClick={() => e.orderId && onFocus(e.orderId)}>
              <Badge size="xs" variant="light" color={explanationKinds[e.kind]?.color ?? 'gray'} style={{ flexShrink: 0 }} mt={3}>
                {explanationKinds[e.kind]?.label ?? e.kind}
              </Badge>
              <Text size="sm">{e.text}</Text>
            </Group>
          ))}
      </Stack>
    </Stack>
  );
}

// Замовлення дня (усі статуси). Клік — показати на карті.
export function DayOrders({ orders, onFocus }: { orders: OrderListItem[]; onFocus: (orderId: number) => void }) {
  if (orders.length === 0) return <EmptyState title="На цю дату замовлень немає" text="Виберіть іншу дату або додайте замовлення на сторінці «Замовлення»." />;
  return (
    <Table highlightOnHover verticalSpacing={6}>
      <Table.Tbody>
        {orders.map((order) => (
          <Table.Tr key={order.id} onClick={() => onFocus(order.id)} style={{ cursor: 'pointer' }}>
            <Table.Td px={4}>
              <Text size="sm">{order.street}, {order.house}</Text>
              <Text size="xs" c="dimmed">
                <span className="mono">№{order.id}</span> · {order.customerName} · {formatKg(order.totalWeightKg)} · {formatWindow(order.windowFrom, order.windowTo) || 'будь-коли'}
              </Text>
            </Table.Td>
            <Table.Td px={4} ta="right">
              <Group gap={4} justify="flex-end">
                <SourceBadge source={order.source} retryNumber={order.retryNumber} />
                <StatusBadge code={order.statusCode} size="sm" />
              </Group>
            </Table.Td>
          </Table.Tr>
        ))}
      </Table.Tbody>
    </Table>
  );
}
