import { useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Button, Group, Table, Text, Textarea } from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { IconBan, IconEye, IconPencil, IconPlus } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { OrderListItem } from '../../api/types';
import { BankBadge, SourceBadge, StatusBadge } from '../../components/Badges';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataState, DataTable } from '../../components/DataState';
import { FilterChips } from '../../components/FilterChips';
import { SearchInput } from '../../components/ListFilters';
import { PageHeader } from '../../components/PageHeader';
import { RowMenu } from '../../components/RowMenu';
import { useWorkDate } from '../../layouts/workDate';
import { formatDate, formatKg, formatMoney, formatWindow } from '../../utils/format';
import { rowProps } from '../../utils/rowProps';
import { statusOptions } from '../../utils/statuses';
import { OrderDrawer } from './OrderDrawer';
import { OrderFormModal } from './OrderFormModal';

const editableStatuses = ['New', 'Planned'];
const finalStatuses = ['Delivered', 'Failed', 'Cancelled'];

type BankFilter = 'all' | 'Left' | 'Right';

// Замовлення на робочу дату (верхня панель): пошук, чипи статусів і берега, деталі збоку, створення, редагування, скасування.
// /orders?date=2026-12-15&order=128 — посилання з пошуку й повідомлень: дату змінює OfficeLayout, деталі відкриваються тут.
export function OrdersPage() {
  const { date } = useWorkDate();
  const [searchParams, setSearchParams] = useSearchParams();
  const openedId = Number(searchParams.get('order')) || null;
  const [status, setStatus] = useState('all');
  const [bank, setBank] = useState<BankFilter>('all');
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 300);
  const [editing, setEditing] = useState<number | 'new' | null>(null);
  const [cancelling, setCancelling] = useState<{ id: number; text: string } | null>(null);
  const [reason, setReason] = useState('');

  const params = new URLSearchParams({ date, search: debouncedSearch });
  const orders = useQuery({ queryKey: ['orders', params.toString()], queryFn: () => api<OrderListItem[]>(`/api/orders?${params}`) });
  // Статус і берег фільтруємо тут — щоб на чипах була кількість замовлень кожного статусу.
  const all = orders.data ?? [];
  const statusOf = (order: OrderListItem) => (order.statusCode === 'InDelivery' ? 'Arrived' : order.statusCode);
  const list = all.filter((o) => (status === 'all' || statusOf(o) === status) && (bank === 'all' || o.riverBank === bank));
  const isFiltered = status !== 'all' || bank !== 'all' || !!debouncedSearch;
  const clearFilters = () => { setStatus('all'); setBank('all'); setSearch(''); };
  const statusChips = statusOptions
    .map((option) => ({ ...option, count: all.filter((o) => statusOf(o) === option.value).length }))
    .filter((option) => option.count > 0 || option.value === status);

  const open = (id: number | null) => setSearchParams(id ? { order: String(id) } : {}, { replace: true });
  const askCancel = (id: number, text: string) => { setReason(''); setCancelling({ id, text }); };
  const cancel = useApiMutation(
    (id: number) => api(`/api/orders/${id}/cancel`, { method: 'POST', body: { reason: reason.trim() || null } }),
    { invalidate: ['orders'], success: () => `Замовлення №${cancelling?.id} скасовано. У маршрути воно більше не потрапить.`, onSuccess: () => setCancelling(null) },
  );

  return (
    <>
      <PageHeader title="Замовлення">
        <Text size="sm" c="dimmed">
          {list.length} на {formatDate(date)} · {formatKg(list.reduce((s, o) => s + o.totalWeightKg, 0))} · {formatMoney(list.reduce((s, o) => s + o.totalPrice, 0))}
        </Text>
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>Нове замовлення</Button>
      </PageHeader>
      <Group mb="sm">
        <SearchInput value={search} onChange={setSearch} placeholder="Клієнт, телефон, вулиця, №" />
        <FilterChips label="Статус" value={status} onChange={setStatus} options={[{ value: 'all', label: 'Усі', count: all.length }, ...statusChips]} />
        <FilterChips<BankFilter> label="Берег Дніпра" value={bank} onChange={setBank}
          options={[{ value: 'all', label: 'Обидва береги' }, { value: 'Left', label: 'Лівий' }, { value: 'Right', label: 'Правий' }]} />
      </Group>

      <DataState isLoading={orders.isLoading} error={orders.error} isEmpty={list.length === 0}
        emptyText={isFiltered ? 'За цими фільтрами нічого не знайдено' : `На ${formatDate(date)} замовлень ще немає`}
        emptyHint={isFiltered ? 'Спробуйте прибрати частину умов.' : 'Додайте замовлення вручну або завантажте список з Excel.'}
        emptyAction={isFiltered
          ? <Button size="xs" variant="light" onClick={clearFilters}>Прибрати фільтри</Button>
          : <Button size="xs" variant="light" component={Link} to="/orders/import">Завантажити з Excel</Button>}>
        <DataTable minWidth={900}>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>№</Table.Th>
              <Table.Th>Клієнт</Table.Th>
              <Table.Th>Адреса</Table.Th>
              <Table.Th>Берег</Table.Th>
              <Table.Th>Вікно</Table.Th>
              <Table.Th ta="right">Вага</Table.Th>
              <Table.Th ta="right">Сума</Table.Th>
              <Table.Th>Статус</Table.Th>
              <Table.Th w={50} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {list.map((order) => (
              <Table.Tr key={order.id} {...rowProps(() => open(order.id))}>
                <Table.Td className="mono">{order.id}</Table.Td>
                <Table.Td>
                  <Group gap={6}><Text size="sm">{order.customerName}</Text><SourceBadge source={order.source} retryNumber={order.retryNumber} /></Group>
                  <Text size="xs" c="dimmed">{order.customerPhone}</Text>
                </Table.Td>
                <Table.Td>
                  <Text size="sm">{order.street}, {order.house}{order.apartment ? `, кв. ${order.apartment}` : ''}</Text>
                  <Text size="xs" c="dimmed">поверх {order.floor}{order.hasLift ? ', ліфт' : ''}</Text>
                </Table.Td>
                <Table.Td><BankBadge bank={order.riverBank} /></Table.Td>
                <Table.Td className="mono">{formatWindow(order.windowFrom, order.windowTo) || '—'}</Table.Td>
                <Table.Td ta="right" style={{ whiteSpace: 'nowrap' }}>{formatKg(order.totalWeightKg)}</Table.Td>
                <Table.Td ta="right" style={{ whiteSpace: 'nowrap' }}>{formatMoney(order.totalPrice)}</Table.Td>
                <Table.Td><StatusBadge code={order.statusCode} /></Table.Td>
                <Table.Td>
                  <RowMenu label={`замовлення №${order.id}`} actions={[
                    { label: 'Деталі й історія', icon: <IconEye size={16} />, onClick: () => open(order.id) },
                    editableStatuses.includes(order.statusCode ?? '') && { label: 'Редагувати', icon: <IconPencil size={16} />, onClick: () => setEditing(order.id) },
                    !finalStatuses.includes(order.statusCode ?? '') && {
                      label: 'Скасувати замовлення', icon: <IconBan size={16} />, isDanger: true,
                      onClick: () => askCancel(order.id, `${order.customerName}, ${order.street}, ${order.house}`),
                    },
                  ]} />
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </DataTable>
      </DataState>

      {openedId && (
        <OrderDrawer orderId={openedId} onClose={() => open(null)} onEdit={() => { setEditing(openedId); open(null); }}
          onCancel={(order) => askCancel(order.id, `${order.customerName}, ${order.addressText}`)} />
      )}
      {editing && <OrderFormModal orderId={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      {cancelling && (
        <ConfirmModal
          title={`Скасувати замовлення №${cancelling.id}?`}
          message={`${cancelling.text}. Замовлення не видаляється — в історії з'явиться статус «Скасовано».`}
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
