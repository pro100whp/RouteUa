import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Button, Divider, Group, Modal, PasswordInput, Select, Stack, Switch, Table, Text, TextInput } from '@mantine/core';
import { TimeInput } from '@mantine/dates';
import { useForm } from '@mantine/form';
import { IconPencil, IconPlus } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { Courier, Vehicle } from '../../api/types';
import { ActiveBadge } from '../../components/Badges';
import { CourierAvatar } from '../../components/CourierAvatar';
import { DataState, DataTable } from '../../components/DataState';
import { ListFilters } from '../../components/ListFilters';
import { matchesFilters, type ActiveFilter } from '../../utils/filters';
import { PageHeader } from '../../components/PageHeader';
import { RowMenu } from '../../components/RowMenu';
import { rowProps } from '../../utils/rowProps';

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

      <DataState isLoading={couriers.isLoading} error={couriers.error} isEmpty={visible.length === 0}
        emptyText={search || active !== 'all' ? 'За цими фільтрами нічого не знайдено' : "Кур'єрів ще немає"}
        emptyHint={search || active !== 'all' ? 'Змініть пошук або виберіть «Усі».' : "Додайте кур'єра — і він з'явиться в блоці «Хто працює» на «Плануванні»."}>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Ім'я</Table.Th>
              <Table.Th>Телефон</Table.Th>
              <Table.Th>Типова зміна</Table.Th>
              <Table.Th>Своя машина</Table.Th>
              <Table.Th>Логін у застосунку</Table.Th>
              <Table.Th>Стан</Table.Th>
              <Table.Th w={50} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {visible.map((courier) => (
              <Table.Tr key={courier.id} {...rowProps(() => setEditing(courier))}>
                <Table.Td><Group gap="xs" wrap="nowrap"><CourierAvatar courierId={courier.id} name={courier.fullName} size={26} />{courier.fullName}</Group></Table.Td>
                <Table.Td>{courier.phone}</Table.Td>
                <Table.Td className="mono">{courier.defaultShiftStart.slice(0, 5)}–{courier.defaultShiftEnd.slice(0, 5)}</Table.Td>
                <Table.Td>{courier.defaultVehicleName ?? <Text c="dimmed" size="sm">будь-яка</Text>}</Table.Td>
                <Table.Td>{courier.login ??<Text c="dimmed" size="sm">немає</Text>}</Table.Td>
                <Table.Td><ActiveBadge isActive={courier.isActive} /></Table.Td>
                <Table.Td>
                  <RowMenu label={courier.fullName} actions={[{ label: 'Редагувати', icon: <IconPencil size={16} />, onClick: () => setEditing(courier) }]} />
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
  const vehicles = useQuery({ queryKey: ['vehicles'], queryFn: () => api<Vehicle[]>('/api/vehicles') });
  const vehicleOptions = [
    { value: '', label: 'Будь-яка вільна' },
    ...(vehicles.data ?? []).filter((v) => v.isActive).map((v) => ({ value: String(v.id), label: v.name })),
  ];
  const form = useForm({
    initialValues: {
      fullName: courier?.fullName ?? '',
      phone: courier?.phone ?? '',
      isActive: courier?.isActive ?? true,
      login: courier?.login ?? '',
      password: '',
      defaultShiftStart: courier?.defaultShiftStart.slice(0, 5) ?? '09:00',
      defaultShiftEnd: courier?.defaultShiftEnd.slice(0, 5) ?? '18:00',
      defaultVehicleId: courier?.defaultVehicleId ? String(courier.defaultVehicleId) : '',
    },
    validate: {
      fullName: (v) => (v.trim() ? null : "Вкажіть ім'я"),
      phone: (v) => (v.trim() ? null : 'Вкажіть телефон'),
      defaultShiftEnd: (v, values) => (v && values.defaultShiftStart && values.defaultShiftStart < v ? null : 'Кінець зміни має бути пізніше за початок'),
      password: (v, values) =>
        values.login.trim() && !courier?.login && !v ? 'Задайте пароль для нового облікового запису' : v && v.length < 6 ? 'Мінімум 6 символів' : null,
    },
  });

  const save = useApiMutation(
    (values: typeof form.values) =>
      api<Courier>(courier ? `/api/couriers/${courier.id}` : '/api/couriers', {
        method: courier ? 'PUT' : 'POST',
        body: {
          ...values,
          login: values.login.trim() || null,
          password: values.password || null,
          defaultVehicleId: values.defaultVehicleId ? Number(values.defaultVehicleId) : null,
        },
      }),
    { invalidate: ['couriers', 'shifts'], success: "Кур'єра збережено", onSuccess: onClose },
  );

  return (
    <Modal opened onClose={onClose} title={courier ? "Редагування кур'єра" : "Новий кур'єр"}>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <TextInput label="Ім'я" withAsterisk {...form.getInputProps('fullName')} />
          <TextInput label="Телефон" placeholder="+380671234567" withAsterisk {...form.getInputProps('phone')} />
          <Switch label="Активний (бере маршрути, може входити в застосунок)" {...form.getInputProps('isActive', { type: 'checkbox' })} />
          <Divider label="Типовий робочий день (окремий день змінюють на сторінці «Планування»)" labelPosition="left" />
          <Group grow>
            <TimeInput label="Зміна з" {...form.getInputProps('defaultShiftStart')} />
            <TimeInput label="до" {...form.getInputProps('defaultShiftEnd')} />
          </Group>
          <Select label="Своя машина" data={vehicleOptions} allowDeselect={false} {...form.getInputProps('defaultVehicleId')} />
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
