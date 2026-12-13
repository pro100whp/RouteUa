import { useQuery } from '@tanstack/react-query';
import { Anchor, Button, CopyButton, Group, Modal, Paper, Text, Timeline } from '@mantine/core';
import { api } from '../../api/client';
import type { Order, OrderStatusHistory } from '../../api/types';
import { StatusBadge } from '../../components/Badges';
import { DataState } from '../../components/DataState';
import { formatDateTime } from '../../utils/format';

// Публічне посилання для клієнта: сторінка /t/{токен} без входу (статус, кур'єр, вікно прибуття).
const trackingUrl = (token: string) => `${window.location.origin}/t/${token}`;

// Історія статусів замовлення (хто і коли змінив, причина) + посилання для клієнта.
export function OrderHistoryModal({ orderId, onClose }: { orderId: number; onClose: () => void }) {
  const history = useQuery({
    queryKey: ['order-history', orderId],
    queryFn: () => api<OrderStatusHistory[]>(`/api/orders/${orderId}/history`),
  });
  const order = useQuery({ queryKey: ['orders', orderId], queryFn: () => api<Order>(`/api/orders/${orderId}`) });
  const list = history.data ?? [];
  const token = order.data?.trackingToken;

  return (
    <Modal opened onClose={onClose} title={`Історія замовлення №${orderId}`}>
      {token && (
        <Paper withBorder p="xs" mb="md">
          <Text size="xs" c="dimmed">Посилання для клієнта (без входу):</Text>
          <Group justify="space-between" wrap="nowrap" gap="xs">
            <Anchor href={trackingUrl(token)} target="_blank" size="sm" truncate>{trackingUrl(token)}</Anchor>
            <CopyButton value={trackingUrl(token)}>
              {({ copied, copy }) => (
                <Button size="compact-xs" variant="light" color={copied ? 'green' : 'blue'} onClick={copy}>
                  {copied ? 'Скопійовано' : 'Копіювати'}
                </Button>
              )}
            </CopyButton>
          </Group>
        </Paper>
      )}
      <DataState isLoading={history.isLoading} error={history.error} isEmpty={list.length === 0}>
        <Timeline active={list.length - 1} bulletSize={16}>
          {list.map((entry, index) => (
            <Timeline.Item key={index} title={<StatusBadge code={entry.statusCode} name={entry.statusName} />}>
              <Text size="xs" c="dimmed">
                {formatDateTime(entry.changedAt)}{entry.changedBy ? ` · ${entry.changedBy}` : ''}
              </Text>
              {entry.reason && <Text size="sm">{entry.reason}</Text>}
            </Timeline.Item>
          ))}
        </Timeline>
      </DataState>
    </Modal>
  );
}
