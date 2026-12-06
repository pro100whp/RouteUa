import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ActionIcon, Button, Divider, Modal, PasswordInput, Stack, Switch, Table, Text, TextInput } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconPencil, IconPlus } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { Courier } from '../../api/types';
import { ActiveBadge } from '../../components/Badges';
import { DataState, DataTable } from '../../components/DataState';
import { ListFilters } from '../../components/ListFilters';
import { matchesFilters, type ActiveFilter } from '../../utils/filters';
import { PageHeader } from '../../components/PageHeader';

// Кур'єри бізнесу (власник). Видалення немає — кур'єра вимикають (на нього посилаються маршрути).
export function CouriersPage() {
  const [search, setSearch] = useState('');
  const [active, setActive] = useState<ActiveFilter>('all');
  const [editing, setEditing] = useState<Courier | 'new' | null>(null);
  const couriers = useQuery({ queryKey: ['couriers'], queryFn: () => api<Courier[]>('/api/couriers') });

  const visible = (couriers.data ?? []).filter((c) => matchesFilters([c.fullName, c.phone, c.login], c.isActive, search, active));

  return (
    <>
      <PageHeader title="Кур'єри">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>
          Додати кур'єра
        </Button>
      </PageHeader>
      <ListFilters search={search} onSearch={setSearch} active={active} onActive={setActive} placeholder="Ім'я, телефон, логін" />

      <DataState isLoading={couriers.isLoading} error={couriers.error} isEmpty={visible.length === 0}>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Ім'я</Table.Th>
              <Table.Th>Телефон</Table.Th>
              <Table.Th>Логін у застосунку</Table.Th>
              <Table.Th>Стан</Table.Th>
              <Table.Th w={60} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {visible.map((courier) => (
              <Table.Tr key={courier.id}>
                <Table.Td>{courier.fullName}</Table.Td>
                <Table.Td>{courier.phone}</Table.Td>
                <Table.Td>{courier.login ?? <Text c="dimmed" size="sm">немає</Text>}</Table.Td>
                <Table.Td><ActiveBadge isActive={courier.isActive} /></Table.Td>
                <Table.Td>
                  <ActionIcon variant="subtle" onClick={() => setEditing(courier)} aria-label="Редагувати">
                    <IconPencil size={16} />
                  </ActionIcon>
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </DataTable>
      </DataState>

      {editing && <CourierForm courier={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
    </>
  );
}

// Форма кур'єра в модальному вікні. Логін і пароль — для входу в застосунок кур'єра (необов'язково).
function CourierForm({ courier, onClose }: { courier: Courier | null; onClose: () => void }) {
  const form = useForm({
    initialValues: {
      fullName: courier?.fullName ?? '',
      phone: courier?.phone ?? '',
      isActive: courier?.isActive ?? true,
      login: courier?.login ?? '',
      password: '',
    },
    validate: {
      fullName: (v) => (v.trim() ? null : "Вкажіть ім'я"),
      phone: (v) => (v.trim() ? null : 'Вкажіть телефон'),
      password: (v, values) =>
        values.login.trim() && !courier?.login && !v ? 'Задайте пароль для нового облікового запису' : v && v.length < 6 ? 'Мінімум 6 символів' : null,
    },
  });

  const save = useApiMutation(
    (values: typeof form.values) =>
      api<Courier>(courier ? `/api/couriers/${courier.id}` : '/api/couriers', {
        method: courier ? 'PUT' : 'POST',
        body: { ...values, login: values.login.trim() || null, password: values.password || null },
      }),
    { invalidate: ['couriers'], success: "Кур'єра збережено", onSuccess: onClose },
  );

  return (
    <Modal opened onClose={onClose} title={courier ? "Редагування кур'єра" : "Новий кур'єр"}>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <TextInput label="Ім'я" withAsterisk {...form.getInputProps('fullName')} />
          <TextInput label="Телефон" placeholder="+380671234567" withAsterisk {...form.getInputProps('phone')} />
          <Switch label="Активний (бере маршрути, може входити в застосунок)" {...form.getInputProps('isActive', { type: 'checkbox' })} />
          <Divider label="Обліковий запис у застосунку (необов'язково)" labelPosition="left" />
          <TextInput label="Логін" {...form.getInputProps('login')} />
          <PasswordInput
            label={courier?.login ? 'Новий пароль' : 'Пароль'}
            description={courier?.login ? 'Залиште порожнім, щоб не змінювати' : undefined}
            {...form.getInputProps('password')}
          />
          <Button type="submit" loading={save.isPending}>Зберегти</Button>
        </Stack>
      </form>
    </Modal>
  );
}
