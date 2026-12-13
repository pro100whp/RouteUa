import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ActionIcon, Badge, Button, Group, Popover, Stack, Switch, Table, Text } from '@mantine/core';
import { DateInput } from '@mantine/dates';
import { IconCalendarPlus, IconPencil, IconPlus, IconTrash } from '@tabler/icons-react';
import dayjs from 'dayjs';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { RecurringGenerateResult, RecurringOrder } from '../../api/types';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataState } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { formatDate, formatWindow, todayIso } from '../../utils/format';
import { RecurringOrderFormModal } from './RecurringOrderFormModal';

// «Регулярні замовлення»: шаблони (щотижня / кожні N днів / дні тижня).
// Фоновий сервіс щоранку сам створює з них замовлення на сьогодні; кнопка нижче — створити на будь-яку дату вручну.
export function RecurringOrdersPage() {
  const list = useQuery({ queryKey: ['recurring-orders'], queryFn: () => api<RecurringOrder[]>('/api/recurring-orders') });
  const [editing, setEditing] = useState<RecurringOrder | 'new' | null>(null);
  const [deleting, setDeleting] = useState<RecurringOrder | null>(null);

  const setActive = useApiMutation(
    ({ id, isActive }: { id: number; isActive: boolean }) => api(`/api/recurring-orders/${id}/active`, { method: 'POST', body: { isActive } }),
    { invalidate: ['recurring-orders'], success: 'Збережено' },
  );
  const remove = useApiMutation(
    (id: number) => api(`/api/recurring-orders/${id}`, { method: 'DELETE' }),
    { invalidate: ['recurring-orders'], success: 'Шаблон видалено', onSuccess: () => setDeleting(null) },
  );

  const rows = list.data ?? [];
  return (
    <Stack gap="md">
      <PageHeader title="Регулярні замовлення">
        <GenerateButton />
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>Новий шаблон</Button>
      </PageHeader>
      <Text size="sm" c="dimmed">
        Щоранку (з 06:00) система створює замовлення на сьогодні з активних шаблонів — без дублів. На паузі — не створює.
      </Text>

      <DataState isLoading={list.isLoading} error={list.error} isEmpty={rows.length === 0} emptyText="Регулярних замовлень ще немає.">
        <Table highlightOnHover verticalSpacing="xs">
          <Table.Thead>
            <Table.Tr>
              <Table.Th>№</Table.Th>
              <Table.Th>Клієнт і адреса</Table.Th>
              <Table.Th>Періодичність</Table.Th>
              <Table.Th>Вікно</Table.Th>
              <Table.Th>Товари</Table.Th>
              <Table.Th>Наступна</Table.Th>
              <Table.Th>Активне</Table.Th>
              <Table.Th />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {rows.map((t) => (
              <Table.Tr key={t.id} style={{ opacity: t.isActive ? 1 : 0.6 }}>
                <Table.Td>{t.id}</Table.Td>
                <Table.Td>
                  <Text size="sm">{t.customerName}</Text>
                  <Text size="xs" c="dimmed">{t.addressText}</Text>
                </Table.Td>
                <Table.Td>
                  <Text size="sm">{t.scheduleText}</Text>
                  <Text size="xs" c="dimmed">з {formatDate(t.startDate)}</Text>
                </Table.Td>
                <Table.Td>{formatWindow(t.windowFrom, t.windowTo) || '—'}</Table.Td>
                <Table.Td>
                  {t.items.map((i) => <Text key={i.productId} size="xs">{i.productName} × {i.quantity}</Text>)}
                </Table.Td>
                <Table.Td>
                  {t.isActive ? (t.nextDate ? formatDate(t.nextDate) : '—') : <Badge color="gray" variant="light">Пауза</Badge>}
                  <Text size="xs" c="dimmed">створено: {t.ordersCount}</Text>
                </Table.Td>
                <Table.Td>
                  <Switch checked={t.isActive} onChange={(e) => setActive.mutate({ id: t.id, isActive: e.currentTarget.checked })} />
                </Table.Td>
                <Table.Td>
                  <Group gap={4} wrap="nowrap">
                    <ActionIcon variant="subtle" onClick={() => setEditing(t)} aria-label="Редагувати"><IconPencil size={16} /></ActionIcon>
                    <ActionIcon variant="subtle" color="red" onClick={() => setDeleting(t)} aria-label="Видалити"><IconTrash size={16} /></ActionIcon>
                  </Group>
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </DataState>

      {editing && <RecurringOrderFormModal template={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      {deleting && (
        <ConfirmModal
          title={`Видалити шаблон №${deleting.id}?`}
          message={deleting.ordersCount > 0
            ? 'З шаблону вже створено замовлення — видалити не вийде, поставте його на паузу.'
            : `${deleting.customerName}: ${deleting.scheduleText}. Шаблон буде видалено.`}
          confirmLabel="Видалити"
          isLoading={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id)}
          onClose={() => setDeleting(null)}
        />
      )}
    </Stack>
  );
}

// «Створити замовлення на дату» — те саме, що робить фоновий сервіс уранці (повторно не дублює).
function GenerateButton() {
  const [opened, setOpened] = useState(false);
  const [date, setDate] = useState<string | null>(dayjs().add(1, 'day').format('YYYY-MM-DD'));
  const [result, setResult] = useState<RecurringGenerateResult | null>(null);
  const generate = useApiMutation(
    () => api<RecurringGenerateResult>(`/api/recurring-orders/generate/${date}`, { method: 'POST' }),
    { invalidate: ['recurring-orders', 'orders', 'planning'], success: 'Готово', onSuccess: setResult },
  );

  return (
    <Popover opened={opened} onChange={setOpened} width={280} position="bottom-end" withArrow>
      <Popover.Target>
        <Button variant="default" leftSection={<IconCalendarPlus size={16} />} onClick={() => { setResult(null); setOpened((o) => !o); }}>
          Створити замовлення на дату
        </Button>
      </Popover.Target>
      <Popover.Dropdown>
        <Stack gap="xs">
          <DateInput label="Дата" value={date} onChange={setDate} valueFormat="DD.MM.YYYY" minDate={todayIso()} />
          <Button size="xs" loading={generate.isPending} disabled={!date} onClick={() => generate.mutate(undefined)}>Створити</Button>
          {result && (
            <Text size="sm">
              {formatDate(result.date)}: створено {result.created}
              {result.alreadyExisted ? `, вже були ${result.alreadyExisted}` : ''}
            </Text>
          )}
        </Stack>
      </Popover.Dropdown>
    </Popover>
  );
}
