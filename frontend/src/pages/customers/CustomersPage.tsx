import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ActionIcon, Button, Group, Table, Text, TextInput, Tooltip } from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { IconMapPin, IconPencil, IconPlus, IconSearch, IconTrash } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { CustomerListItem } from '../../api/types';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataState, DataTable } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { CustomerAddressesModal } from './CustomerAddressesModal';
import { CustomerFormModal } from './CustomerFormModal';

// Клієнти бізнесу: пошук на сервері (ім'я, телефон, вулиця), форма клієнта, керування його адресами.
export function CustomersPage() {
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 300);
  const [editing, setEditing] = useState<CustomerListItem | 'new' | null>(null);
  const [addressesOf, setAddressesOf] = useState<number | null>(null);
  const [deleting, setDeleting] = useState<CustomerListItem | null>(null);

  const customers = useQuery({
    queryKey: ['customers', debouncedSearch],
    queryFn: () => api<CustomerListItem[]>(`/api/customers?search=${encodeURIComponent(debouncedSearch)}`),
  });

  const remove = useApiMutation((id: number) => api(`/api/customers/${id}`, { method: 'DELETE' }), {
    invalidate: ['customers'],
    success: 'Клієнта видалено',
    onSuccess: () => setDeleting(null),
  });

  return (
    <>
      <PageHeader title="Клієнти">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>Додати клієнта</Button>
      </PageHeader>
      <TextInput
        mb="md"
        w={360}
        leftSection={<IconSearch size={16} />}
        placeholder="Ім'я, телефон або вулиця"
        value={search}
        onChange={(event) => setSearch(event.currentTarget.value)}
      />

      <DataState isLoading={customers.isLoading} error={customers.error} isEmpty={(customers.data ?? []).length === 0}
        emptyText={debouncedSearch ? 'Нікого не знайдено' : 'Клієнтів ще немає'}
        emptyHint={debouncedSearch ? 'Спробуйте частину імені, останні цифри телефону або вулицю.' : 'Додайте першого клієнта або завантажте замовлення з Excel — клієнти з файлу створяться самі.'}>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Клієнт</Table.Th>
              <Table.Th>Телефон</Table.Th>
              <Table.Th>Основна адреса</Table.Th>
              <Table.Th>Адрес</Table.Th>
              <Table.Th w={120} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {(customers.data ?? []).map((customer) => (
              <Table.Tr key={customer.id}>
                <Table.Td>
                  <Text size="sm">{customer.fullName}</Text>
                  {customer.note && <Text size="xs" c="dimmed">{customer.note}</Text>}
                </Table.Td>
                <Table.Td>{customer.phone}</Table.Td>
                <Table.Td>{customer.defaultAddress ?? <Text c="dimmed" size="sm">немає</Text>}</Table.Td>
                <Table.Td>{customer.addressCount}</Table.Td>
                <Table.Td>
                  <Group gap={4} wrap="nowrap">
                    <Tooltip label="Адреси клієнта">
                      <ActionIcon variant="subtle" onClick={() => setAddressesOf(customer.id)}><IconMapPin size={16} /></ActionIcon>
                    </Tooltip>
                    <Tooltip label="Редагувати">
                      <ActionIcon variant="subtle" onClick={() => setEditing(customer)}><IconPencil size={16} /></ActionIcon>
                    </Tooltip>
                    <Tooltip label="Видалити">
                      <ActionIcon variant="subtle" color="red" onClick={() => setDeleting(customer)}><IconTrash size={16} /></ActionIcon>
                    </Tooltip>
                  </Group>
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </DataTable>
      </DataState>

      {editing && (
        <CustomerFormModal
          customer={editing === 'new' ? null : editing}
          onClose={() => setEditing(null)}
          onCreated={(id) => setAddressesOf(id)} // одразу запропонувати додати адресу новому клієнту
        />
      )}
      {addressesOf && <CustomerAddressesModal customerId={addressesOf} onClose={() => setAddressesOf(null)} />}
      {deleting && (
        <ConfirmModal
          title="Видалити клієнта?"
          message={`${deleting.fullName} буде видалено разом з адресами. Клієнта із замовленнями видалити не можна.`}
          confirmLabel="Видалити"
          isLoading={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id)}
          onClose={() => setDeleting(null)}
        />
      )}
    </>
  );
}
