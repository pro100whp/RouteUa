import { useQuery } from '@tanstack/react-query';
import { Anchor, Button, CopyButton, Divider, Drawer, Group, Paper, Stack, Table, Text, Timeline } from '@mantine/core';
import { IconBan, IconCopy, IconPencil } from '@tabler/icons-react';
import { api } from '../../api/client';
import type { Order, OrderStatusHistory } from '../../api/types';
import { SourceBadge, StatusBadge } from '../../components/Badges';
import { DataState } from '../../components/DataState';
import { formatDate, formatDateTime, formatKg, formatMoney, formatWindow } from '../../utils/format';

// Публічне посилання для клієнта: сторінка /t/{токен} без входу (статус, кур'єр, вікно прибуття).
const trackingUrl = (token: string) => `${window.location.origin}/t/${token}`;

// Деталі замовлення збоку: куди й коли, товари, посилання для клієнта, історія статусів (хто і коли змінив, причина).
export function OrderDrawer({ orderId, onClose, onEdit, onCancel }: {
  orderId: number; onClose: () => void; onEdit: () => void; onCancel: (order: Order) => void;
}) {
  const order = useQuery({ queryKey: ['orders', orderId], queryFn: () => api<Order>(`/api/orders/${orderId}`) });
  const history = useQuery({ queryKey: ['orders', orderId, 'history'], queryFn: () => api<OrderStatusHistory[]>(`/api/orders/${orderId}/history`) });
  const data = order.data;
  const list = history.data ?? [];
  const isFinal = ['Delivered', 'Failed', 'Cancelled'].includes(data?.statusCode ?? '');

  return (
    <Drawer style={{ overflowWrap: 'anywhere' }} opened onClose={onClose} title={<>Замовлення <span className="mono">№{orderId}</span></>}>
      <DataState isLoading={order.isLoading} error={order.error} isEmpty={!data}>
        {data && (
          <Stack gap="md">
            <Group gap={6}>
              <StatusBadge code={data.statusCode} size="lg" />
              <SourceBadge source={data.source} retryNumber={data.retryNumber} />
            </Group>
            <div>
              <Text fw={600}>{data.customerName}</Text>
              <Text size="sm">{data.addressText}</Text>
              <Text size="sm" c="dimmed">{formatDate(data.deliveryDate)} · {formatWindow(data.windowFrom, data.windowTo) || 'у будь-який час'}</Text>
              {data.comment && <Text size="sm" mt={4}>Коментар: {data.comment}</Text>}
            </div>

            <OrderItems order={data} />

            {data.trackingToken && (
              <Paper withBorder p="sm">
                <Text size="xs" c="dimmed">Посилання для клієнта — статус і час прибуття, без входу</Text>
                <Group justify="space-between" wrap="nowrap" gap="xs">
                  <Anchor href={trackingUrl(data.trackingToken)} target="_blank" size="sm" truncate>{trackingUrl(data.trackingToken)}</Anchor>
                  <CopyButton value={trackingUrl(data.trackingToken)}>
                    {({ copied, copy }) => (
                      <Button size="compact-xs" variant="light" color={copied ? 'green' : undefined} leftSection={<IconCopy size={13} />} onClick={copy} style={{ flexShrink: 0 }}>
                        {copied ? 'Скопійовано' : 'Копіювати'}
                      </Button>
                    )}
                  </CopyButton>
                </Group>
              </Paper>
            )}

            {(data.canEdit || !isFinal) && (
              <Group gap="xs">
                {data.canEdit && <Button size="xs" variant="default" leftSection={<IconPencil size={14} />} onClick={onEdit}>Редагувати</Button>}
                {!isFinal && <Button size="xs" variant="subtle" color="red" leftSection={<IconBan size={14} />} onClick={() => onCancel(data)}>Скасувати замовлення</Button>}
              </Group>
            )}

            <Divider label="Історія" labelPosition="left" />
            <DataState isLoading={history.isLoading} error={history.error} isEmpty={list.length === 0}>
              <Timeline active={list.length - 1} bulletSize={14} lineWidth={2}>
                {list.map((entry, index) => (
                  <Timeline.Item key={index} title={<StatusBadge code={entry.statusCode} />}>
                    <Text size="xs" c="dimmed">{formatDateTime(entry.changedAt)}{entry.changedBy ? ` · ${entry.changedBy}` : ''}</Text>
                    {entry.reason && <Text size="sm">{entry.reason}</Text>}
                  </Timeline.Item>
                ))}
              </Timeline>
            </DataState>
          </Stack>
        )}
      </DataState>
    </Drawer>
  );
}

function OrderItems({ order }: { order: Order }) {
  const weight = order.items.reduce((sum, i) => sum + i.quantity * i.unitWeightKg, 0);
  const price = order.items.reduce((sum, i) => sum + i.quantity * i.unitPrice, 0);
  return (
    <Table>
      <Table.Tbody>
        {order.items.map((item) => (
          <Table.Tr key={item.productId}>
            <Table.Td pl={0}>{item.productName}</Table.Td>
            <Table.Td ta="right" style={{ whiteSpace: 'nowrap' }}>{item.quantity} × {formatMoney(item.unitPrice)}</Table.Td>
          </Table.Tr>
        ))}
        <Table.Tr fw={600}>
          <Table.Td pl={0}>Разом · {formatKg(weight)}</Table.Td>
          <Table.Td ta="right" style={{ whiteSpace: 'nowrap' }}>{formatMoney(price)}</Table.Td>
        </Table.Tr>
      </Table.Tbody>
    </Table>
  );
}
