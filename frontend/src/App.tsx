import { useEffect, useState } from 'react';
import { Badge, Card, Code, Container, Group, Loader, Text, Title } from '@mantine/core';
import { API_URL, getHealth, type HealthResponse } from './api';

// Стартова сторінка каркасу: показує, чи доступний бекенд (відповідь /api/health).
export default function App() {
  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    getHealth()
      .then(setHealth)
      .catch(() => setError(`Не вдалося з'єднатися з сервером (${API_URL}). Перевірте, що бекенд запущено.`));
  }, []);

  return (
    <Container size="sm" py="xl">
      <Title order={1}>RouteUA</Title>
      <Text c="dimmed" mb="lg">
        Планувальник маршрутів доставки для малого бізнесу
      </Text>

      <Card withBorder padding="lg">
        <Group justify="space-between" mb="sm">
          <Text fw={600}>Стан сервера</Text>
          {health && <Badge color="green">Працює</Badge>}
          {error && <Badge color="red">Недоступний</Badge>}
          {!health && !error && <Loader size="sm" />}
        </Group>

        {health && <Code block>{JSON.stringify(health, null, 2)}</Code>}
        {error && <Text c="red">{error}</Text>}
      </Card>
    </Container>
  );
}
