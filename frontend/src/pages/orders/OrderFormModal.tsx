import { useEffect } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ActionIcon, Button, Group, Loader, Modal, NumberInput, Select, Stack, Text, Textarea } from '@mantine/core';
import { DateInput, TimeInput } from '@mantine/dates';
import { useForm } from '@mantine/form';
import { IconPlus, IconTrash } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useActiveProducts, useApiMutation } from '../../api/hooks';
import type { Customer, CustomerListItem, Order } from '../../api/types';
import { useWorkDate } from '../../layouts/workDate';
import { formatDate, formatKg, formatMoney, formatTime, todayIso } from '../../utils/format';

interface ItemLine { productId: string; quantity: number }

// «09:00» → «09:00:00» (формат TimeOnly для API); порожньо → null.
const toApiTime = (value: string) => (value ? (value.length === 5 ? `${value}:00` : value) : null);

// Створення або редагування замовлення: клієнт → його адреса, дата, вікно, позиції (товар × кількість).
export function OrderFormModal({ orderId, onClose }: { orderId: number | null; onClose: () => void }) {
  const order = useQuery({ queryKey: ['order', orderId], queryFn: () => api<Order>(`/api/orders/${orderId}`), enabled: orderId !== null });
  const isLoading = orderId !== null && order.isLoading;

  return (
    <Modal opened onClose={onClose} size="lg" title={orderId ? `Замовлення №${orderId}` : 'Нове замовлення'}>
      {isLoading ? <Loader /> : <OrderForm order={order.data ?? null} onClose={onClose} />}
    </Modal>
  );
}

