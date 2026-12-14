import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ActionIcon, Alert, Anchor, Badge, Button, Group, Menu, Modal, Stack, Switch, Table, Text } from '@mantine/core';
import { DateInput } from '@mantine/dates';
import { IconCalendarPlus, IconDotsVertical, IconPencil, IconPlus, IconRepeat, IconTrash } from '@tabler/icons-react';
import dayjs from 'dayjs';
import { Link } from 'react-router';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { RecurringGenerateResult, RecurringOrder, RecurringSaved, RecurringTomorrow } from '../../api/types';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataState, DataTable } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { RowMenu } from '../../components/RowMenu';
import { rowProps } from '../../utils/rowProps';
import { formatDate, formatWindow, todayIso } from '../../utils/format';
import { RecurringOrderFormModal } from './RecurringOrderFormModal';
import { generatedMessage, savedMessage } from './recurringMessages';

// «Регулярні замовлення»: шаблони (щотижня / кожні N днів / дні тижня).
// Замовлення з них система створює сама (на завтра — о 18:00); вручну на іншу дату — у меню «⋯».
export function RecurringOrdersPage() {
  const list = useQuery({ queryKey: ['recurring-orders'], queryFn: () => api<RecurringOrder[]>('/api/recurring-orders') });
  const [editing, setEditing] = useState<RecurringOrder | 'new' | null>(null);
  const [deleting, setDeleting] = useState<RecurringOrder | null>(null);
  const [isGenerating, setIsGenerating] = useState(false);

  const setActive = useApiMutation(
    ({ id, isActive }: { id: number; isActive: boolean }) => api(`/api/recurring-orders/${id}/active`, { method: 'POST', body: { isActive } }) as Promise<RecurringSaved>,
    { invalidate: ['recurring-orders', 'orders', 'planning'], success: savedMessage },
  );
  const remove = useApiMutation(
    (id: number) => api(`/api/recurring-orders/${id}`, { method: 'DELETE' }),
    { invalidate: ['recurring-orders'], success: 'Шаблон видалено', onSuccess: () => setDeleting(null) },
  );

  const rows = list.data ?? [];
  return (
    <Stack gap="sm">
      <PageHeader title="Регулярні замовлення">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>Новий шаблон</Button>
        <Menu position="bottom-end">
          <Menu.Target><ActionIcon variant="default" size={36} aria-label="Інші дії"><IconDotsVertical size={16} /></ActionIcon></Menu.Target>
          <Menu.Dropdown>
            <Menu.Item leftSection={<IconCalendarPlus size={14} />} onClick={() => setIsGenerating(true)}>Створити замовлення на іншу дату…</Menu.Item>
          </Menu.Dropdown>
        </Menu>
      </PageHeader>
      <TomorrowHint templates={rows} />

      <DataState isLoading={list.isLoading} error={list.error} isEmpty={rows.length === 0} emptyText="Регулярних замовлень ще немає"
        emptyHint="Є клієнти, які замовляють щотижня або в певні дні? Створіть для кожного шаблон — і система сама щовечора додаватиме замовлення на завтра."
        emptyAction={<Button size="xs" variant="light" onClick={() => setEditing('new')}>Створити перший шаблон</Button>}>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>№</Table.Th>
              <Table.Th>Клієнт і адреса</Table.Th>
              <Table.Th>Періодичність</Table.Th>
              <Table.Th>Вікно</Table.Th>
              <Table.Th>Товари</Table.Th>
              <Table.Th>Наступна</Table.Th>
              <Table.Th>Активне</Table.Th>
              <Table.Th w={50} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {rows.map((t) => (
              <Table.Tr key={t.id} {...rowProps(() => setEditing(t))} style={{ opacity: t.isActive ? 1 : 0.6 }}>
                <Table.Td className="mono">{t.id}</Table.Td>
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
                <Table.Td onClick={(event) => event.stopPropagation()}>
                  <Switch checked={t.isActive} aria-label={`Шаблон ${t.customerName} активний`} onChange={(e) => setActive.mutate({ id: t.id, isActive: e.currentTarget.checked })} />
                </Table.Td>
                <Table.Td>
                  <RowMenu label={`шаблон ${t.customerName}`} actions={[
                    { label: 'Редагувати', icon: <IconPencil size={16} />, onClick: () => setEditing(t) },
                    { label: 'Видалити', icon: <IconTrash size={16} />, isDanger: true, onClick: () => setDeleting(t) },
                  ]} />
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </DataTable>
      </DataState>

      {editing && <RecurringOrderFormModal template={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      {isGenerating && <GenerateModal templates={rows} onClose={() => setIsGenerating(false)} />}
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

// Що буде завтра: замовлення вже створено / створяться о 18:00 / завтра нічого не припадає (і коли найближча доставка).
function TomorrowHint({ templates }: { templates: RecurringOrder[] }) {
  const query = useQuery({ queryKey: ['recurring-orders', 'tomorrow'], queryFn: () => api<RecurringTomorrow>('/api/recurring-orders/tomorrow') });
  if (!query.data || templates.length === 0) return null;
  const { date, created, createdAt, pending } = query.data;
  const nearest = templates.filter((t) => t.nextDate).sort((a, b) => a.nextDate!.localeCompare(b.nextDate!))[0];
  const when = createdAt && (dayjs(createdAt).isSame(dayjs(), 'day') ? `о ${dayjs(createdAt).format('HH:mm')}` : dayjs(createdAt).format('DD.MM о HH:mm'));
  return (
    <Alert color={created > 0 ? 'teal' : 'blue'} icon={<IconRepeat size={18} />} p="sm">
      <Text size="sm">
        {created > 0 && (
          <>Замовлення на завтра ({formatDate(date)}) створено {when}: <b>{created} шт.</b>{' '}
            <Anchor component={Link} to={`/orders?date=${date}`} size="sm">Переглянути →</Anchor>{' '}</>
        )}
        {pending > 0 && <>О 18:00 система створить на завтра ({formatDate(date)}) ще <b>{pending} шт.</b></>}
        {created === 0 && pending === 0 && (
          <>На завтра ({formatDate(date)}) регулярних доставок немає.{' '}
            {nearest ? `Найближча — ${formatDate(nearest.nextDate!)}, ${nearest.customerName} (${nearest.scheduleText}).` : 'Усі шаблони на паузі.'}</>
        )}
      </Text>
      <Text size="xs" c="dimmed">
        Шаблон сам створює замовлення: щодня о 18:00 — на завтра. Новий або змінений шаблон спрацьовує одразу. На паузі — нічого не створює.
      </Text>
    </Alert>
  );
}

// «Створити на іншу дату» — те саме, що система робить о 18:00, але на вибрану дату (повторно не дублює).
function GenerateModal({ templates, onClose }: { templates: RecurringOrder[]; onClose: () => void }) {
  const [date, setDate] = useState<string | null>(dayjs(todayIso()).add(1, 'day').format('YYYY-MM-DD'));
  const generate = useApiMutation(
    () => api<RecurringGenerateResult>(`/api/recurring-orders/generate/${date}`, { method: 'POST' }),
    { invalidate: ['recurring-orders', 'orders', 'planning'], success: (result) => generatedMessage(result, templates), onSuccess: onClose },
  );
  return (
    <Modal opened onClose={onClose} title="Створити замовлення на іншу дату" size="sm">
      <Stack>
        <Text size="sm" c="dimmed">
          Зазвичай це не потрібно: замовлення на завтра система створює сама о 18:00. Вручну — якщо треба спланувати день наперед.
        </Text>
        <DateInput label="На яку дату" value={date} onChange={setDate} valueFormat="DD.MM.YYYY" minDate={todayIso()} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>Закрити</Button>
          <Button loading={generate.isPending} disabled={!date} onClick={() => generate.mutate(undefined)}>Створити замовлення</Button>
        </Group>
      </Stack>
    </Modal>
  );
}
