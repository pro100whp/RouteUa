import { useEffect } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ActionIcon, Button, Chip, Group, Modal, NumberInput, SegmentedControl, Select, Stack, Switch, Text, Textarea } from '@mantine/core';
import { DateInput, TimeInput } from '@mantine/dates';
import { useForm } from '@mantine/form';
import { IconPlus, IconTrash } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useActiveProducts, useApiMutation } from '../../api/hooks';
import type { Customer, CustomerListItem, RecurringFrequency, RecurringOrder, RecurringSaved } from '../../api/types';
import { savedMessage } from './recurringMessages';
import { formatTime, todayIso } from '../../utils/format';

interface ItemLine { productId: string; quantity: number }

const weekDayNames = ['пн', 'вт', 'ср', 'чт', 'пт', 'сб', 'нд'];

// «09:00» → «09:00:00» (формат TimeOnly для API); порожньо → null.
const toApiTime = (value: string) => (value ? (value.length === 5 ? `${value}:00` : value) : null);

// Шаблон регулярного замовлення: клієнт і адреса, періодичність, вікно доставки, товари.
// Щоранку фоновий сервіс створює з нього замовлення на сьогодні (Source = «Recurring»).
export function RecurringOrderFormModal({ template, onClose }: { template: RecurringOrder | null; onClose: () => void }) {
  const customers = useQuery({ queryKey: ['customers', ''], queryFn: () => api<CustomerListItem[]>('/api/customers') });
  const products = useActiveProducts();

  const form = useForm({
    initialValues: {
      customerId: template ? String(template.customerId) : '',
      customerAddressId: template ? String(template.customerAddressId) : '',
      frequency: (template?.frequency ?? 'WeekDays') as RecurringFrequency,
      intervalDays: template?.intervalDays ?? 7,
      weekDays: (template?.weekDays ?? [1, 3, 5]).map(String),
      startDate: (template?.startDate ?? todayIso()) as string | null,
      windowFrom: formatTime(template?.windowFrom ?? null),
      windowTo: formatTime(template?.windowTo ?? null),
      comment: template?.comment ?? '',
      isActive: template?.isActive ?? true,
      items: (template?.items.map((i) => ({ productId: String(i.productId), quantity: i.quantity })) ?? [{ productId: '', quantity: 1 }]) as ItemLine[],
    },
    validate: {
      customerId: (v) => (v ? null : 'Виберіть клієнта'),
      customerAddressId: (v) => (v ? null : 'Виберіть адресу'),
      startDate: (v) => (v ? null : 'Вкажіть дату початку'),
      intervalDays: (v, values) => (values.frequency !== 'EveryNDays' || (v >= 1 && v <= 365) ? null : 'Від 1 до 365 днів'),
      weekDays: (v, values) => (values.frequency !== 'WeekDays' || v.length > 0 ? null : 'Виберіть хоча б один день'),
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
      api<RecurringSaved>(template ? `/api/recurring-orders/${template.id}` : '/api/recurring-orders', {
        method: template ? 'PUT' : 'POST',
        body: {
          customerAddressId: Number(values.customerAddressId),
          frequency: values.frequency,
          intervalDays: values.frequency === 'EveryNDays' ? values.intervalDays : null,
          weekDays: values.frequency === 'WeekDays' ? values.weekDays.map(Number) : [],
          startDate: values.startDate,
          windowFrom: toApiTime(values.windowFrom),
          windowTo: toApiTime(values.windowTo),
          comment: values.comment.trim() || null,
          isActive: values.isActive,
          items: values.items.map((i) => ({ productId: Number(i.productId), quantity: i.quantity })),
        },
      }),
    { invalidate: ['recurring-orders', 'orders', 'planning'], success: savedMessage, onSuccess: onClose },
  );

  const productOptions = (products.data ?? []).map((p) => ({ value: String(p.id), label: p.name }));
  template?.items.forEach((i) => {
    if (!productOptions.some((o) => o.value === String(i.productId))) productOptions.push({ value: String(i.productId), label: `${i.productName} (вимкнено)` });
  });

  return (
    <Modal opened onClose={onClose} size="lg" title={template ? `Регулярне замовлення №${template.id}` : 'Нове регулярне замовлення'}>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <Select
            label="Клієнт" searchable withAsterisk placeholder="Ім'я або телефон" disabled={!!template}
            data={(customers.data ?? []).map((c) => ({ value: String(c.id), label: `${c.fullName} · ${c.phone}` }))}
            {...form.getInputProps('customerId')}
          />
          <Select
            label="Адреса доставки" withAsterisk
            placeholder={customerId && addresses.length === 0 ? 'У клієнта немає адрес — додайте на сторінці «Клієнти»' : 'Виберіть адресу'}
            data={addresses.map((a) => ({ value: String(a.id), label: a.fullText }))}
            {...form.getInputProps('customerAddressId')}
          />

          <Stack gap={6}>
            <Text fw={500} size="sm">Періодичність</Text>
            <SegmentedControl
              data={[{ value: 'WeekDays', label: 'Дні тижня' }, { value: 'Weekly', label: 'Щотижня' }, { value: 'EveryNDays', label: 'Кожні N днів' }]}
              {...form.getInputProps('frequency')}
            />
            {form.values.frequency === 'WeekDays' && (
              <>
                <Chip.Group multiple {...form.getInputProps('weekDays')}>
                  <Group gap={6}>{weekDayNames.map((name, i) => <Chip key={i} value={String(i + 1)} size="sm">{name}</Chip>)}</Group>
                </Chip.Group>
                {form.errors.weekDays && <Text size="xs" c="red">{form.errors.weekDays}</Text>}
              </>
            )}
            {form.values.frequency === 'Weekly' && <Text size="xs" c="dimmed">У той самий день тижня, що й дата початку.</Text>}
            {form.values.frequency === 'EveryNDays' && (
              <NumberInput label="Кожні, днів" w={160} min={1} max={365} allowDecimal={false} {...form.getInputProps('intervalDays')} />
            )}
          </Stack>

          <Group grow align="flex-start">
            <DateInput label="Дата початку" withAsterisk valueFormat="DD.MM.YYYY" {...form.getInputProps('startDate')} />
            <TimeInput label="Вікно з" {...form.getInputProps('windowFrom')} />
            <TimeInput label="Вікно до" {...form.getInputProps('windowTo')} />
          </Group>

          <Text fw={500} size="sm">Товари</Text>
          {form.values.items.map((_, index) => (
            <Group key={index} align="flex-start" wrap="nowrap">
              <Select style={{ flex: 1 }} placeholder="Товар" data={productOptions} {...form.getInputProps(`items.${index}.productId`)} />
              <NumberInput w={100} min={1} allowDecimal={false} {...form.getInputProps(`items.${index}.quantity`)} />
              <ActionIcon variant="subtle" color="red" mt={4} disabled={form.values.items.length === 1}
                onClick={() => form.removeListItem('items', index)} aria-label="Прибрати товар">
                <IconTrash size={16} />
              </ActionIcon>
            </Group>
          ))}
          <Button variant="subtle" size="xs" w="fit-content" leftSection={<IconPlus size={14} />}
            onClick={() => form.insertListItem('items', { productId: '', quantity: 1 })}>
            Додати товар
          </Button>

          <Textarea label="Коментар (переходить у кожне замовлення)" autosize minRows={2} {...form.getInputProps('comment')} />
          <Switch label="Активне (вимкніть, щоб поставити на паузу)" {...form.getInputProps('isActive', { type: 'checkbox' })} />
          <Button type="submit" loading={save.isPending}>Зберегти</Button>
        </Stack>
      </form>
    </Modal>
  );
}