function OrderForm({ order, onClose }: { order: Order | null; onClose: () => void }) {
  const customers = useQuery({ queryKey: ['customers', ''], queryFn: () => api<CustomerListItem[]>('/api/customers') });
  const products = useActiveProducts();
  const { date: workDate } = useWorkDate();   // нове замовлення — на день, який зараз переглядають (якщо він не минув)

  const form = useForm({
    initialValues: {
      customerId: order ? String(order.customerId) : '',
      customerAddressId: order ? String(order.customerAddressId) : '',
      deliveryDate: (order?.deliveryDate ?? (workDate > todayIso() ? workDate : todayIso())) as string | null,
      windowFrom: formatTime(order?.windowFrom ?? null),
      windowTo: formatTime(order?.windowTo ?? null),
      comment: order?.comment ?? '',
      items: (order?.items.map((i) => ({ productId: String(i.productId), quantity: i.quantity })) ?? [{ productId: '', quantity: 1 }]) as ItemLine[],
    },
    validate: {
      customerId: (v) => (v ? null : 'Виберіть клієнта'),
      customerAddressId: (v) => (v ? null : 'Виберіть адресу'),
      deliveryDate: (v) => (v ? null : 'Вкажіть дату'),
      items: { productId: (v) => (v ? null : 'Виберіть товар'), quantity: (v) => (v > 0 ? null : 'Більше 0') },
    },
  });

  // Адреси вибраного клієнта; основна підставляється автоматично.
  const customerId = form.values.customerId;
  const customer = useQuery({
    queryKey: ['customer', Number(customerId)],
    queryFn: () => api<Customer>(`/api/customers/${customerId}`),
    enabled: !!customerId,
  });
  const addresses = customer.data?.addresses ?? [];
  useEffect(() => {
    if (!customer.data || addresses.some((a) => String(a.id) === form.values.customerAddressId)) return;
    const preferred = addresses.find((a) => a.isDefault) ?? addresses[0];
    form.setFieldValue('customerAddressId', preferred ? String(preferred.id) : '');
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [customer.data]);

  const save = useApiMutation(
    (values: typeof form.values) =>
      api<Order>(order ? `/api/orders/${order.id}` : '/api/orders', {
        method: order ? 'PUT' : 'POST',
        body: {
          customerAddressId: Number(values.customerAddressId),
          deliveryDate: values.deliveryDate,
          windowFrom: toApiTime(values.windowFrom),
          windowTo: toApiTime(values.windowTo),
          comment: values.comment.trim() || null,
          items: values.items.map((i) => ({ productId: Number(i.productId), quantity: i.quantity })),
        },
      }),
    {
      invalidate: ['orders', 'order', 'planning'],
      success: (saved) => ({
        text: `Замовлення №${saved.id} на ${formatDate(saved.deliveryDate)} збережено (${saved.customerName}).`,
        link: { to: `/orders?date=${saved.deliveryDate}`, label: 'Переглянути' },
      }),
      onSuccess: onClose,
    },
  );

  // У старому замовленні ціна позиції збережена; тут для підсумку беремо поточну ціну товару.
  const productById = new Map((products.data ?? []).map((p) => [String(p.id), p]));
  const productOptions = (products.data ?? []).map((p) => ({ value: String(p.id), label: p.name }));
  order?.items.forEach((i) => {
    if (!productById.has(String(i.productId))) productOptions.push({ value: String(i.productId), label: `${i.productName} (вимкнено)` });
  });
  const totals = form.values.items.reduce(
    (acc, line) => {
      const product = productById.get(line.productId);
      return product ? { kg: acc.kg + product.unitWeightKg * line.quantity, sum: acc.sum + product.price * line.quantity } : acc;
    },
    { kg: 0, sum: 0 },
  );

  return (
    <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
      <Stack>
        <Select
          label="Клієнт"
          searchable
          withAsterisk
          placeholder="Ім'я або телефон"
          disabled={!!order}
          data={(customers.data ?? []).map((c) => ({ value: String(c.id), label: `${c.fullName} · ${c.phone}` }))}
          {...form.getInputProps('customerId')}
        />
        <Select
          label="Адреса доставки"
          withAsterisk
          placeholder={customerId && addresses.length === 0 ? 'У клієнта немає адрес — додайте на сторінці «Клієнти»' : 'Виберіть адресу'}
          data={addresses.map((a) => ({ value: String(a.id), label: a.fullText }))}
          {...form.getInputProps('customerAddressId')}
        />
        <Group grow align="flex-start">
          <DateInput label="Дата доставки" withAsterisk valueFormat="DD.MM.YYYY" minDate={todayIso()} {...form.getInputProps('deliveryDate')} />
          <TimeInput label="Клієнт чекає з" {...form.getInputProps('windowFrom')} />
          <TimeInput label="до (можна не вказувати)" {...form.getInputProps('windowTo')} />
        </Group>

        <Text fw={500} size="sm">Позиції</Text>
        {form.values.items.map((_, index) => (
          <Group key={index} align="flex-start" wrap="nowrap">
            <Select style={{ flex: 1 }} placeholder="Товар" data={productOptions} {...form.getInputProps(`items.${index}.productId`)} />
            <NumberInput w={100} min={1} allowDecimal={false} {...form.getInputProps(`items.${index}.quantity`)} />
            <ActionIcon
              variant="subtle"
              color="red"
              mt={4}
              disabled={form.values.items.length === 1}
              onClick={() => form.removeListItem('items', index)}
              aria-label="Прибрати позицію"
            >
              <IconTrash size={16} />
            </ActionIcon>
          </Group>
        ))}
        <Group justify="space-between">
          <Button variant="subtle" size="xs" leftSection={<IconPlus size={14} />} onClick={() => form.insertListItem('items', { productId: '', quantity: 1 })}>
            Додати позицію
          </Button>
          <Text size="sm" c="dimmed">≈ {formatKg(totals.kg)} · {formatMoney(totals.sum)}</Text>
        </Group>

        <Textarea label="Коментар" autosize minRows={2} {...form.getInputProps('comment')} />
        <Button type="submit" loading={save.isPending}>Зберегти</Button>
      </Stack>
    </form>
  );
}
