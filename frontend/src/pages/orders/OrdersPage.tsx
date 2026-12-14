import { useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { ActionIcon, Button, Group, Select, Table, Text, TextInput, Textarea, Tooltip } from '@mantine/core';
import { DateInput } from '@mantine/dates';
import { useDebouncedValue } from '@mantine/hooks';
import { IconBan, IconHistory, IconPencil, IconPlus, IconSearch } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { OrderListItem } from '../../api/types';
import { BankBadge, SourceBadge, StatusBadge } from '../../components/Badges';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataState, DataTable } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { formatDate, formatKg, formatMoney, formatWindow, todayIso } from '../../utils/format';
import { statusOptions } from '../../utils/statuses';
import { OrderFormModal } from './OrderFormModal';
import { OrderHistoryModal } from './OrderHistoryModal';

const editableStatuses = ['New', 'Planned'];
const finalStatuses = ['Delivered', 'Failed', 'Cancelled'];

// Замовлення на дату: фільтри (дата, статус, берег, пошук), підсумки, створення/редагування, скасування, історія.
// /orders?date=2026-12-15 — посилання з інших сторінок і повідомлень; key — щоб нове посилання змінило дату й на вже відкритій сторінці.
export function OrdersPage() {
  const [searchParams] = useSearchParams();
  const date = searchParams.get('date') ?? todayIso();
  return <OrdersOfDate key={date} initialDate={date} />;
}

