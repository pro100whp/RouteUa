import { useState } from 'react';
import { Alert, Badge, Card, Chip, Group, Progress, ScrollArea, SimpleGrid, Stack, Table, Text } from '@mantine/core';
import type { OrderListItem, PlanExplanation, RoutePlan } from '../../api/types';
import { BankBadge, SourceBadge, StatusBadge } from '../../components/Badges';
import { EmptyState } from '../../components/EmptyState';
import { Hint } from '../../components/Hint';
import { formatKg, formatWindow } from '../../utils/format';
import { duration, explanationKinds, usageColor } from './planningUtils';

// Метрика «до/після»: план без оптимізації (за порядком надходження, порівну) проти оптимізованого, і рівномірність.
export function PlanMetrics({ plan }: { plan: RoutePlan }) {
  const savedMinutes = plan.naiveMinutes && plan.optimizedMinutes != null ? Math.round((1 - plan.optimizedMinutes / plan.naiveMinutes) * 100) : null;
  return (
    <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
      <Card withBorder padding="sm">
        <Text size="xs" c="dimmed">Без оптимізації <Hint text="Скільки вийшло б, якби замовлення ділили порівну в порядку надходження — без урахування карти." /></Text>
        <Text fw={600}>{plan.naiveKm ?? 0} км · {duration(plan.naiveMinutes)}</Text>
      </Card>
      <Card withBorder padding="sm">
        <Text size="xs" c="dimmed">За цим планом</Text>
        <Text fw={600}>{plan.optimizedKm ?? 0} км · {duration(plan.optimizedMinutes)}</Text>
      </Card>
      <Card withBorder padding="sm">
        <Text size="xs" c="dimmed">Економія</Text>
        <Text fw={600} c={(plan.savedKmPercent ?? 0) >= 0 ? 'green' : 'orange.8'}>
          {plan.savedKmPercent ?? 0}% км{savedMinutes != null ? ` · ${savedMinutes}% часу` : ''}
        </Text>
        {plan.savingNote && <Text size="xs" c="dimmed">{plan.savingNote}</Text>}
      </Card>
    </SimpleGrid>
  );
}

// «Рівномірність»: смужка завантаження зміни кожного кур'єра, середнє, розкид, ціна в км і причина, якщо розкид великий.
export function BalanceCard({ plan, canEdit }: { plan: RoutePlan; canEdit: boolean }) {
  const { balance } = plan;

  const rows = [
    ...plan.routes.map((r) => ({ id: r.courierId, name: r.courierName, percent: r.shiftUsagePercent, note: '' })),
    ...plan.idleCouriers.map((c) => ({ id: c.courierId, name: c.courierName, percent: 0, note: c.canServe ? '' : 'нічого не підходить' })),
  ];
  const price = balance.priceKm != null && Math.abs(balance.priceKm) >= 0.1 ? balance.priceKm : null;
  return (
    <Card withBorder padding="sm">
      <Group justify="space-between" mb={6}>
        <Text fw={600}>
          Кур'єри завантажені в середньому на {balance.averagePercent}% зміни, різниця між ними — {balance.spreadPercent}%{' '}
          <Hint text="Завантаження — яку частину своєї зміни кур'єр у роботі: їде й обслуговує клієнтів. Що менша різниця, то справедливіше поділено день." />
        </Text>
        <Text size="xs" c="dimmed">
          {balance.economySpreadPercent != null && `Без вирівнювання різниця була б ${balance.economySpreadPercent}%. `}
          {price != null && `Вирівнювання коштує ${price > 0 ? '+' : ''}${price.toFixed(1)} км.`}
        </Text>
      </Group>
      <SimpleGrid cols={{ base: 1, sm: 2, lg: 4 }} spacing="sm">
        {rows.map((row) => (
          <div key={row.id}>
            <Group justify="space-between" gap={4} wrap="nowrap">
              <Text size="sm" truncate>{row.name}</Text>
              <Text size="sm" fw={600}>{row.percent}%</Text>
            </Group>
            <Progress value={Math.min(row.percent, 100)} color={usageColor(row.percent)} size="sm" aria-label={`Завантаження зміни: ${row.name}`} />
            {row.note && <Text size="xs" c="dimmed">{row.note}</Text>}
          </div>
        ))}
      </SimpleGrid>
      {balance.warning && (
        <Alert color="yellow" p="xs" mt="sm">
          Кур'єри завантажені нерівномірно (різниця {balance.spreadPercent}%): {balance.warning}.
          {canEdit && ' Щоб вирівняти вручну, перетягніть замовлення на картку менш завантаженого кур\'єра.'}
        </Alert>
      )}
    </Card>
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
      <ScrollArea.Autosize mah={520}>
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
      </ScrollArea.Autosize>
    </Stack>
  );
}

// Замовлення дня (усі статуси). Клік — показати на карті.
export function DayOrders({ orders, onFocus }: { orders: OrderListItem[]; onFocus: (orderId: number) => void }) {
  if (orders.length === 0) return <EmptyState title="На цю дату замовлень немає" text="Виберіть іншу дату або додайте замовлення на сторінці «Замовлення»." />;
  return (
    <ScrollArea.Autosize mah={560}>
      <Table highlightOnHover verticalSpacing={4} fz="sm">
        <Table.Tbody>
          {orders.map((order) => (
            <Table.Tr key={order.id} onClick={() => onFocus(order.id)} style={{ cursor: 'pointer' }}>
              <Table.Td>№{order.id} <SourceBadge source={order.source} retryNumber={order.retryNumber} /></Table.Td>
              <Table.Td>
                <Text size="sm">{order.street}, {order.house}</Text>
                <Text size="xs" c="dimmed">{order.customerName} · поверх {order.floor}</Text>
              </Table.Td>
              <Table.Td>{formatKg(order.totalWeightKg)}</Table.Td>
              <Table.Td>{formatWindow(order.windowFrom, order.windowTo) || '—'}</Table.Td>
              <Table.Td><BankBadge bank={order.riverBank} /></Table.Td>
              <Table.Td><StatusBadge code={order.statusCode} /></Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </ScrollArea.Autosize>
  );
}
