import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Badge, Button, Group, Modal, Select, SimpleGrid, Stack, Table, Text, Textarea } from '@mantine/core';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { PostProcessing, TelegramChannel, TelegramPollResult, TestPostResult } from '../../api/types';
import { postStatusColors, postStatusLabels, statusLabels } from './roadEventUtils';

// «Тестовий пост»: текст проходить той самий конвеєр, що й пости вибраного каналу
// (фільтр ключових слів, якщо він у каналу ввімкнений → ШІ → прив'язка до мосту → дублі).
export function TestPostModal({ onClose }: { onClose: () => void }) {
  const channels = useQuery({ queryKey: ['telegram-channels-list'], queryFn: () => api<TelegramChannel[]>('/api/road-events/telegram/channels') });
  const [channelId, setChannelId] = useState<string | null>(null);
  const [text, setText] = useState('ДТП на Дарницькому мосту, рух ускладнено в бік лівого берега. Об\'їжджайте мостом Патона.');
  const [result, setResult] = useState<TestPostResult | null>(null);

  const run = useApiMutation(
    () => api<TestPostResult>('/api/road-events/telegram/test-post', { method: 'POST', body: { channelId: Number(channelId), text } }),
    { invalidate: ['road-events', 'road-events-count'], success: 'Допис оброблено — результат нижче', onSuccess: setResult },
  );
  const selected = channels.data?.find((c) => String(c.id) === channelId);

  return (
    <Modal opened onClose={onClose} title="Перевірити на прикладі" size="lg">
      <Stack>
        <Text size="sm" c="dimmed">Вставте текст допису — система обробить його так само, як справжній допис з Telegram. Так видно, чи правильно вона розуміє події.</Text>
        <Select label="Від імені каналу" withAsterisk placeholder="Виберіть канал"
          data={(channels.data ?? []).map((c) => ({ value: String(c.id), label: `@${c.username}${c.useKeywordFilter ? ' (з фільтром ключових слів)' : ''}` }))}
          value={channelId} onChange={setChannelId} />
        {selected?.useKeywordFilter && (
          <Text size="xs" c="dimmed">У цього каналу ввімкнено фільтр: дописи без слів «міст», «ДТП», «затор», «перекрит» система пропускає.</Text>
        )}
        <Textarea label="Текст допису" autosize minRows={3} maxRows={8} value={text} onChange={(e) => setText(e.currentTarget.value)} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>Закрити</Button>
          <Button disabled={!channelId || !text.trim()} loading={run.isPending} onClick={() => run.mutate(undefined)}>Перевірити</Button>
        </Group>

        {result && (
          <Alert color={postStatusColors[result.post.status]} title={postStatusLabels[result.post.status] ?? result.post.status}>
            <Stack gap={4}>
              <Text size="sm">{result.post.note}</Text>
              {result.event && (
                <Text size="sm">
                  Подія №{result.event.id}: {result.event.typeName}, {result.event.keyLocationName ?? result.event.locationText}
                  {result.event.direction ? `, ${result.event.direction}` : ''} — статус «{statusLabels[result.event.status]}».
                  {result.post.isDuplicate || result.event.status !== 'New' ? '' : ' Підтвердіть її у списку «Нові».'}
                </Text>
              )}
            </Stack>
          </Alert>
        )}
      </Stack>
    </Modal>
  );
}

// Підсумок «Оновити зараз»: скільки нових постів, що з ними сталося, помилки каналів.
export function PollResultModal({ result, onClose }: { result: TelegramPollResult; onClose: () => void }) {
  return (
    <Modal opened onClose={onClose} title={`Прочитано каналів: ${result.channelsRead}`} size="xl">
      <Stack>
        <SimpleGrid cols={{ base: 3, sm: 6 }}>
          <Stat label="нових постів" value={result.newPosts} />
          <Stat label="нових подій" value={result.eventsCreated} color="green" />
          <Stat label="повторів" value={result.duplicates} />
          <Stat label="не про рух" value={result.irrelevant} />
          <Stat label="пропущено" value={result.skipped} />
          <Stat label="не розібрано" value={result.failed} color={result.failed > 0 ? 'red' : undefined} />
        </SimpleGrid>
        {result.errors.map((error) => <Alert key={error} color="red">{error}</Alert>)}
        {result.newPosts === 0 && (
          <Text c="dimmed" size="sm">
            {result.recent.length > 0
              ? 'Щойно нових постів немає: їх уже прочитала система у фоні (список нижче).'
              : 'Нових постів немає: канали нічого не публікували з минулого читання.'}
          </Text>
        )}
        {result.posts.length > 0 && <PostsTable posts={result.posts} />}
        {result.recent.length > 0 && (
          <>
            <Text fw={600} size="sm">
              Прочитано у фоні за останні 10 хв: {result.recent.length} постів, з них нових подій — {result.recent.filter((p) => p.roadEventId != null).length}
            </Text>
            <PostsTable posts={result.recent} />
          </>
        )}
      </Stack>
    </Modal>
  );
}

function Stat({ label, value, color }: { label: string; value: number; color?: string }) {
  return (
    <Stack gap={0} align="center">
      <Text fw={700} size="xl" c={color}>{value}</Text>
      <Text size="xs" c="dimmed" ta="center">{label}</Text>
    </Stack>
  );
}

function PostsTable({ posts }: { posts: PostProcessing[] }) {
  return (
    <Table striped verticalSpacing={4}>
      <Table.Tbody>
        {posts.map((p) => (
          <Table.Tr key={`${p.channelUsername}-${p.messageId}`}>
            <Table.Td><Text size="sm">@{p.channelUsername}/{p.messageId}</Text></Table.Td>
            <Table.Td><Badge size="sm" variant="light" color={postStatusColors[p.status]}>{postStatusLabels[p.status] ?? p.status}</Badge></Table.Td>
            <Table.Td><Text size="xs">{p.note}</Text></Table.Td>
          </Table.Tr>
        ))}
      </Table.Tbody>
    </Table>
  );
}
