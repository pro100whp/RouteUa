import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Button, Card, Group, Modal, Select, SimpleGrid, Stack, Text, Textarea, ThemeIcon } from '@mantine/core';
import { DateInput, TimeInput } from '@mantine/dates';
import { IconAlertTriangle, IconCalendarPlus, IconMapPin, IconPhone, IconX } from '@tabler/icons-react';
import dayjs from 'dayjs';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { AttentionOrder, Customer, Order } from '../../api/types';
import { ConfirmModal } from '../../components/ConfirmModal';
import { Hint } from '../../components/Hint';
import { formatDate, formatTime, formatWindow, plural, todayIso } from '../../utils/format';

// Невдалі доставки, де вичерпано 2 повторні спроби: система більше не планує їх сама — вирішує диспетчер.
export function AttentionBlock() {
  const attention = useQuery({ queryKey: ['orders', 'attention'], queryFn: () => api<AttentionOrder[]>('/api/orders/attention') });
  return attention.data?.map((order) => <AttentionCard key={order.id} order={order} />);
}

type Action = 'retry' | 'change' | 'cancel';

function AttentionCard({ order }: { order: AttentionOrder }) {
  const [action, setAction] = useState<Action | null>(null);
  const [cancelReason, setCancelReason] = useState('Не вдалося доставити після повторних спроб');
  const close = () => setAction(null);

  const cancel = useApiMutation(
    () => api(`/api/orders/${order.id}/cancel`, { method: 'POST', body: { reason: cancelReason } }),
    { invalidate: ['orders', 'planning'], success: `Замовлення №${order.id} скасовано`, onSuccess: close },
  );

  const times = plural(order.attemptsCount, 'раз', 'рази', 'разів');
  const window = formatWindow(order.windowFrom, order.windowTo);
  return (
    <Card withBorder padding="md" style={{ borderLeft: '4px solid var(--mantine-color-orange-6)' }}>
      <Group gap="xs" wrap="nowrap" align="flex-start">
        <ThemeIcon variant="light" color="orange" size="md"><IconAlertTriangle size={16} /></ThemeIcon>
        <Text fw={600}>
          Замовлення №{order.id} не вдалося доставити {order.attemptsCount} {times} — автоматичні повтори вичерпано{' '}
          <Hint text="Після 2 невдалих повторів система не планує замовлення сама — потрібне рішення диспетчера." />
        </Text>
      </Group>

      <SimpleGrid cols={{ base: 1, md: 3 }} mt="sm" spacing="lg">
        <Attempts order={order} />
        <div>
          <Text size="sm" fw={500}>Клієнт</Text>
          <Text size="sm">{order.customerName}, {order.customerPhone}</Text>
          <Text size="sm" c="dimmed">{order.addressText} · {window || 'будь-який час'}</Text>
          <Button mt="xs" size="xs" variant="light" leftSection={<IconPhone size={14} />} component="a" href={`tel:${order.customerPhone}`}>
            Подзвонити
          </Button>
        </div>
        <NoteField order={order} />
      </SimpleGrid>

      <Group gap="xs" mt="md">
        <Button size="xs" leftSection={<IconCalendarPlus size={14} />} onClick={() => setAction('retry')}>Запланувати ще раз (на дату…)</Button>
        <Button size="xs" variant="default" leftSection={<IconMapPin size={14} />} onClick={() => setAction('change')}>Змінити адресу/вікно</Button>
        <Button size="xs" variant="subtle" color="red" leftSection={<IconX size={14} />} onClick={() => setAction('cancel')}>Скасувати замовлення (з причиною)</Button>
      </Group>

      {(action === 'retry' || action === 'change') && <RetryModal order={order} withDetails={action === 'change'} onClose={close} />}
      {action === 'cancel' && (
        <ConfirmModal
          title={`Скасувати замовлення №${order.id}?`}
          message="Більше не намагатимемось доставити. Замовлення лишиться в історії та звітах."
          confirmLabel="Скасувати замовлення"
          isLoading={cancel.isPending}
          onConfirm={() => cancel.mutate(undefined)}
          onClose={close}
        >
          <Textarea label="Причина" maxLength={300} autosize minRows={2} value={cancelReason} onChange={(e) => setCancelReason(e.currentTarget.value)} />
        </ConfirmModal>
      )}
    </Card>
  );
}

// «відмова» у списку спроб читається зрозуміліше як «клієнт відмовився».
const reasonText = (reason: string) => (reason === 'відмова' ? 'клієнт відмовився' : reason);

