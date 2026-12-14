import { useQuery } from '@tanstack/react-query';
import { Alert, Badge, SimpleGrid, Stack, Table, Text } from '@mantine/core';
import { api } from '../../api/client';
import type { NotificationLog } from '../../api/types';
import { DataState, DataTable } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { StatCard } from '../../components/StatCard';
import { useWorkDate } from '../../layouts/workDate';
import { formatDateTime } from '../../utils/format';

// «Журнал сповіщень» за день. Окремої таблиці немає: кожне сповіщення — це запис в історії статусів
// замовлення з коментарем «сповіщено: Telegram — …», а RouteStops.NotifiedAt показує, кого вже сповіщено.
export function NotificationsPage() {
  const { date } = useWorkDate();
  const log = useQuery({
    queryKey: ['notifications', date],
    queryFn: () => api<NotificationLog>(`/api/notifications/${date}`),
    refetchInterval: 60_000,
  });
  const data = log.data;

  return (
    <Stack gap="md">
      <PageHeader title="Журнал сповіщень" />

      {data && !data.botConfigured && (
        <Alert color="yellow" title="Клієнти повідомлень поки не отримують">
          Telegram-бот ще не підключено, тому повідомлення лише записуються сюди — так видно, що саме отримав би клієнт.
          Підключити бота може адміністратор системи (інструкція — у файлі README).
        </Alert>
      )}
      {data && (
        <SimpleGrid cols={{ base: 1, sm: 3 }}>
          <StatCard label="Клієнтів дня сповіщено" value={`${data.stopsNotified} з ${data.stopsTotal}`} />
          <StatCard label="Куди надсилаємо" value={data.channel === 'Demo' ? 'Лише в журнал' : data.channel} />
          <StatCard label="Клієнтів підключили Telegram" value={data.linkedCustomers} />
        </SimpleGrid>
      )}

      <DataState isLoading={log.isLoading} error={log.error} isEmpty={(data?.rows.length ?? 0) === 0}
        emptyText="За цей день сповіщень не було"
        emptyHint="Клієнти отримують їх, коли ви відправляєте план кур'єрам (час доставки) і коли кур'єр закінчує попередню зупинку («буде за 15 хвилин»).">
        <DataTable>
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
                <Table.Td className="mono">№{row.orderId}</Table.Td>
                <Table.Td>{row.customerName}</Table.Td>
                <Table.Td><Badge variant="light" color={row.channel === 'Telegram' ? 'blue' : 'gray'}>{row.channel === 'Demo' ? 'лише журнал' : row.channel}</Badge></Table.Td>
                <Table.Td><Text size="sm">{row.text}</Text></Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </DataTable>
      </DataState>
    </Stack>
  );
}