function OrdersOfDate({ initialDate }: { initialDate: string }) {
  const [date, setDate] = useState<string | null>(initialDate);
  const [status, setStatus] = useState<string | null>(null);
  const [bank, setBank] = useState<string | null>(null);
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 300);
  const [editing, setEditing] = useState<number | 'new' | null>(null);
  const [historyOf, setHistoryOf] = useState<number | null>(null);
  const [cancelling, setCancelling] = useState<OrderListItem | null>(null);
  const [reason, setReason] = useState('');

  const params = new URLSearchParams({ date: date ?? todayIso(), status: status ?? '', bank: bank ?? '', search: debouncedSearch });
  const orders = useQuery({ queryKey: ['orders', params.toString()], queryFn: () => api<OrderListItem[]>(`/api/orders?${params}`) });
  const list = orders.data ?? [];
  const isFiltered = !!status || !!bank || !!debouncedSearch;
  const clearFilters = () => { setStatus(null); setBank(null); setSearch(''); };

  const cancel = useApiMutation(
    (id: number) => api(`/api/orders/${id}/cancel`, { method: 'POST', body: { reason: reason.trim() || null } }),
    { invalidate: ['orders'], success: () => `Замовлення №${cancelling?.id} скасовано. У маршрути воно більше не потрапить.`, onSuccess: () => setCancelling(null) },
  );

  return (
    <>
      <PageHeader title="Замовлення">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>Нове замовлення</Button>
      </PageHeader>
      <Group mb="md" align="flex-end">
        <DateInput label="Дата доставки" value={date} onChange={setDate} valueFormat="DD.MM.YYYY" w={150} />
        <Select
          label="Статус"
          placeholder="усі"
          clearable
          w={170}
          value={status}
          onChange={setStatus}
          data={statusOptions}
        />
        <Select
          label="Берег"
          placeholder="обидва"
          clearable
          w={130}
          value={bank}
          onChange={setBank}
          data={[{ value: 'Left', label: 'Лівий' }, { value: 'Right', label: 'Правий' }]}
        />
        <TextInput
          label="Пошук"
          leftSection={<IconSearch size={16} />}
          placeholder="Клієнт, телефон, вулиця"
          w={260}
          value={search}
          onChange={(event) => setSearch(event.currentTarget.value)}
        />
      </Group>

      <DataState isLoading={orders.isLoading} error={orders.error} isEmpty={list.length === 0}
        emptyText={isFiltered ? 'За цими фільтрами нічого не знайдено' : `На ${formatDate(date ?? todayIso())} замовлень ще немає`}
        emptyHint={isFiltered ? 'Спробуйте прибрати частину умов.' : 'Додайте замовлення вручну або завантажте список з Excel.'}
        emptyAction={isFiltered
          ? <Button size="xs" variant="light" onClick={clearFilters}>Прибрати фільтри</Button>
          : <Button size="xs" variant="light" component={Link} to="/orders/import">Завантажити з Excel</Button>}>
        <Text size="sm" c="dimmed" mb="xs">
          Замовлень: {list.length} · вага {formatKg(list.reduce((s, o) => s + o.totalWeightKg, 0))} · сума{' '}
          {formatMoney(list.reduce((s, o) => s + o.totalPrice, 0))}
        </Text>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>№</Table.Th>
              <Table.Th>Клієнт</Table.Th>
              <Table.Th>Адреса</Table.Th>
              <Table.Th>Берег</Table.Th>
              <Table.Th>Вікно</Table.Th>
              <Table.Th>Вага</Table.Th>
              <Table.Th>Сума</Table.Th>
              <Table.Th>Статус</Table.Th>
              <Table.Th w={110} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {list.map((order) => (
              <Table.Tr key={order.id}>
                <Table.Td>{order.id}</Table.Td>
                <Table.Td>
                  <Text size="sm" component="div">{order.customerName} <SourceBadge source={order.source} retryNumber={order.retryNumber} /></Text>
                  <Text size="xs" c="dimmed">{order.customerPhone}</Text>
                </Table.Td>
                <Table.Td>
                  <Text size="sm">{order.street}, {order.house}{order.apartment ? `, кв. ${order.apartment}` : ''}</Text>
                  <Text size="xs" c="dimmed">поверх {order.floor}{order.hasLift ? ', ліфт' : ''}</Text>
                </Table.Td>
                <Table.Td><BankBadge bank={order.riverBank} /></Table.Td>
                <Table.Td>{formatWindow(order.windowFrom, order.windowTo) || '—'}</Table.Td>
                <Table.Td>{formatKg(order.totalWeightKg)}</Table.Td>
                <Table.Td>{formatMoney(order.totalPrice)}</Table.Td>
                <Table.Td><StatusBadge code={order.statusCode} /></Table.Td>
                <Table.Td>
                  <Group gap={4} wrap="nowrap">
                    <Tooltip label="Історія статусів">
                      <ActionIcon variant="subtle" onClick={() => setHistoryOf(order.id)}><IconHistory size={16} /></ActionIcon>
                    </Tooltip>
                    {editableStatuses.includes(order.statusCode ?? '') && (
                      <Tooltip label="Редагувати">
                        <ActionIcon variant="subtle" onClick={() => setEditing(order.id)}><IconPencil size={16} /></ActionIcon>
                      </Tooltip>
                    )}
                    {!finalStatuses.includes(order.statusCode ?? '') && (
                      <Tooltip label="Скасувати">
                        <ActionIcon variant="subtle" color="red" onClick={() => { setReason(''); setCancelling(order); }}>
                          <IconBan size={16} />
                        </ActionIcon>
                      </Tooltip>
                    )}
                  </Group>
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </DataTable>
      </DataState>

      {editing && <OrderFormModal orderId={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      {historyOf && <OrderHistoryModal orderId={historyOf} onClose={() => setHistoryOf(null)} />}
      {cancelling && (
        <ConfirmModal
          title={`Скасувати замовлення №${cancelling.id}?`}
          message={`${cancelling.customerName}, ${cancelling.street}, ${cancelling.house}. Замовлення не видаляється — в історії з'явиться статус «Скасовано».`}
          confirmLabel="Скасувати замовлення"
          isLoading={cancel.isPending}
          onConfirm={() => cancel.mutate(cancelling.id)}
          onClose={() => setCancelling(null)}
        >
          <Textarea label="Причина" placeholder="необов'язково" value={reason} onChange={(e) => setReason(e.currentTarget.value)} />
        </ConfirmModal>
      )}
    </>
  );
}