function Attempts({ order }: { order: AttentionOrder }) {
  const missing = order.attemptsCount - order.attempts.length;
  return (
    <div>
      <Text size="sm" fw={500}>Історія спроб</Text>
      <Stack gap={4} mt={2}>
        {missing > 0 && <Text size="sm" c="dimmed">Про {missing === 1 ? 'першу спробу' : `перші ${missing} спроби`} записів немає</Text>}
        {order.attempts.map((a) => (
          <div key={a.orderId}>
            <Text size="sm">{a.number}. {formatDate(a.date)} · {a.courierName ?? 'кур\'єра не призначено'} — <b>{reasonText(a.reason)}</b></Text>
            {a.details && <Text size="xs" c="dimmed" pl="md">{a.details}</Text>}
          </div>
        ))}
      </Stack>
    </div>
  );
}

function NoteField({ order }: { order: AttentionOrder }) {
  const [note, setNote] = useState(order.dispatcherNote ?? '');
  const save = useApiMutation(
    () => api(`/api/orders/${order.id}/note`, { method: 'PUT', body: { note } }),
    { invalidate: ['orders'], success: 'Нотатку збережено' },
  );
  const isChanged = note.trim() !== (order.dispatcherNote ?? '');
  return (
    <div>
      <Textarea label="Нотатка диспетчера" placeholder="Наприклад: домовились на суботу після 12:00" maxLength={500} autosize minRows={2}
        value={note} onChange={(e) => setNote(e.currentTarget.value)} />
      {isChanged && <Button mt="xs" size="xs" variant="light" loading={save.isPending} onClick={() => save.mutate(undefined)}>Зберегти нотатку</Button>}
    </div>
  );
}

// Нова спроба на дату. withDetails — разом зі зміною адреси або вікна доставки.
function RetryModal({ order, withDetails, onClose }: { order: AttentionOrder; withDetails: boolean; onClose: () => void }) {
  const [date, setDate] = useState<string | null>(dayjs(todayIso()).add(1, 'day').format('YYYY-MM-DD'));
  const [addressId, setAddressId] = useState<string | null>(String(order.customerAddressId));
  const [from, setFrom] = useState(formatTime(order.windowFrom));
  const [to, setTo] = useState(formatTime(order.windowTo));
  const customer = useQuery({
    queryKey: ['customer', order.customerId],
    queryFn: () => api<Customer>(`/api/customers/${order.customerId}`),
    enabled: withDetails,
  });

  const retry = useApiMutation(
    () => api<Order>(`/api/orders/${order.id}/retry`, {
      method: 'POST',
      body: {
        deliveryDate: date,
        ...(withDetails && { customerAddressId: Number(addressId), windowFrom: from ? `${from}:00` : null, windowTo: to ? `${to}:00` : null }),
      },
    }),
    {
      invalidate: ['orders', 'planning'],
      success: (created) => ({
        text: `Створено замовлення №${created.id} на ${formatDate(created.deliveryDate)} (${order.customerName}).`,
        link: { to: `/orders?date=${created.deliveryDate}`, label: 'Переглянути' },
      }),
      onSuccess: onClose,
    },
  );

  const wrongWindow = !!from && !!to && from >= to;
  return (
    <Modal opened onClose={onClose} title={withDetails ? `Змінити адресу або вікно — №${order.id}` : `Запланувати ще раз — №${order.id}`}>
      <Stack gap="sm">
        <Text size="sm">
          Створимо нове замовлення з тими самими товарами. Воно з'явиться на «Плануванні» на вибрану дату — далі побудуйте маршрути як звичайно.
        </Text>
        <DateInput label="Дата доставки" value={date} onChange={setDate} valueFormat="DD.MM.YYYY" minDate={todayIso()} />
        {withDetails && (
          <>
            <Select label="Адреса клієнта" allowDeselect={false} value={addressId} onChange={setAddressId} disabled={customer.isLoading}
              description="Нову адресу можна додати на сторінці «Клієнти»"
              data={customer.data?.addresses.map((a) => ({ value: String(a.id), label: a.fullText })) ?? [{ value: String(order.customerAddressId), label: order.addressText }]} />
            <Group grow align="flex-start">
              <TimeInput label="Вікно з" value={from} onChange={(e) => setFrom(e.currentTarget.value)} error={wrongWindow && 'Має бути раніше за кінець'} />
              <TimeInput label="Вікно до" value={to} onChange={(e) => setTo(e.currentTarget.value)} />
            </Group>
          </>
        )}
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>Закрити</Button>
          <Button loading={retry.isPending} disabled={!date || !addressId || wrongWindow} onClick={() => retry.mutate(undefined)}>Запланувати</Button>
        </Group>
      </Stack>
    </Modal>
  );
}
