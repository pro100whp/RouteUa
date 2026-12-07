import { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { ActionIcon, Alert, Badge, Button, Group, Modal, Stack, Table, Text } from '@mantine/core';
import { DateInput, TimeInput } from '@mantine/dates';
import { IconPlus, IconRefresh, IconX } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { OutageAddress, OutageDay, OutageRange, OutageRefreshResult } from '../../api/types';
import { DataState, DataTable } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { formatDateTime, formatTime, todayIso } from '../../utils/format';

const sourceLabels = { Dtek: 'ДТЕК', Manual: 'вручну', Demo: 'демо' } as const;
const sourceColors = { Dtek: 'blue', Manual: 'grape', Demo: 'gray' } as const;

// Графіки відключень світла для будинків, куди везуть замовлення на дату (розділ 5.4).
// Алгоритм ставить «потрібен ліфт» лише в час зі світлом — тож графік має бути актуальним.
export function OutagesPage() {
  const queryClient = useQueryClient();
  const [date, setDate] = useState<string | null>(todayIso());
  const [manualFor, setManualFor] = useState<OutageAddress | null>(null);
  const [lastRefresh, setLastRefresh] = useState<OutageRefreshResult | null>(null);

  const day = useQuery({ queryKey: ['outages', date], queryFn: () => api<OutageDay>(`/api/outages/${date}`), enabled: !!date });
  const showDay = (data: OutageDay) => queryClient.setQueryData(['outages', date], data);

  const refresh = useApiMutation(() => api<OutageRefreshResult>(`/api/outages/${date}/refresh`, { method: 'POST' }), {
    invalidate: ['planning'],
    success: 'Графіки оновлено',
    onSuccess: (result) => {
      showDay(result.day);
      setLastRefresh(result);
    },
  });
  const remove = useApiMutation((id: number) => api<OutageDay>(`/api/outages/${id}`, { method: 'DELETE' }), {
    invalidate: ['planning'],
    success: 'Запис видалено',
    onSuccess: showDay,
  });

  const provider = day.data?.provider;
  return (
    <>
      <PageHeader title="Відключення світла">
        <Button leftSection={<IconRefresh size={16} />} loading={refresh.isPending} disabled={!date || provider === 'Manual'}
          onClick={() => refresh.mutate(undefined)}>
          {provider === 'Demo' ? 'Згенерувати демо-графіки' : 'Оновити з ДТЕК'}
        </Button>
      </PageHeader>

      <Group align="flex-end" mb="md">
        <DateInput label="Дата" value={date} onChange={(value) => { setDate(value); setLastRefresh(null); }} valueFormat="DD.MM.YYYY" w={150} />
        {day.data && <Text size="sm" c="dimmed" pb={6} style={{ flex: 1 }}>{day.data.providerNote}</Text>}
      </Group>

      {lastRefresh && (
        <Alert mb="md" color={lastRefresh.notUpdated > 0 ? 'orange' : 'green'} withCloseButton onClose={() => setLastRefresh(null)}
          title={`Оновлено: ${lastRefresh.updated} · з кешу: ${lastRefresh.fromCache} · не оновлено: ${lastRefresh.notUpdated}`}>
          {lastRefresh.messages.map((m) => <Text key={m} size="sm">{m}</Text>)}
        </Alert>
      )}

      <DataState isLoading={day.isLoading} error={day.error} isEmpty={(day.data?.addresses ?? []).length === 0}
        emptyText="На цю дату замовлень немає.">
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Адреса</Table.Th>
              <Table.Th>Замовлення</Table.Th>
              <Table.Th>Немає світла</Table.Th>
              <Table.Th>Стан</Table.Th>
              <Table.Th w={110} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {(day.data?.addresses ?? []).map((address) => (
              <Table.Tr key={address.addressId}>
                <Table.Td>
                  <Text size="sm">{address.addressText}</Text>
                  <Text size="xs" c="dimmed">
                    {address.floors ? `${address.floors} пов.` : 'поверховість невідома'} · {address.hasLift ? 'є ліфт' : 'без ліфта'}
                  </Text>
                </Table.Td>
                <Table.Td><Text size="sm">{address.orderIds.map((id) => `№${id}`).join(', ')}</Text></Table.Td>
                <Table.Td>
                  {address.outages.length === 0 ? <Text size="sm" c="dimmed">відключень немає</Text> : (
                    <Group gap={4}>
                      {address.outages.map((o) => <OutageBadge key={o.id} outage={o} onDelete={() => remove.mutate(o.id)} />)}
                    </Group>
                  )}
                </Table.Td>
                <Table.Td>
                  {address.checkError
                    ? <Text size="xs" c="orange.8" maw={320}>⚠️ {address.checkError}</Text>
                    : address.checkedAt
                      ? <Text size="xs" c="dimmed">оновлено {formatDateTime(address.checkedAt)}</Text>
                      : <Text size="xs" c="dimmed">з провайдера не завантажувалось</Text>}
                </Table.Td>
                <Table.Td>
                  <Button size="xs" variant="subtle" leftSection={<IconPlus size={14} />} onClick={() => setManualFor(address)}>Вручну</Button>
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </DataTable>
      </DataState>

      {manualFor && date && <ManualOutageModal address={manualFor} date={date} onClose={() => setManualFor(null)} onSaved={showDay} />}
    </>
  );
}

function OutageBadge({ outage, onDelete }: { outage: OutageRange; onDelete: () => void }) {
  return (
    <Badge variant="light" color={sourceColors[outage.source]} title={`джерело: ${sourceLabels[outage.source]}`}
      rightSection={outage.source === 'Manual'
        ? <ActionIcon size={14} variant="transparent" color="grape" onClick={onDelete} aria-label="Видалити"><IconX size={12} /></ActionIcon>
        : undefined}>
      {formatTime(outage.from)}–{formatTime(outage.to)} · {sourceLabels[outage.source]}
    </Badge>
  );
}

function ManualOutageModal({ address, date, onClose, onSaved }: {
  address: OutageAddress; date: string; onClose: () => void; onSaved: (day: OutageDay) => void;
}) {
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const save = useApiMutation(
    () => api<OutageDay>('/api/outages/manual', { method: 'POST', body: { addressId: address.addressId, date, from, to } }),
    { invalidate: ['planning'], success: 'Відключення додано', onSuccess: (day) => { onSaved(day); onClose(); } },
  );
  const isValid = !!from && !!to && from < to;

  return (
    <Modal opened onClose={onClose} title={`Відключення вручну: ${address.addressText}`}>
      <Stack>
        <Group grow>
          <TimeInput label="Немає світла з" value={from} onChange={(e) => setFrom(e.currentTarget.value)} />
          <TimeInput label="до" value={to} onChange={(e) => setTo(e.currentTarget.value)} />
        </Group>
        {from && to && from >= to && <Text size="xs" c="red">Початок має бути раніше за кінець.</Text>}
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>Скасувати</Button>
          <Button disabled={!isValid} loading={save.isPending} onClick={() => save.mutate(undefined)}>Додати</Button>
        </Group>
      </Stack>
    </Modal>
  );
}
