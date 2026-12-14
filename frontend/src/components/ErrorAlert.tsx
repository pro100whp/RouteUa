import { useQueryClient } from '@tanstack/react-query';
import { Alert, Button, Group, Text } from '@mantine/core';
import { IconAlertTriangle, IconRefresh } from '@tabler/icons-react';
import { errorText } from '../api/client';

// Дані не завантажились: зрозуміла причина і кнопка «Спробувати ще» (повторює всі невдалі запити цієї сторінки).
export function ErrorAlert({ error }: { error: unknown }) {
  const queryClient = useQueryClient();
  const retry = () => queryClient.refetchQueries({ type: 'active', predicate: (query) => query.state.status === 'error' });
  return (
    <Alert color="red" icon={<IconAlertTriangle size={18} />} title="Не вдалося завантажити дані">
      <Group justify="space-between" gap="sm">
        <Text size="sm">{errorText(error)}</Text>
        <Button size="xs" variant="white" color="red" leftSection={<IconRefresh size={14} />} onClick={retry}>Спробувати ще</Button>
      </Group>
    </Alert>
  );
}
