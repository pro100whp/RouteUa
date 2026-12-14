import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Button, Group, Modal, NumberInput, Stack, Switch, Table, TextInput } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconPencil, IconPlus } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { Product } from '../../api/types';
import { ActiveBadge } from '../../components/Badges';
import { DataState, DataTable } from '../../components/DataState';
import { ListFilters } from '../../components/ListFilters';
import { matchesFilters, type ActiveFilter } from '../../utils/filters';
import { PageHeader } from '../../components/PageHeader';
import { RowMenu } from '../../components/RowMenu';
import { rowProps } from '../../utils/rowProps';
import { formatKg, formatMoney } from '../../utils/format';

// Товари бізнесу (власник). Зміна ціни не зачіпає старі замовлення — там ціна збережена в позиції.
export function ProductsPage() {
  const [search, setSearch] = useState('');
  const [active, setActive] = useState<ActiveFilter>('all');
  const [editing, setEditing] = useState<Product | 'new' | null>(null);
  const products = useQuery({ queryKey: ['products'], queryFn: () => api<Product[]>('/api/products') });

  const visible = (products.data ?? []).filter((p) => matchesFilters([p.name], p.isActive, search, active));

  return (
    <>
      <PageHeader title="Товари">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>Додати товар</Button>
      </PageHeader>
      <ListFilters search={search} onSearch={setSearch} active={active} onActive={setActive} placeholder="Назва товару" />

      <DataState isLoading={products.isLoading} error={products.error} isEmpty={visible.length === 0}
        emptyText={search || active !== 'all' ? 'За цими фільтрами нічого не знайдено' : "Товарів ще немає"}
        emptyHint={search || active !== 'all' ? 'Змініть пошук або виберіть «Усі».' : "Додайте товар з вагою — без нього не створити замовлення."}>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Назва</Table.Th>
              <Table.Th ta="right">Вага одиниці</Table.Th>
              <Table.Th ta="right">Ціна</Table.Th>
              <Table.Th>Стан</Table.Th>
              <Table.Th w={50} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {visible.map((product) => (
              <Table.Tr key={product.id} {...rowProps(() => setEditing(product))}>
                <Table.Td>{product.name}</Table.Td>
                <Table.Td ta="right">{formatKg(product.unitWeightKg)}</Table.Td>
                <Table.Td ta="right">{formatMoney(product.price)}</Table.Td>
                <Table.Td><ActiveBadge isActive={product.isActive} /></Table.Td>
                <Table.Td>
                  <RowMenu label={product.name} actions={[{ label: 'Редагувати', icon: <IconPencil size={16} />, onClick: () => setEditing(product) }]} />
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </DataTable>
      </DataState>

      {editing && <ProductForm product={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
    </>
  );
}

function ProductForm({ product, onClose }: { product: Product | null; onClose: () => void }) {
  const form = useForm({
    initialValues: {
      name: product?.name ?? '',
      unitWeightKg: product?.unitWeightKg ?? 0,
      price: product?.price ?? 0,
      isActive: product?.isActive ?? true,
    },
    validate: {
      name: (v) => (v.trim() ? null : 'Вкажіть назву'),
      unitWeightKg: (v) => (v >= 0 ? null : 'Не може бути від’ємною'),
      price: (v) => (v >= 0 ? null : 'Не може бути від’ємною'),
    },
  });

  const save = useApiMutation(
    (values: typeof form.values) =>
      api<Product>(product ? `/api/products/${product.id}` : '/api/products', { method: product ? 'PUT' : 'POST', body: values }),
    { invalidate: ['products'], success: 'Товар збережено', onSuccess: onClose },
  );

  return (
    <Modal opened onClose={onClose} title={product ? 'Редагування товару' : 'Новий товар'}>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <TextInput label="Назва" placeholder="Вода питна 19 л" withAsterisk {...form.getInputProps('name')} />
          <Group grow>
            <NumberInput label="Вага одиниці, кг" min={0} decimalScale={2} {...form.getInputProps('unitWeightKg')} />
            <NumberInput label="Ціна, ₴" min={0} decimalScale={2} {...form.getInputProps('price')} />
          </Group>
          <Switch label="Активний (можна додавати в нові замовлення)" {...form.getInputProps('isActive', { type: 'checkbox' })} />
          <Button type="submit" loading={save.isPending}>Зберегти</Button>
        </Stack>
      </form>
    </Modal>
  );
}
