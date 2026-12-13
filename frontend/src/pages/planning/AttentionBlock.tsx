import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Group, Modal, Stack, Text } from '@mantine/core';
import { DateInput } from '@mantine/dates';
import dayjs from 'dayjs';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { AttentionOrder } from '../../api/types';
import { ConfirmModal } from '../../components/ConfirmModal';
import { formatDate, todayIso } from '../../utils/format';

// «Потребує уваги диспетчера»: невдалі доставки, де вичерпано 2 повторні спроби.
// Рішення — «Запланувати ще раз» (нове замовлення на дату) або «Скасувати».
export function AttentionBlock() {
  const attention = useQuery({ queryKey: ['orders', 'attention'], queryFn: () => api<AttentionOrder[]>('/api/orders/attention') });
  const [retry, setRetry] = useState<AttentionOrder | null>(null);
  const [cancel, setCancel] = useState<AttentionOrder | null>(null);

  const cancelOrder = useApiMutation(
    (order: AttentionOrder) => api(`/api/orders/${order.id}/cancel`, { method: 'POST', body: { reason: 'Вичерпано повторні спроби доставки' } }),
    { invalidate: ['orders', 'planning'], success: 'Замовлення скасовано', onSuccess: () => setCancel(null) },
  );

  const list = attention.data ?? [];
  if (list.length === 0) return null;

  return (
    <Alert color="orange" title={`Потребує уваги диспетчера: ${list.length}`} p="sm">
      <Stack gap={6}>
        {list.map((order) => (
          <Group key={order.id} justify="space-between" wrap="nowrap" align="flex-start">
            <div>
              <Text size="sm">
                <b>№{order.id}</b> · {formatDate(order.deliveryDate)} · {order.customerName}, {order.customerPhone}
              </Text>
              <Text size="xs" c="dimmed">{order.addressText} · спроба {order.retryNumber + 1}{order.failReason ? ` · ${order.failReason}` : ''}</Text>
            </div>
            <Group gap={4} wrap="nowrap">
              <Button size="compact-xs" variant="light" onClick={() => setRetry(order)}>Запланувати ще раз</Button>
              <Button size="compact-xs" variant="subtle" color="red" onClick={() => setCancel(order)}>Скасувати</Button>
            </Group>
          </Group>
        ))}
      </Stack>

      {retry && <RetryModal order={retry} onClose={() => setRetry(null)} />}
      {cancel && (
        <ConfirmModal
          title={`Скасувати замовлення №${cancel.id}?`}
          message="Повторних спроб більше не буде. Замовлення лишиться в історії та звітах."
          confirmLabel="Скасувати замовлення"
          isLoading={cancelOrder.isPending}
          onConfirm={() => cancelOrder.mutate(cancel)}
          onClose={() => setCancel(null)}
        />
      )}
    </Alert>
  );
}

function RetryModal({ order, onClose }: { order: AttentionOrder; onClose: () => void }) {
  const [date, setDate] = useState<string | null>(dayjs().add(1, 'day').format('YYYY-MM-DD'));
  const retry = useApiMutation(
    () => api(`/api/orders/${order.id}/retry`, { method: 'POST', body: { deliveryDate: date } }),
    { invalidate: ['orders', 'planning'], success: `Створено нову спробу для №${order.id}`, onSuccess: onClose },
  );
  return (
    <Modal opened onClose={onClose} title={`Запланувати ще раз №${order.id}`}>
      <Text size="sm" mb="sm">Буде створено нове замовлення з тими самими товарами (поза лімітом автоматичних спроб).</Text>
      <DateInput label="Дата доставки" value={date} onChange={setDate} valueFormat="DD.MM.YYYY" minDate={todayIso()} />
      <Group justify="flex-end" mt="md">
        <Button variant="default" onClick={onClose}>Скасувати</Button>
        <Button loading={retry.isPending} disabled={!date} onClick={() => retry.mutate(undefined)}>Запланувати</Button>
      </Group>
    </Modal>
  );
}
