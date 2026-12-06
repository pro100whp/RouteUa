import { useQuery } from '@tanstack/react-query';
import { Modal, Text, Timeline } from '@mantine/core';
import { api } from '../../api/client';
import type { OrderStatusHistory } from '../../api/types';
import { StatusBadge } from '../../components/Badges';
import { DataState } from '../../components/DataState';
import { formatDateTime } from '../../utils/format';

// Історія статусів замовлення (хто і коли змінив, причина).
export function OrderHistoryModal({ orderId, onClose }: { orderId: number; onClose: () => void }) {
  const history = useQuery({
    queryKey: ['order-history', orderId],
    queryFn: () => api<OrderStatusHistory[]>(`/api/orders/${orderId}/history`),
  });
  const list = history.data ?? [];

  return (
    <Modal opened onClose={onClose} title={`Історія замовлення №${orderId}`}>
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
