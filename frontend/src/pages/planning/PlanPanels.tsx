import { useState } from 'react';
import { Alert, Badge, Card, Chip, Group, List, Progress, ScrollArea, SimpleGrid, Stack, Table, Text } from '@mantine/core';
import type { OrderListItem, PlanExplanation, RoutePlan } from '../../api/types';
import { BankBadge, SourceBadge, StatusBadge } from '../../components/Badges';
import { formatKg, formatWindow } from '../../utils/format';
import { duration, explanationKinds, mentionsOrder, usageColor } from './planningUtils';

// Метрика «до/після»: наївний план (за порядком надходження, порівну) проти оптимізованого, і рівномірність.
export function PlanMetrics({ plan }: { plan: RoutePlan }) {
  const savedMinutes = plan.naiveMinutes && plan.optimizedMinutes != null ? Math.round((1 - plan.optimizedMinutes / plan.naiveMinutes) * 100) : null;
  return (
    <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
      <Card withBorder padding="sm">
        <Text size="xs" c="dimmed">До (наївний план)</Text>
        <Text fw={600}>{plan.naiveKm ?? 0} км · {duration(plan.naiveMinutes)}</Text>
      </Card>
      <Card withBorder padding="sm">
        <Text size="xs" c="dimmed">Після (оптимізований)</Text>
        <Text fw={600}>{plan.optimizedKm ?? 0} км · {duration(plan.optimizedMinutes)}</Text>
      </Card>
      <Card withBorder padding="sm">
        <Text size="xs" c="dimmed">Економія</Text>
        <Text fw={600} c="green">
          {plan.savedKmPercent ?? 0}% км{savedMinutes != null ? ` · ${savedMinutes}% часу` : ''}
        </Text>
      </Card>
    </SimpleGrid>
  );
}

// «Рівномірність»: смужка завантаження зміни кожного кур'єра, середнє, розкид, ціна в км і причина, якщо розкид великий.
export function BalanceCard({ plan }: { plan: RoutePlan }) {
  const { balance } = plan;
  const rows = [
    ...plan.routes.map((r) => ({ id: r.courierId, name: r.courierName, percent: r.shiftUsagePercent, note: '' })),
    ...plan.idleCouriers.map((c) => ({ id: c.courierId, name: c.courierName, percent: 0, note: c.canServe ? '' : 'нічого не підходить' })),
  ];
  const price = balance.priceKm != null && Math.abs(balance.priceKm) >= 0.1 ? balance.priceKm : null;
  return (
    <Card withBorder padding="sm">
      <Group justify="space-between" mb={6}>
        <Text fw={600}>Середнє завантаження {balance.averagePercent}%, розкид {balance.spreadPercent}%</Text>
        <Text size="xs" c="dimmed">
          {balance.economySpreadPercent != null && `До вирівнювання розкид був ${balance.economySpreadPercent}%. `}
          {price != null && `Ціна рівномірності: ${price > 0 ? '+' : ''}${price.toFixed(1)} км.`}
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
        </Alert>
      )}
    </Card>
  );
}

// «Не розміщено»: замовлення поза планом з причиною і пропозицією «на завтра».
export function UnplacedBlock({ plan, orders, onFocus }: { plan: RoutePlan; orders: OrderListItem[]; onFocus: (orderId: number) => void }) {
  const unplaced = orders.filter((o) => plan.unplacedOrderIds.includes(o.id));
  if (unplaced.length === 0) return null;

  return (
    <Alert color="red" title={`Не розміщено: ${unplaced.length}`} p="sm">
      <List size="sm" spacing={4}>
        {unplaced.map((order) => {
          const reason = plan.explanations.find((e) => e.routeStopId == null && mentionsOrder(e.text, order.id));
          return (
            <List.Item key={order.id} onClick={() => onFocus(order.id)} style={{ cursor: 'pointer' }}>
              <Text size="sm" span fw={500}>№{order.id}</Text>{' '}
              <Text size="sm" span>{order.street}, {order.house} · {formatKg(order.totalWeightKg)}</Text>
              {order.windowFrom && <Text size="xs" span c="dimmed"> · вікно {formatWindow(order.windowFrom, order.windowTo)}</Text>}
              {reason && <Text size="xs" c="dimmed">{reason.text}</Text>}
            </List.Item>
          );
        })}
      </List>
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
  if (orders.length === 0) return <Text c="dimmed" ta="center" p="md">На цю дату замовлень немає.</Text>;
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
              <Table.Td><StatusBadge code={order.statusCode} name={order.statusName} /></Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </ScrollArea.Autosize>
  );
}
