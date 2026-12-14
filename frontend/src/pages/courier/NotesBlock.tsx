import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { Button, Group, Paper, Stack, Text, TextInput } from '@mantine/core';
import { api } from '../../api/client';
import type { AddressNote, CourierStop, CourierToday } from '../../api/types';
import { formatDateTime } from '../../utils/format';
import { notifyError, notifySuccess } from '../../utils/notify';
import { saveCachedToday } from './courierCache';

// Нотатки до адреси від кур'єрів бізнесу («вхід з двору», «код 1234») і поле, щоб додати свою.
// Додати можна лише з інтернетом (нотатка потрібна іншим кур'єрам, а не лише в цьому телефоні).
export function NotesBlock({ stop, online }: { stop: CourierStop; online: boolean }) {
  const [text, setText] = useState('');
  const [isSaving, setIsSaving] = useState(false);
  const queryClient = useQueryClient();

  const save = async () => {
    setIsSaving(true);
    try {
      const note = await api<AddressNote>(`/api/courier/addresses/${stop.addressId}/notes`, { method: 'POST', body: { text } });
      // Нотатку показуємо одразу на всіх зупинках цієї адреси.
      queryClient.setQueryData<CourierToday>(['courier-today'], (old) => {
        if (!old?.route) return old;
        const stops = old.route.stops.map((s) => (s.addressId === stop.addressId ? { ...s, notes: [note, ...s.notes] } : s));
        const next = { ...old, route: { ...old.route, stops } };
        saveCachedToday(next);
        return next;
      });
      setText('');
      notifySuccess('Нотатку збережено');
    } catch (error) {
      notifyError(error);
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Stack gap={6}>
      <Text size="sm" c="dimmed">Нотатки до адреси</Text>
      {stop.notes.length === 0 && <Text size="sm" c="dimmed">Нотаток ще немає.</Text>}
      {stop.notes.map((note) => (
        <Paper key={note.id} withBorder p="xs" radius="sm" bg="var(--mantine-color-yellow-light)">
          <Text size="sm">{note.text}</Text>
          <Text size="xs" c="dimmed">{note.courierName ?? 'Кур\'єр'} · {formatDateTime(note.createdAt)}</Text>
        </Paper>
      ))}
      <Group gap="xs" wrap="nowrap" align="flex-start">
        <TextInput style={{ flex: 1 }} size="md" placeholder={online ? 'Напр.: вхід з двору, код 1234' : 'Нотатки — лише з інтернетом'}
          maxLength={500} value={text} disabled={!online} onChange={(e) => setText(e.currentTarget.value)} />
        <Button size="md" variant="default" disabled={!online || !text.trim()} loading={isSaving} onClick={save}>Додати</Button>
      </Group>
    </Stack>
  );
}
