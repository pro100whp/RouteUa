import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Button, Group, Modal, NumberInput, Select, Stack, Switch, Table, TextInput } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconPencil, IconPlus } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation, useVehicleTypes } from '../../api/hooks';
import type { Vehicle } from '../../api/types';
import { ActiveBadge } from '../../components/Badges';
import { DataState, DataTable } from '../../components/DataState';
import { ListFilters } from '../../components/ListFilters';
import { matchesFilters, type ActiveFilter } from '../../utils/filters';
import { Hint } from '../../components/Hint';
import { PageHeader } from '../../components/PageHeader';
import { RowMenu } from '../../components/RowMenu';
import { rowProps } from '../../utils/rowProps';
import { formatKg, num } from '../../utils/format';

// Транспорт бізнесу (власник): тип і місткість — для розподілу замовлень між кур'єрами.
export function VehiclesPage() {
  const [search, setSearch] = useState('');
  const [active, setActive] = useState<ActiveFilter>('all');
  const [editing, setEditing] = useState<Vehicle | 'new' | null>(null);
  const vehicles = useQuery({ queryKey: ['vehicles'], queryFn: () => api<Vehicle[]>('/api/vehicles') });

  const visible = (vehicles.data ?? []).filter((v) =>
    matchesFilters([v.name, v.plateNumber, v.vehicleTypeName], v.isActive, search, active));

  return (
    <>
      <PageHeader title="Транспорт">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>Додати транспорт</Button>
      </PageHeader>
      <ListFilters search={search} onSearch={setSearch} active={active} onActive={setActive} placeholder="Назва, номер, тип" />

      <DataState isLoading={vehicles.isLoading} error={vehicles.error} isEmpty={visible.length === 0}
        emptyText={search || active !== 'all' ? 'За цими фільтрами нічого не знайдено' : "Транспорту ще немає"}
        emptyHint={search || active !== 'all' ? 'Змініть пошук або виберіть «Усі».' : "Додайте машину: без місткості система не знає, скільки може взяти кур'єр."}>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Назва</Table.Th>
              <Table.Th>Тип</Table.Th>
              <Table.Th>Номер</Table.Th>
              <Table.Th><Group gap={4} wrap="nowrap">Місткість <Hint text="Скільки кілограмів і скільки бутлів по 19 л вміщує транспорт за один рейс." /></Group></Table.Th>
              <Table.Th>Пальне, л/100 км</Table.Th>
              <Table.Th>Стан</Table.Th>
              <Table.Th w={50} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {visible.map((vehicle) => (
              <Table.Tr key={vehicle.id} {...rowProps(() => setEditing(vehicle))}>
                <Table.Td>{vehicle.name}</Table.Td>
                <Table.Td>{vehicle.vehicleTypeName}</Table.Td>
                <Table.Td>{vehicle.plateNumber}</Table.Td>
                <Table.Td>{formatKg(vehicle.capacityKg)} · {vehicle.capacitySeats} бутлів</Table.Td>
                <Table.Td>{vehicle.fuelPer100Km == null ? '—' : num(vehicle.fuelPer100Km, 2)}</Table.Td>
                <Table.Td><ActiveBadge isActive={vehicle.isActive} /></Table.Td>
                <Table.Td>
                  <RowMenu label={vehicle.name} actions={[{ label: 'Редагувати', icon: <IconPencil size={16} />, onClick: () => setEditing(vehicle) }]} />
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </DataTable>
      </DataState>

      {editing && <VehicleForm vehicle={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
    </>
  );
}

function VehicleForm({ vehicle, onClose }: { vehicle: Vehicle | null; onClose: () => void }) {
  const types = useVehicleTypes();
  const form = useForm({
    initialValues: {
      vehicleTypeId: vehicle ? String(vehicle.vehicleTypeId) : '',
      name: vehicle?.name ?? '',
      plateNumber: vehicle?.plateNumber ?? '',
      capacityKg: vehicle?.capacityKg ?? 0,
      capacitySeats: vehicle?.capacitySeats ?? 0,
      fuelPer100Km: vehicle?.fuelPer100Km ?? ('' as number | ''),
      isActive: vehicle?.isActive ?? true,
    },
    validate: {
      vehicleTypeId: (v) => (v ? null : 'Виберіть тип'),
      name: (v) => (v.trim() ? null : 'Вкажіть назву'),
      capacityKg: (v) => (v > 0 ? null : 'Має бути більше 0'),
      capacitySeats: (v) => (v >= 1 ? null : 'Щонайменше 1'),
    },
  });

  const save = useApiMutation(
    (values: typeof form.values) =>
      api<Vehicle>(vehicle ? `/api/vehicles/${vehicle.id}` : '/api/vehicles', {
        method: vehicle ? 'PUT' : 'POST',
        body: {
          ...values,
          vehicleTypeId: Number(values.vehicleTypeId),
          plateNumber: values.plateNumber.trim() || null,
          fuelPer100Km: values.fuelPer100Km === '' ? null : values.fuelPer100Km,
        },
      }),
    { invalidate: ['vehicles'], success: 'Транспорт збережено', onSuccess: onClose },
  );

  return (
    <Modal opened onClose={onClose} title={vehicle ? 'Редагування транспорту' : 'Новий транспорт'}>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <Select
            label="Тип"
            withAsterisk
            data={(types.data ?? []).map((t) => ({ value: String(t.id), label: t.name }))}
            {...form.getInputProps('vehicleTypeId')}
          />
          <TextInput label="Назва" placeholder="Бус Renault Master" withAsterisk {...form.getInputProps('name')} />
          <TextInput label="Номерний знак" {...form.getInputProps('plateNumber')} />
          <Group grow>
            <NumberInput label="Місткість, кг" min={0} withAsterisk {...form.getInputProps('capacityKg')} />
            <NumberInput label="Місткість, бутлів" min={1} allowDecimal={false} withAsterisk {...form.getInputProps('capacitySeats')} />
          </Group>
          <NumberInput label="Витрата пального, л/100 км" min={0} decimalScale={2} {...form.getInputProps('fuelPer100Km')} />
          <Switch label="Активний" {...form.getInputProps('isActive', { type: 'checkbox' })} />
          <Button type="submit" loading={save.isPending}>Зберегти</Button>
        </Stack>
      </form>
    </Modal>
  );
}
