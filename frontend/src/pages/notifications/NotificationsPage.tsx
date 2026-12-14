import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Badge, Card, Group, SimpleGrid, Stack, Table, Text } from '@mantine/core';
import { DateInput } from '@mantine/dates';
import { api } from '../../api/client';
import type { NotificationLog } from '../../api/types';
import { DataState } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { formatDateTime, todayIso } from '../../utils/format';

// «Журнал сповіщень» за день. Окремої таблиці немає: кожне сповіщення — це запис в історії статусів
// замовлення з коментарем «сповіщено: Telegram — …», а RouteStops.NotifiedAt показує, кого вже сповіщено.
export function NotificationsPage() {
  const [date, setDate] = useState<string | null>(todayIso());
  const log = useQuery({
    queryKey: ['notifications', date],
    queryFn: () => api<NotificationLog>(`/api/notifications/${date}`),
    enabled: !!date,
    refetchInterval: 60_000,
  });
  const data = log.data;

  return (
    <Stack gap="md">
      <PageHeader title="Журнал сповіщень" />
      <Group align="flex-end">
        <DateInput label="Дата доставки" value={date} onChange={setDate} valueFormat="DD.MM.YYYY" w={160} />
      </Group>

      {data && !data.botConfigured && (
        <Alert color="yellow" title="Клієнти повідомлень поки не отримують">
          Telegram-бот ще не підключено, тому повідомлення лише записуються сюди — так видно, що саме отримав би клієнт.
          Підключити бота може адміністратор системи (інструкція — у файлі README).
        </Alert>
      )}
      {data && (
        <SimpleGrid cols={{ base: 1, sm: 3 }}>
          <Card withBorder padding="sm">
            <Text size="xs" c="dimmed">Клієнтів дня сповіщено</Text>
            <Text fw={700} size="xl">{data.stopsNotified} з {data.stopsTotal}</Text>
          </Card>
          <Card withBorder padding="sm">
            <Text size="xs" c="dimmed">Куди надсилаємо</Text>
            <Text fw={700} size="xl">{data.channel === 'Demo' ? 'Лише в журнал' : data.channel}</Text>
          </Card>
          <Card withBorder padding="sm">
            <Text size="xs" c="dimmed">Клієнтів підключили Telegram</Text>
            <Text fw={700} size="xl">{data.linkedCustomers}</Text>
          </Card>
        </SimpleGrid>
      )}

      <DataState isLoading={log.isLoading} error={log.error} isEmpty={(data?.rows.length ?? 0) === 0}
        emptyText="За цей день сповіщень не було"
        emptyHint="Клієнти отримують їх, коли ви відправляєте план кур'єрам (час доставки) і коли кур'єр закінчує попередню зупинку («буде за 15 хвилин»).">
        <Table highlightOnHover verticalSpacing="xs">
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Коли</Table.Th>
              <Table.Th>Замовлення</Table.Th>
              <Table.Th>Клієнт</Table.Th>
              <Table.Th>Куди</Table.Th>
              <Table.Th>Текст</Table.Th>
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {data?.rows.map((row) => (
              <Table.Tr key={row.id}>
                <Table.Td style={{ whiteSpace: 'nowrap' }}>{formatDateTime(row.sentAt)}</Table.Td>
                <Table.Td>№{row.orderId}</Table.Td>
                <Table.Td>{row.customerName}</Table.Td>
                <Table.Td><Badge variant="light" color={row.channel === 'Telegram' ? 'blue' : 'gray'}>{row.channel === 'Demo' ? 'лише журнал' : row.channel}</Badge></Table.Td>
                <Table.Td><Text size="sm">{row.text}</Text></Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </DataState>
    </Stack>
  );
}
