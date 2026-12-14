import { useQuery } from '@tanstack/react-query';
import { Alert, Anchor, Badge, Button, Group, Image, Paper, Stack, Text } from '@mantine/core';
import { IconBrandTelegram } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { TelegramLink } from '../../api/types';

// Прив'язка клієнта до Telegram-бота: клієнт відкриває посилання (або сканує QR) і натискає «Start».
// Після цього отримує сповіщення: «Сьогодні доставка у вікні …» і «Кур'єр буде через ~15 хв».
export function TelegramBlock({ customerId }: { customerId: number }) {
  const link = useQuery({
    queryKey: ['customers', customerId, 'telegram'],
    queryFn: () => api<TelegramLink>(`/api/customers/${customerId}/telegram`),
    refetchInterval: (query) => (query.state.data && !query.state.data.isLinked ? 10_000 : false), // чекаємо, поки клієнт натисне Start
  });
  const unlink = useApiMutation(
    () => api(`/api/customers/${customerId}/telegram`, { method: 'DELETE' }),
    { invalidate: ['customers'], success: 'Telegram відв\'язано' },
  );

  const data = link.data;
  if (!data) return null;
  return (
    <Paper withBorder p="sm">
      <Stack gap={6}>
        <Group justify="space-between">
          <Group gap={6}><IconBrandTelegram size={18} /><Text fw={500} size="sm">Сповіщення в Telegram</Text></Group>
          {data.isLinked ? <Badge color="green" variant="light">Прив'язано</Badge> : <Badge color="gray" variant="light">Не прив'язано</Badge>}
        </Group>
        {data.isLinked ? (
          <Group justify="space-between">
            <Text size="sm">Клієнт отримує сповіщення про доставку.</Text>
            <Button size="compact-xs" variant="subtle" color="red" loading={unlink.isPending} onClick={() => unlink.mutate(undefined)}>Відв'язати</Button>
          </Group>
        ) : (
          <Group align="flex-start" wrap="nowrap">
            <Image src={data.qrDataUrl} w={120} h={120} alt="QR-код для Telegram" />
            <Stack gap={4}>
              <Text size="sm">Надішліть клієнту посилання або покажіть QR-код — він натисне «Start» у боті:</Text>
              <Anchor href={data.url} target="_blank" size="sm" style={{ wordBreak: 'break-all' }}>{data.url}</Anchor>
            </Stack>
          </Group>
        )}
        {!data.botConfigured && (
          <Alert color="yellow" p={6}>
            <Text size="xs">Telegram-бот ще не підключено: клієнт повідомлень не отримає, вони лише записуються в «Журнал сповіщень». Підключити бота може адміністратор системи.</Text>
          </Alert>
        )}
      </Stack>
    </Paper>
  );
}
