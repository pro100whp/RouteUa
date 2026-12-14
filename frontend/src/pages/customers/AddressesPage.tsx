import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ActionIcon, Button, Group, Modal, NumberInput, Select, Stack, Switch, Table, Text, TextInput, Tooltip } from '@mantine/core';
import { useForm } from '@mantine/form';
import { useDebouncedValue } from '@mantine/hooks';
import { IconPencil, IconPlus, IconSearch, IconTrash } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { Address } from '../../api/types';
import { BankBadge } from '../../components/Badges';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataState, DataTable } from '../../components/DataState';
import { Hint } from '../../components/Hint';
import { PageHeader } from '../../components/PageHeader';

// Довідник будинків (спільний для всіх бізнесів): координати, поверховість, ліфт, берег Дніпра.
export function AddressesPage() {
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 300);
  const [editing, setEditing] = useState<Address | 'new' | null>(null);
  const [deleting, setDeleting] = useState<Address | null>(null);

  const addresses = useQuery({
    queryKey: ['addresses', debouncedSearch],
    queryFn: () => api<Address[]>(`/api/addresses?search=${encodeURIComponent(debouncedSearch)}`),
  });

  const remove = useApiMutation((id: number) => api(`/api/addresses/${id}`, { method: 'DELETE' }), {
    invalidate: ['addresses'],
    success: 'Адресу видалено',
    onSuccess: () => setDeleting(null),
  });

  return (
    <>
      <PageHeader title="Адреси (будинки)">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>Додати будинок</Button>
      </PageHeader>
      <TextInput
        mb="md"
        w={360}
        leftSection={<IconSearch size={16} />}
        placeholder="Вулиця або номер будинку"
        value={search}
        onChange={(event) => setSearch(event.currentTarget.value)}
      />

      <DataState isLoading={addresses.isLoading} error={addresses.error} isEmpty={(addresses.data ?? []).length === 0}
        emptyText={debouncedSearch ? 'Такого будинку немає' : 'Будинків ще немає'}
        emptyHint={debouncedSearch ? 'Перевірте написання вулиці або додайте будинок.' : 'Будинки з\'являються самі, коли ви додаєте адресу клієнту.'}>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Адреса</Table.Th>
              <Table.Th>Координати</Table.Th>
              <Table.Th>Поверхів</Table.Th>
              <Table.Th>Ліфт</Table.Th>
              <Table.Th><Group gap={4} wrap="nowrap">Берег <Hint text="Лівий чи правий берег Дніпра. Система намагається не ганяти кур'єра через мости без потреби." /></Group></Table.Th>
              <Table.Th>Клієнтів</Table.Th>
              <Table.Th w={90} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {(addresses.data ?? []).map((address) => (
              <Table.Tr key={address.id}>
                <Table.Td>{address.street}, {address.house}</Table.Td>
                <Table.Td><Text size="xs" c="dimmed">{address.latitude.toFixed(5)}, {address.longitude.toFixed(5)}</Text></Table.Td>
                <Table.Td>{address.floors ?? '—'}</Table.Td>
                <Table.Td>{address.hasLift ? 'так' : 'ні'}</Table.Td>
                <Table.Td><BankBadge bank={address.riverBank} /></Table.Td>
                <Table.Td>{address.customerAddressCount}</Table.Td>
                <Table.Td>
                  <Group gap={4} wrap="nowrap">
                    <Tooltip label="Редагувати">
                      <ActionIcon variant="subtle" onClick={() => setEditing(address)}><IconPencil size={16} /></ActionIcon>
                    </Tooltip>
                    <Tooltip label="Видалити">
                      <ActionIcon variant="subtle" color="red" onClick={() => setDeleting(address)}><IconTrash size={16} /></ActionIcon>
                    </Tooltip>
                  </Group>
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </DataTable>
      </DataState>

      {editing && <AddressForm address={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      {deleting && (
        <ConfirmModal
          title="Видалити будинок?"
          message={`${deleting.street}, ${deleting.house}. Будинок, який використовують клієнти, видалити не можна.`}
          confirmLabel="Видалити"
          isLoading={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id)}
          onClose={() => setDeleting(null)}
        />
      )}
    </>
  );
}

// Форма будинку. Якщо координати не вказати — сервер знайде їх через OpenStreetMap.
function AddressForm({ address, onClose }: { address: Address | null; onClose: () => void }) {
  const form = useForm({
    initialValues: {
      street: address?.street ?? '',
      house: address?.house ?? '',
      latitude: (address?.latitude ?? '') as number | string,
      longitude: (address?.longitude ?? '') as number | string,
      floors: (address?.floors ?? '') as number | string,
      hasLift: address?.hasLift ?? false,
      riverBank: address?.riverBank ?? '',
    },
    validate: {
      street: (v) => (v.trim() ? null : 'Вкажіть вулицю'),
      house: (v) => (v.trim() ? null : 'Вкажіть номер будинку'),
    },
  });

  const toNumber = (v: number | string) => (v === '' ? null : Number(v));
  const save = useApiMutation(
    (values: typeof form.values) =>
      api<Address>(address ? `/api/addresses/${address.id}` : '/api/addresses', {
        method: address ? 'PUT' : 'POST',
        body: {
          street: values.street,
          house: values.house,
          latitude: toNumber(values.latitude),
          longitude: toNumber(values.longitude),
          floors: toNumber(values.floors),
          // новий будинок: якщо перемикач не чіпали — сервер визначить ліфт за поверховістю
          hasLift: address || form.isDirty('hasLift') ? values.hasLift : null,
          riverBank: values.riverBank || null,
        },
      }),
    { invalidate: ['addresses'], success: 'Адресу збережено', onSuccess: onClose },
  );

  return (
    <Modal opened onClose={onClose} title={address ? 'Редагування будинку' : 'Новий будинок'}>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <Group grow align="flex-start">
            <TextInput label="Вулиця" placeholder="вул. Хрещатик" withAsterisk {...form.getInputProps('street')} />
            <TextInput label="Будинок" placeholder="22" withAsterisk maw={120} {...form.getInputProps('house')} />
          </Group>
          <Text size="xs" c="dimmed">
            Координати можна не заповнювати — їх буде знайдено автоматично (OpenStreetMap). Берег визначається за координатами.
          </Text>
          <Group grow>
            <NumberInput label="Широта" decimalScale={7} {...form.getInputProps('latitude')} />
            <NumberInput label="Довгота" decimalScale={7} {...form.getInputProps('longitude')} />
          </Group>
          <Group grow align="flex-end">
            <NumberInput label="Поверхів" min={1} max={200} allowDecimal={false} {...form.getInputProps('floors')} />
            <Select
              label="Берег"
              placeholder="автоматично"
              clearable
              data={[{ value: 'Left', label: 'Лівий' }, { value: 'Right', label: 'Правий' }]}
              {...form.getInputProps('riverBank')}
            />
          </Group>
          <Switch label="Є ліфт" {...form.getInputProps('hasLift', { type: 'checkbox' })} />
          <Button type="submit" loading={save.isPending}>Зберегти</Button>
        </Stack>
      </form>
    </Modal>
  );
}
