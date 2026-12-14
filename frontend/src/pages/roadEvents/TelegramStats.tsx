import { useQuery } from '@tanstack/react-query';
import { Alert, Anchor, Badge, Card, Group, SimpleGrid, Skeleton, Text, Tooltip } from '@mantine/core';
import { IconBrandTelegram } from '@tabler/icons-react';
import { api } from '../../api/client';
import type { TelegramChannelStats } from '../../api/types';
import { Hint } from '../../components/Hint';
import { ago } from '../planning/planningUtils';

// «Парсер Telegram»: по кожному каналу — коли читали і що сталося з постами за 24 год. Видно, що система працює, навіть коли подій немає.
export function TelegramStats() {
  const stats = useQuery({
    queryKey: ['telegram-stats'], queryFn: () => api<TelegramChannelStats[]>('/api/road-events/telegram/stats'), refetchInterval: 60_000,
  });
  if (stats.isLoading) return <Skeleton h={110} mb="md" />;
  if (!stats.data) return null; // довідковий блок: якщо не завантажився, список подій важливіший
  return (
    <Card withBorder mb="md" padding="sm">
      <Group gap={6} mb="xs">
        <IconBrandTelegram size={16} />
        <Text fw={600} size="sm">Парсер Telegram</Text>
        <Hint text="Система сама читає дописи в цих каналах і шукає повідомлення про ДТП, затори й перекриття. Тут видно, що вона працює, навіть коли подій немає." />
        <Text size="xs" c="dimmed">канали читаються самі кожні кілька хвилин · числа за останні 24 години</Text>
      </Group>
      {stats.data.length === 0 && <Text size="sm" c="dimmed">Жодного каналу не ввімкнено — їх додає адміністратор платформи.</Text>}
      <SimpleGrid cols={{ base: 1, sm: 2, lg: 3 }} spacing="sm">
        {stats.data.map((channel) => <ChannelStats key={channel.id} channel={channel} />)}
      </SimpleGrid>
    </Card>
  );
}

function ChannelStats({ channel }: { channel: TelegramChannelStats }) {
  return (
    <Card withBorder padding="xs">
      <Group justify="space-between" wrap="nowrap">
        <Anchor href={`https://t.me/s/${channel.username}`} target="_blank" size="sm" fw={500} truncate>{channel.title ?? `@${channel.username}`}</Anchor>
        <Text size="xs" c="dimmed" style={{ whiteSpace: 'nowrap' }}>{channel.lastCheckedAt ? `прочитано ${ago(channel.lastCheckedAt)}` : 'ще не читали'}</Text>
      </Group>
      <Group gap={6} mt={6}>
        <Count label="постів" value={channel.posts} color="blue" hint="Скільки постів канал опублікував за добу" />
        <Count label="подій" value={channel.events} color="green" hint="Стали дорожніми подіями — вони в таблиці нижче" />
        <Count label="повторів" value={channel.duplicates} color="gray" hint="Повтор події, яка вже є в списку" />
        <Count label="не про рух" value={channel.irrelevant} color="gray" hint="ШІ прочитав пост: він не про дороги Києва" />
        <Count label="пропущено" value={channel.skipped} color="gray" hint="У пості немає слів про мости, ДТП, затори — тому система його пропустила" />
        <Count label="не розібрано" value={channel.failed} color="red" hint="ШІ не зміг розібрати пост: сервіс не відповів. Система спробує ще раз сама" />
      </Group>
      {channel.lastError && <Alert color="red" p={6} mt={6}><Text size="xs">Канал не прочитано: {channel.lastError}</Text></Alert>}
    </Card>
  );
}

// Нулі показуємо блідо, щоб око чіплялось за те, що справді сталося.
function Count({ label, value, color, hint }: { label: string; value: number; color: string; hint: string }) {
  return (
    <Tooltip label={hint} multiline maw={280}>
      <Badge variant="light" color={value > 0 ? color : 'gray'} tt="none" opacity={value > 0 ? 1 : 0.6}>{value} {label}</Badge>
    </Tooltip>
  );
}
