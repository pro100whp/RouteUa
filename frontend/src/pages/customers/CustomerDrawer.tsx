import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ActionIcon, Badge, Button, Drawer, Group, NumberInput, Paper, SegmentedControl, Select, Stack, Switch, Text, TextInput } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconPencil, IconPhone, IconPlus, IconTrash } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { Address, Customer, CustomerAddress } from '../../api/types';
import { BankBadge } from '../../components/Badges';
import { LoadingRows } from '../../components/DataState';

// Клієнт збоку: телефон, примітка, адреси. Адреса — це будинок (зі списку або новий — знайдемо на карті) + під'їзд/поверх/квартира.
export function CustomerDrawer({ customerId, onClose }: { customerId: number; onClose: () => void }) {
  const [editing, setEditing] = useState<CustomerAddress | 'new' | null>(null);
  const customer = useQuery({ queryKey: ['customer', customerId], queryFn: () => api<Customer>(`/api/customers/${customerId}`) });

  const remove = useApiMutation(
    (id: number) => api<Customer>(`/api/customers/${customerId}/addresses/${id}`, { method: 'DELETE' }),
    { invalidate: ['customer', 'customers'], success: 'Адресу видалено' },
  );

  return (
    <Drawer opened onClose={onClose} size="lg" title={customer.data?.fullName ?? 'Клієнт'}>
      {customer.isLoading && <LoadingRows rows={4} />}
      <Stack>
        {customer.data && (
          <Group gap="sm">
            <Button size="xs" variant="light" leftSection={<IconPhone size={14} />} component="a" href={`tel:${customer.data.phone}`}>{customer.data.phone}</Button>
            {customer.data.note && <Text size="sm" c="dimmed">{customer.data.note}</Text>}
          </Group>
        )}
        <Text size="sm" fw={600}>Адреси доставки</Text>
        {customer.data?.addresses.length === 0 && <Text c="dimmed">У клієнта ще немає адрес.</Text>}
        {customer.data?.addresses.map((address) => (
          <Paper key={address.id} withBorder p="sm">
            <Group justify="space-between" wrap="nowrap">
              <div>
                <Group gap="xs">
                  <Text fw={500}>{address.fullText}</Text>
                  {address.isDefault && <Badge size="sm">основна</Badge>}
                  <BankBadge bank={address.riverBank} />
                  {address.hasLift && <Badge size="sm" color="gray" variant="light">ліфт</Badge>}
                </Group>
                {address.label && <Text size="sm" c="dimmed">{address.label}</Text>}
              </div>
              <Group gap={4} wrap="nowrap">
                <ActionIcon variant="subtle" onClick={() => setEditing(address)} aria-label="Редагувати"><IconPencil size={16} /></ActionIcon>
                <ActionIcon variant="subtle" color="red" loading={remove.isPending} onClick={() => remove.mutate(address.id)} aria-label="Видалити">
                  <IconTrash size={16} />
                </ActionIcon>
              </Group>
            </Group>
          </Paper>
        ))}

        {editing ? (
          <AddressForm customerId={customerId} address={editing === 'new' ? null : editing} onDone={() => setEditing(null)} />
        ) : (
          <Button variant="light" leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>Додати адресу</Button>
        )}
      </Stack>
    </Drawer>
  );
}

// Форма адреси клієнта. Будинок: «зі списку» (вже є в довіднику) або «новий» (вулиця + номер → геокодування на сервері).
function AddressForm({ customerId, address, onDone }: { customerId: number; address: CustomerAddress | null; onDone: () => void }) {
  const [mode, setMode] = useState<'existing' | 'new'>('existing');
  const buildings = useQuery({ queryKey: ['addresses', ''], queryFn: () => api<Address[]>('/api/addresses') });

  const form = useForm({
    initialValues: {
      addressId: address ? String(address.addressId) : '',
      street: '',
      house: '',
      label: address?.label ?? '',
      entrance: address?.entrance ?? '',
      floor: address?.floor ?? 1,
      apartment: address?.apartment ?? '',
      isDefault: address?.isDefault ?? false,
    },
  });

  const save = useApiMutation(
    (values: typeof form.values) =>
      api<Customer>(address ? `/api/customers/${customerId}/addresses/${address.id}` : `/api/customers/${customerId}/addresses`, {
        method: address ? 'PUT' : 'POST',
        body: {
          addressId: mode === 'existing' && values.addressId ? Number(values.addressId) : null,
          street: mode === 'new' ? values.street : null,
          house: mode === 'new' ? values.house : null,
          label: values.label || null,
          entrance: values.entrance || null,
          floor: values.floor,
          apartment: values.apartment || null,
          isDefault: values.isDefault,
        },
      }),
    { invalidate: ['customer', 'customers', 'addresses'], success: 'Адресу збережено', onSuccess: onDone },
  );

  const buildingOptions = (buildings.data ?? []).map((b) => ({ value: String(b.id), label: `${b.street}, ${b.house}` }));

  return (
    <Paper withBorder p="md" bg="var(--app-bg)">
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack gap="sm">
          <SegmentedControl
            value={mode}
            onChange={(value) => setMode(value as 'existing' | 'new')}
            data={[{ value: 'existing', label: 'Будинок зі списку' }, { value: 'new', label: 'Новий будинок' }]}
          />
          {mode === 'existing' ? (
            <Select label="Будинок" searchable placeholder="Почніть вводити вулицю" data={buildingOptions} {...form.getInputProps('addressId')} />
          ) : (
            <Group grow align="flex-start">
              <TextInput label="Вулиця" placeholder="вул. Хрещатик" {...form.getInputProps('street')} />
              <TextInput label="Будинок" placeholder="22" maw={120} {...form.getInputProps('house')} />
            </Group>
          )}
          {mode === 'new' && <Text size="xs" c="dimmed">Координати, поверховість і берег визначаться автоматично (OpenStreetMap).</Text>}
          <Group grow>
            <TextInput label="Під'їзд" {...form.getInputProps('entrance')} />
            <NumberInput label="Поверх" min={1} max={200} allowDecimal={false} {...form.getInputProps('floor')} />
            <TextInput label="Квартира / офіс" {...form.getInputProps('apartment')} />
          </Group>
          <TextInput label="Мітка" placeholder="дім, офіс…" {...form.getInputProps('label')} />
          <Switch label="Основна адреса" {...form.getInputProps('isDefault', { type: 'checkbox' })} />
          <Group justify="flex-end">
            <Button variant="default" onClick={onDone}>Скасувати</Button>
            <Button type="submit" loading={save.isPending}>Зберегти адресу</Button>
          </Group>
        </Stack>
      </form>
    </Paper>
  );
}
