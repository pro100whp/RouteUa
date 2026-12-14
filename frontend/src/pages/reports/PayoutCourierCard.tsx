import { useState } from 'react';
import { ActionIcon, Badge, Button, Card, Checkbox, Collapse, Group, Popover, Progress, Stack, Table, Text } from '@mantine/core';
import { IconCash, IconChevronDown, IconChevronUp, IconHelpCircle } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { BusinessSettings, PayoutCourierTotal, PayoutRow, PayoutsPaid } from '../../api/types';
import { ConfirmModal } from '../../components/ConfirmModal';
import { CourierAvatar } from '../../components/CourierAvatar';
import { DataTable } from '../../components/DataState';
import { formatDate, formatDateTime, formatMoney, plural } from '../../utils/format';
import { num } from './reportUtils';

// Один кур'єр: скільки йому винні, за що, «Виплатити все» і нарахування по днях у розгортанні.
export function PayoutCourierCard({ total, rows, rates, isOwner }: {
  total: PayoutCourierTotal; rows: PayoutRow[]; rates: BusinessSettings | undefined; isOwner: boolean;
}) {
  const [opened, setOpened] = useState(false);
  const [isConfirming, setIsConfirming] = useState(false);
  const unpaid = rows.filter((r) => !r.isPaid);
  const pay = useApiMutation(
    () => api<PayoutsPaid>('/api/reports/payouts/paid', { method: 'PUT', body: { ids: unpaid.map((r) => r.id) } }),
    {
      invalidate: ['reports'],
      success: (paid) => `${total.courierName}: позначено виплаченим ${formatMoney(paid.amount)} за ${paid.count} ${plural(paid.count, 'маршрут', 'маршрути', 'маршрутів')}.`,
      onSuccess: () => setIsConfirming(false),
    },
  );

  const km = rows.reduce((sum, r) => sum + r.km, 0);
  const deliveries = rows.reduce((sum, r) => sum + r.deliveries, 0);
  const paidPercent = total.amount > 0 ? (total.paid / total.amount) * 100 : 0;
  return (
    <Card withBorder padding="md">
      <Group justify="space-between">
        <Group gap="sm" wrap="nowrap">
          <CourierAvatar courierId={total.courierId} name={total.courierName} size="md" />
          <div>
            <Text fw={600}>{total.courierName}</Text>
            <Group gap={4}>
              <Text size="sm" c="dimmed">
                {total.routes} {plural(total.routes, 'маршрут', 'маршрути', 'маршрутів')} · {num(km, 0)} км · {deliveries} {plural(deliveries, 'доставка', 'доставки', 'доставок')}
              </Text>
              {rates && <HowCounted row={rows[rows.length - 1]} rates={rates} />}
            </Group>
          </div>
        </Group>
        <Group gap="md">
          <div style={{ textAlign: 'right' }}>
            <Text size="xs" c="dimmed">до виплати</Text>
            <Text fw={700} fz={24} lh={1.1} className="num" c={total.unpaid > 0 ? undefined : 'dimmed'}>{formatMoney(total.unpaid)}</Text>
          </div>
          {isOwner && (
            <Button leftSection={<IconCash size={16} />} disabled={unpaid.length === 0} onClick={() => setIsConfirming(true)}>Виплатити все</Button>
          )}
          <Button variant="default" onClick={() => setOpened(!opened)} aria-expanded={opened}
            rightSection={opened ? <IconChevronUp size={16} /> : <IconChevronDown size={16} />}>
            По днях
          </Button>
        </Group>
      </Group>

      <Progress value={paidPercent} color="teal" size="sm" mt="sm" aria-label={`Виплачено ${Math.round(paidPercent)}%`} />
      <Group justify="space-between" mt={4}>
        <Text size="xs" c="dimmed">виплачено {formatMoney(total.paid)}</Text>
        <Text size="xs" c="dimmed">нараховано {formatMoney(total.amount)}</Text>
      </Group>

      <Collapse expanded={opened}>{opened && <AccrualTable rows={rows} isOwner={isOwner} />}</Collapse>

      {isConfirming && (
        <ConfirmModal color="teal" title={`Виплатити ${formatMoney(total.unpaid)}?`} confirmLabel="Так, виплачено"
          message={`${total.courierName}: ${unpaid.length} ${plural(unpaid.length, 'маршрут', 'маршрути', 'маршрутів')} за вибраний період. Система лише позначить їх виплаченими — самі гроші передайте кур'єру окремо. Позначку можна зняти в розгортанні «По днях».`}
          isLoading={pay.isPending} onConfirm={() => pay.mutate(undefined)} onClose={() => setIsConfirming(false)} />
      )}
    </Card>
  );
}

