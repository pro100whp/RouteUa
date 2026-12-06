import { useQuery } from '@tanstack/react-query';
import { Badge, Card, Group, Stack, Text, Title } from '@mantine/core';
import { api, errorText } from '../api/client';
import type { DatabaseHealth } from '../api/types';
import { useAuth } from '../auth/AuthContext';

// «Сьогодні» — стартова сторінка диспетчера/власника. Поки показує стан системи; KPI з'являться пізніше.
export function TodayPage() {
  const { user } = useAuth();
  const health = useQuery({ queryKey: ['health-db'], queryFn: () => api<DatabaseHealth>('/api/health/db') });

  return (
    <Stack>
      <Title order={2}>Вітаємо, {user?.fullName}!</Title>
      <Card withBorder maw={420}>
        <Group justify="space-between">
          <Text fw={500}>Стан бази даних</Text>
          {health.isLoading && <Badge color="gray">Підключення…</Badge>}
          {health.data?.status === 'ok' && <Badge color="green">Працює</Badge>}
          {health.isError && <Badge color="red">Недоступна</Badge>}
        </Group>
        {health.isLoading && health.failureCount > 0 && (
          <Text size="sm" c="dimmed" mt="xs">
            Сервер ще не відповідає — повторюємо кожні 3 с (спроба {health.failureCount + 1})…
          </Text>
        )}
        {health.isError && (
          <Text size="sm" c="red" mt="xs">
            {errorText(health.error)}
          </Text>
        )}
        {health.data?.ordersCount != null && (
          <Text size="sm" c="dimmed" mt="xs">
            Замовлень у системі: {health.data.ordersCount}
          </Text>
        )}
      </Card>
    </Stack>
  );
}
