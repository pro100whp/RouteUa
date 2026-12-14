import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Anchor, Badge, Button, Drawer, Group, Modal, Stack, Switch, Table, Text, TextInput } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconList, IconPlus } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { TelegramChannel, TelegramPost } from '../../api/types';
import { DataState, DataTable } from '../../components/DataState';
import { Hint } from '../../components/Hint';
import { PageHeader } from '../../components/PageHeader';
import { formatDateTime } from '../../utils/format';
import { isLink, postStatusColors, postStatusLabels } from '../roadEvents/roadEventUtils';

// Адмін платформи: Telegram-канали, з яких система бере дорожні події.
// «Фільтр ключових слів» — для новинних каналів: у ШІ йдуть лише пости про мости, ДТП, затори тощо.
export function TelegramChannelsPage() {
  const channels = useQuery({ queryKey: ['telegram-channels'], queryFn: () => api<TelegramChannel[]>('/api/admin/telegram-channels') });
  const [isAdding, setIsAdding] = useState(false);
  const [postsOf, setPostsOf] = useState<TelegramChannel | null>(null);

  return (
    <>
      <PageHeader title="Telegram-канали">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setIsAdding(true)}>Додати канал</Button>
      </PageHeader>
      <Text size="sm" c="dimmed" mb="md">
        Система сама читає ці канали кожні кілька хвилин — акаунт Telegram для цього не потрібен.
        Прочитати негайно можна кнопкою «Прочитати канали зараз» на сторінці «Дорожні події».
      </Text>

      <DataState isLoading={channels.isLoading} error={channels.error} isEmpty={(channels.data ?? []).length === 0}>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Канал</Table.Th>
              <Table.Th>Активний</Table.Th>
              <Table.Th><Group gap={4} wrap="nowrap">Що читати <Hint text="У новинних каналах багато зайвого: увімкніть фільтр — і система розбиратиме лише дописи зі словами «міст», «ДТП», «затор», «перекриття»." /></Group></Table.Th>
              <Table.Th>Останнє читання</Table.Th>
              <Table.Th>Постів / подій</Table.Th>
              <Table.Th w={60} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {(channels.data ?? []).map((channel) => <ChannelRow key={channel.id} channel={channel} onPosts={() => setPostsOf(channel)} />)}
          </Table.Tbody>
        </DataTable>
      </DataState>

      {isAdding && <AddChannelModal onClose={() => setIsAdding(false)} />}
      {postsOf && <PostsDrawer channel={postsOf} onClose={() => setPostsOf(null)} />}
    </>
  );
}

function ChannelRow({ channel, onPosts }: { channel: TelegramChannel; onPosts: () => void }) {
  const update = useApiMutation(
    (changes: Partial<TelegramChannel>) =>
      api<TelegramChannel>(`/api/admin/telegram-channels/${channel.id}`, { method: 'PUT', body: { ...channel, ...changes } }),
    { invalidate: ['telegram-channels'], success: 'Канал збережено' },
  );

  return (
    <Table.Tr>
      <Table.Td>
        <Anchor href={`https://t.me/s/${channel.username}`} target="_blank" size="sm">@{channel.username}</Anchor>
        <Text size="xs" c="dimmed">{channel.title}</Text>
      </Table.Td>
      <Table.Td>
        <Switch checked={channel.isActive} disabled={update.isPending} onChange={(e) => update.mutate({ isActive: e.currentTarget.checked })} />
      </Table.Td>
      <Table.Td>
        <Switch checked={channel.useKeywordFilter} disabled={update.isPending}
          label={channel.useKeywordFilter ? 'лише дописи про дороги' : 'усі дописи'}
          onChange={(e) => update.mutate({ useKeywordFilter: e.currentTarget.checked })} />
      </Table.Td>
      <Table.Td>
        <Text size="sm">{channel.lastCheckedAt ? formatDateTime(channel.lastCheckedAt) : 'ще не читали'}</Text>
        {channel.lastError && <Text size="xs" c="red">{channel.lastError}</Text>}
      </Table.Td>
      <Table.Td>{channel.postCount} / {channel.eventCount}</Table.Td>
      <Table.Td>
        <Button size="xs" variant="subtle" leftSection={<IconList size={14} />} onClick={onPosts}>Пости</Button>
      </Table.Td>
    </Table.Tr>
  );
}

function AddChannelModal({ onClose }: { onClose: () => void }) {
  const form = useForm({
    initialValues: { username: '', title: '', useKeywordFilter: true },
    validate: { username: (v) => (v.trim() ? null : 'Вкажіть username або посилання t.me') },
  });
  const save = useApiMutation(
    (values: typeof form.values) =>
      api<TelegramChannel>('/api/admin/telegram-channels', { method: 'POST', body: { ...values, title: values.title.trim() || null, isActive: true } }),
    { invalidate: ['telegram-channels'], success: 'Канал додано', onSuccess: onClose },
  );

  return (
    <Modal opened onClose={onClose} title="Новий Telegram-канал">
      <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
        <Stack>
          <TextInput label="Канал" withAsterisk placeholder="kyivpasstrans або https://t.me/kyivpasstrans" {...form.getInputProps('username')} />
          <TextInput label="Назва" placeholder="необов'язково" {...form.getInputProps('title')} />
          <Switch label="Фільтр ключових слів (для новинних каналів)" {...form.getInputProps('useKeywordFilter', { type: 'checkbox' })} />
          <Alert color="blue">Перше читання бере лише кілька останніх постів, далі — усі нові.</Alert>
          <Group justify="flex-end">
            <Button variant="default" onClick={onClose}>Скасувати</Button>
            <Button type="submit" loading={save.isPending}>Додати</Button>
          </Group>
        </Stack>
      </form>
    </Modal>
  );
}

// Останні пости каналу і що з ними сталося (відсіяно фільтром, не про рух, подія, помилка ШІ).
function PostsDrawer({ channel, onClose }: { channel: TelegramChannel; onClose: () => void }) {
  const posts = useQuery({
    queryKey: ['telegram-posts', channel.id],
    queryFn: () => api<TelegramPost[]>(`/api/admin/telegram-channels/${channel.id}/posts`),
  });
  return (
    <Drawer opened onClose={onClose} position="right" size="lg" title={`Останні пости @${channel.username}`}>
      <DataState isLoading={posts.isLoading} error={posts.error} isEmpty={(posts.data ?? []).length === 0} emptyText="Дописів ще немає" emptyHint="Канал щойно додано або він давно нічого не публікував.">
        <Stack>
          {(posts.data ?? []).map((post) => (
            <Stack key={post.id} gap={4} style={{ borderBottom: '1px solid var(--mantine-color-default-border)', paddingBottom: 8 }}>
              <Group justify="space-between">
                {isLink(post.url)
                  ? <Anchor href={post.url} target="_blank" size="xs">{formatDateTime(post.postedAt)}</Anchor>
                  : <Text size="xs">{formatDateTime(post.postedAt)} · тестовий пост</Text>}
                <Badge size="sm" variant="light" color={postStatusColors[post.status]}>{postStatusLabels[post.status] ?? post.status}</Badge>
              </Group>
              <Text size="sm" lineClamp={4} style={{ whiteSpace: 'pre-line' }}>{post.text}</Text>
              {post.statusNote && <Text size="xs" c="dimmed">{post.statusNote}</Text>}
            </Stack>
          ))}
        </Stack>
      </DataState>
    </Drawer>
  );
}