// Нарахування по днях; власник ставить галочку «виплачено» на окремий день.
function AccrualTable({ rows, isOwner }: { rows: PayoutRow[]; isOwner: boolean }) {
  const setPaid = useApiMutation(
    ({ id, isPaid }: { id: number; isPaid: boolean }) => api<PayoutRow>(`/api/reports/payouts/${id}/paid`, { method: 'PUT', body: { isPaid } }),
    { invalidate: ['reports'], success: (p) => `${formatDate(p.date)}: ${formatMoney(p.amount)} — ${p.isPaid ? 'виплачено' : 'ще не виплачено'}.` },
  );
  return (
    <DataTable>
      <Table.Thead>
        <Table.Tr>
          <Table.Th>Дата</Table.Th><Table.Th ta="right">Км</Table.Th><Table.Th ta="right">Доставки</Table.Th>
          <Table.Th ta="right">Години</Table.Th><Table.Th ta="right">Поверхів пішки</Table.Th><Table.Th ta="right">Сума</Table.Th><Table.Th>Виплачено</Table.Th>
        </Table.Tr>
      </Table.Thead>
      <Table.Tbody>
        {rows.map((p) => (
          <Table.Tr key={p.id}>
            <Table.Td>{formatDate(p.date)}</Table.Td>
            <Table.Td ta="right">{num(p.km)}</Table.Td>
            <Table.Td ta="right">{p.deliveries}</Table.Td>
            <Table.Td ta="right">{num(p.hours)}</Table.Td>
            <Table.Td ta="right">{p.floorsOnFoot || '—'}</Table.Td>
            <Table.Td ta="right" fw={600}>{formatMoney(p.amount)}</Table.Td>
            <Table.Td>
              {isOwner ? (
                <Checkbox checked={p.isPaid} disabled={setPaid.isPending} label={p.paidAt ? formatDateTime(p.paidAt) : 'ще ні'}
                  onChange={(e) => setPaid.mutate({ id: p.id, isPaid: e.currentTarget.checked })} />
              ) : (
                <Badge color={p.isPaid ? 'teal' : 'orange'} variant="light">{p.isPaid ? 'виплачено' : 'ще ні'}</Badge>
              )}
            </Table.Td>
          </Table.Tr>
        ))}
      </Table.Tbody>
    </DataTable>
  );
}

// «Як рахується» — формула на прикладі останнього маршруту цього кур'єра.
function HowCounted({ row, rates }: { row: PayoutRow; rates: BusinessSettings }) {
  const parts = [
    { text: `${num(row.km)} км × ${num(rates.ratePerKm, 2)} ₴`, sum: row.km * rates.ratePerKm },
    { text: `${row.deliveries} ${plural(row.deliveries, 'доставка', 'доставки', 'доставок')} × ${num(rates.ratePerDelivery, 2)} ₴`, sum: row.deliveries * rates.ratePerDelivery },
    { text: `${num(row.hours, 2)} год × ${num(rates.ratePerHour, 2)} ₴`, sum: row.hours * rates.ratePerHour },
    { text: `${row.floorsOnFoot} ${plural(row.floorsOnFoot, 'поверх', 'поверхи', 'поверхів')} пішки без ліфта × ${num(rates.ratePerFloorOnFoot, 2)} ₴`, sum: row.floorsOnFoot * rates.ratePerFloorOnFoot },
  ];
  // Тариф могли змінити після цього маршруту — тоді сума за сьогоднішнім тарифом інша, і про це кажемо.
  const isOldRate = Math.abs(parts.reduce((sum, p) => sum + p.sum, 0) - row.amount) > 0.05;
  return (
    <Popover width={360} withArrow shadow="md">
      <Popover.Target>
        <ActionIcon variant="transparent" color="gray" size="sm" aria-label="Як рахується виплата"><IconHelpCircle size={16} /></ActionIcon>
      </Popover.Target>
      <Popover.Dropdown>
        <Text fw={600} size="sm">Як рахується</Text>
        <Text size="sm" c="dimmed">Кілометри, доставки й години множаться на тариф. Якщо важке замовлення несли сходами, бо ліфт без світла, — додається надбавка за поверхи.</Text>
        <Text size="sm" fw={500} mt="sm">Приклад — маршрут {formatDate(row.date)}:</Text>
        <Stack gap={2} mt={4}>
          {parts.map((p) => (
            <Group key={p.text} justify="space-between" wrap="nowrap">
              <Text size="sm">{p.text}</Text><Text size="sm" className="num">{formatMoney(p.sum)}</Text>
            </Group>
          ))}
          <Group justify="space-between" mt={4} pt={4} style={{ borderTop: '1px solid var(--mantine-color-default-border)' }}>
            <Text size="sm" fw={600}>Нараховано</Text><Text size="sm" fw={600} className="num">{formatMoney(row.amount)}</Text>
          </Group>
        </Stack>
        {isOldRate && <Text size="xs" c="dimmed" mt={6}>Сума трохи інша: маршрут пораховано за тарифом, який діяв того дня.</Text>}
        <Text size="xs" c="dimmed" mt={6}>Тариф змінює власник у «Налаштуваннях».</Text>
      </Popover.Dropdown>
    </Popover>
  );
}
