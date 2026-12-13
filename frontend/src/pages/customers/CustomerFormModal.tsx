import { Button, Modal, Stack, TextInput, Textarea } from '@mantine/core';
import { useForm } from '@mantine/form';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { Customer, CustomerListItem } from '../../api/types';
import { TelegramBlock } from './TelegramBlock';

// Ім'я, телефон і примітка клієнта. Адреси — окремим вікном (CustomerAddressesModal).
export function CustomerFormModal({ customer, onClose, onCreated }: {
  customer: CustomerListItem | null;
  onClose: () => void;
  onCreated?: (id: number) => void;
}) {
  const form = useForm({
    initialValues: { fullName: customer?.fullName ?? '', phone: customer?.phone ?? '', note: customer?.note ?? '' },
    validate: {
      fullName: (v) => (v.trim() ? null : "Вкажіть ім'я або назву"),
      phone: (v) => (v.trim() ? null : 'Вкажіть телефон'),
    },
  });

  const save = useApiMutation(
    (values: typeof form.values) =>
      api<Customer>(customer ? `/api/customers/${customer.id}` : '/api/customers', {
        method: customer ? 'PUT' : 'POST',
        body: { ...values, note: values.note.trim() || null },
      }),
    {
      invalidate: ['customers'],
      success: 'Клієнта збережено',
      onSuccess: (saved) => {
        onClose();
        if (!customer) onCreated?.(saved.id);
      },
    },
  );

  return (
    <Modal opened onClose={onClose} title={customer ? 'Редагування клієнта' : 'Новий клієнт'}>
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <TextInput label="Ім'я або назва" withAsterisk {...form.getInputProps('fullName')} />
          <TextInput label="Телефон" placeholder="0671234567" withAsterisk {...form.getInputProps('phone')} />
          <Textarea label="Примітка" autosize minRows={2} {...form.getInputProps('note')} />
          {customer && <TelegramBlock customerId={customer.id} />}
          <Button type="submit" loading={save.isPending}>Зберегти</Button>
        </Stack>
      </form>
    </Modal>
  );
}
