import { useState } from 'react';
import { useSearchParams } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Button, Table, Text } from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { IconMapPin, IconPencil, IconPlus, IconTrash } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { CustomerListItem } from '../../api/types';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataState, DataTable } from '../../components/DataState';
import { SearchInput } from '../../components/ListFilters';
import { PageHeader } from '../../components/PageHeader';
import { RowMenu } from '../../components/RowMenu';
import { rowProps } from '../../utils/rowProps';
import { CustomerDrawer } from './CustomerDrawer';
import { CustomerFormModal } from './CustomerFormModal';

// Клієнти бізнесу: пошук на сервері (ім'я, телефон, вулиця), форма клієнта, адреси — у панелі збоку.
// /customers?customer=7 — посилання зі швидкого пошуку: одразу відкриває панель.
export function CustomersPage() {
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 300);
  const [editing, setEditing] = useState<CustomerListItem | 'new' | null>(null);
  const [searchParams, setSearchParams] = useSearchParams();
  const openedId = Number(searchParams.get('customer')) || null;
  const open = (id: number | null) => setSearchParams(id ? { customer: String(id) } : {}, { replace: true });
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
      <div style={{ marginBottom: 'var(--mantine-spacing-sm)' }}>
        <SearchInput value={search} onChange={setSearch} placeholder="Ім'я, телефон або вулиця" />
      </div>

      <DataState isLoading={customers.isLoading} error={customers.error} isEmpty={(customers.data ?? []).length === 0}
        emptyText={debouncedSearch ? 'Нікого не знайдено' : 'Клієнтів ще немає'}
        emptyHint={debouncedSearch ? 'Спробуйте частину імені, останні цифри телефону або вулицю.' : 'Додайте першого клієнта або завантажте замовлення з Excel — клієнти з файлу створяться самі.'}>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Клієнт</Table.Th>
              <Table.Th>Телефон</Table.Th>
              <Table.Th>Основна адреса</Table.Th>
              <Table.Th ta="right">Адрес</Table.Th>
              <Table.Th w={50} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {(customers.data ?? []).map((customer) => (
              <Table.Tr key={customer.id} {...rowProps(() => open(customer.id))}>
                <Table.Td>
                  <Text size="sm">{customer.fullName}</Text>
                  {customer.note && <Text size="xs" c="dimmed">{customer.note}</Text>}
                </Table.Td>
                <Table.Td>{customer.phone}</Table.Td>
                <Table.Td>{customer.defaultAddress ?? <Text c="dimmed" size="sm">немає</Text>}</Table.Td>
                <Table.Td ta="right">{customer.addressCount}</Table.Td>
                <Table.Td>
                  <RowMenu label={customer.fullName} actions={[
                    { label: 'Адреси клієнта', icon: <IconMapPin size={16} />, onClick: () => open(customer.id) },
                    { label: 'Редагувати', icon: <IconPencil size={16} />, onClick: () => setEditing(customer) },
                    { label: 'Видалити', icon: <IconTrash size={16} />, isDanger: true, onClick: () => setDeleting(customer) },
                  ]} />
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
          onCreated={open} // одразу запропонувати додати адресу новому клієнту
        />
      )}
      {openedId && <CustomerDrawer customerId={openedId} onClose={() => open(null)} />}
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
