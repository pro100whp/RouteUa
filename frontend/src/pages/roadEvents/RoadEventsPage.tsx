import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Anchor, Badge, Button, Group, Stack, Table, Text, Tooltip } from '@mantine/core';
import { IconBrandTelegram, IconPlus, IconRefresh, IconTestPipe } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { BusinessSettings, RoadEvent, RoadEventStatus, TelegramPollResult } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { Roles } from '../../auth/roles';
import { DataState, DataTable } from '../../components/DataState';
import { FilterChips } from '../../components/FilterChips';
import { Hint } from '../../components/Hint';
import { PageHeader } from '../../components/PageHeader';
import { formatDateTime } from '../../utils/format';
import type { SuccessMessage } from '../../utils/notify';
import { AddRoadEventModal } from './AddRoadEventModal';
import { PollResultModal, TestPostModal } from './TelegramModals';
import { TelegramStats } from './TelegramStats';
import { isLink, severityColors, statusColors, statusLabels } from './roadEventUtils';

type Filter = RoadEventStatus | 'All';

// Дорожні події (розділ 5.5): з Telegram через ШІ (статус «Нова») і введені вручну.
// Диспетчер підтверджує або відхиляє; у маршрутизації враховуються лише підтверджені.
export function RoadEventsPage() {
  const { user } = useAuth();
  const canReadTelegram = user?.role === Roles.Dispatcher || user?.role === Roles.PlatformAdmin;
  const [filter, setFilter] = useState<Filter>('New');
  const [modal, setModal] = useState<'add' | 'test' | null>(null);
  const [pollResult, setPollResult] = useState<TelegramPollResult | null>(null);

  const events = useQuery({
    queryKey: ['road-events', filter],
    queryFn: () => api<RoadEvent[]>(`/api/road-events${filter === 'All' ? '' : `?status=${filter}`}`),
  });

  const poll = useApiMutation(() => api<TelegramPollResult>('/api/road-events/telegram/poll', { method: 'POST' }), {
    invalidate: ['road-events', 'road-events-count', 'telegram-stats'],
    success: (result) => (result.eventsCreated > 0 ? `Знайдено нових подій: ${result.eventsCreated}. Перевірте їх у списку «Нові».` : 'Канали прочитано — нових подій немає.'),
    onSuccess: setPollResult,
  });

  return (
    <>
      <PageHeader title="Дорожні події">
        {canReadTelegram && (
          <>
            <Button variant="light" leftSection={<IconTestPipe size={16} />} onClick={() => setModal('test')}>Перевірити на прикладі</Button>
            <Button variant="light" leftSection={<IconRefresh size={16} />} loading={poll.isPending} onClick={() => poll.mutate(undefined)}>
              Прочитати канали зараз
            </Button>
          </>
        )}
        <Button leftSection={<IconPlus size={16} />} onClick={() => setModal('add')}>Додати подію</Button>
      </PageHeader>

      <TelegramStats />
      <AutoConfirmHint />
      <div style={{ marginBottom: 'var(--mantine-spacing-sm)' }}>
      <FilterChips<Filter>
        label="Статус події"
        value={filter}
        onChange={setFilter}
        options={[
          { value: 'New', label: 'Нові' },
          { value: 'Confirmed', label: 'Підтверджені' },
          { value: 'Rejected', label: 'Відхилені' },
          { value: 'Finished', label: 'Завершені' },
          { value: 'All', label: 'Усі' },
        ]}
      />
      </div>

      <DataState isLoading={events.isLoading} error={events.error} isEmpty={(events.data ?? []).length === 0}
        emptyText={filter === 'New' ? 'Нових подій немає — усе перевірено' : 'Таких подій немає'}
        emptyHint={filter === 'New' ? 'Система читає Telegram-канали сама кожні кілька хвилин. Якщо знаєте про перекриття, додайте його вручну.' : 'Змініть фільтр угорі, щоб побачити інші події.'}>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Подія</Table.Th>
              <Table.Th>Місце</Table.Th>
              <Table.Th>Час</Table.Th>
              <Table.Th>Джерело</Table.Th>
              <Table.Th>Статус</Table.Th>
              <Table.Th w={220} />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {(events.data ?? []).map((event) => <EventRow key={event.id} event={event} />)}
          </Table.Tbody>
        </DataTable>
      </DataState>

      {modal === 'add' && <AddRoadEventModal onClose={() => setModal(null)} />}
      {modal === 'test' && <TestPostModal onClose={() => setModal(null)} />}
      {pollResult && <PollResultModal result={pollResult} onClose={() => setPollResult(null)} />}
    </>
  );
}

// Хто підтверджує події: диспетчер чи система (перемикач — у «Налаштуваннях» власника).
function AutoConfirmHint() {
  const { user } = useAuth();
  const settings = useQuery({
    queryKey: ['business-settings'], queryFn: () => api<BusinessSettings>('/api/business/settings'), enabled: user?.role !== Roles.PlatformAdmin,
  });
  if (!settings.data) return null;
  const percent = Math.round(settings.data.autoConfirmMinConfidence * 100);
  // Перемикач — у «Налаштуваннях»; власнику даємо посилання, решті — просто назву сторінки.
  const settingsLink = user?.role === Roles.Owner ? <Anchor component={Link} to="/settings" size="sm">«Налаштуваннях»</Anchor> : '«Налаштуваннях»';
  return (
    <Text size="sm" c="dimmed" mb="sm">
      {settings.data.autoConfirmRoadEvents
        ? <>Події з Telegram, у яких ШІ впевнений (≥ {percent}%) і розпізнав місце, підтверджуються автоматично. Решту підтверджує диспетчер.
          {' '}Вимкнути можна в {settingsLink}.</>
        : <>На маршрути впливають лише підтверджені події. Зараз кожну подію підтверджує диспетчер.
          {' '}Увімкнути автопідтвердження можна в {settingsLink}.</>}
    </Text>
  );
}

// Дія модерації: підтвердити / відхилити / завершити. Після неї оновлюємо список, лічильник у меню і карту планування.
function useEventAction(id: number, name: 'confirm' | 'reject' | 'finish', success: string | SuccessMessage) {
  return useApiMutation(() => api<RoadEvent>(`/api/road-events/${id}/${name}`, { method: 'POST' }), {
    invalidate: ['road-events', 'road-events-count', 'planning'],
    success: () => success,
  });
}

function EventRow({ event }: { event: RoadEvent }) {
  const confirm = useEventAction(event.id, 'confirm', { text: 'Подію підтверджено. Якщо маршрути вже складено — перебудуйте їх, щоб об\'їхати.', link: { to: '/planning', label: 'До планування' } });
  const reject = useEventAction(event.id, 'reject', 'Подію відхилено — на маршрути вона не впливає');
  const finish = useEventAction(event.id, 'finish', 'Подію завершено — рух вважається відновленим');

  return (
    <Table.Tr>
      <Table.Td>
        <Stack gap={2}>
          <Group gap={6}>
            <Text fw={600} size="sm">{event.typeName}</Text>
            <Badge size="xs" color={severityColors[event.severity]} variant="light">
              {event.severity === 'High' ? 'проїзду немає' : event.severity === 'Medium' ? 'ускладнено' : 'затримки'}
            </Badge>
          </Group>
          {event.advice && <Text size="xs" c="dimmed">Порада: {event.advice}</Text>}
        </Stack>
      </Table.Td>
      <Table.Td>
        <Stack gap={2}>
          <Text size="sm">{event.locationText}</Text>
          <Text size="xs" c="dimmed">
            {event.keyLocationName ? event.keyLocationName : event.latitude != null ? 'точка на карті' : 'місце не розпізнано — на маршрути не вплине'}
            {event.direction ? ` · ${event.direction}` : ''}
          </Text>
        </Stack>
      </Table.Td>
      <Table.Td>
        <Text size="sm">{formatDateTime(event.startsAt)}</Text>
        <Text size="xs" c="dimmed">{event.endsAt ? `до ${formatDateTime(event.endsAt)}` : 'кінець невідомий — перестане діяти за 2 год'}</Text>
      </Table.Td>
      <Table.Td>
        {event.channelUsername ? (
          <Stack gap={2}>
            <Group gap={4}>
              <IconBrandTelegram size={14} />
              {isLink(event.postUrl)
                ? <Anchor href={event.postUrl!} target="_blank" size="sm">@{event.channelUsername}</Anchor>
                : <Text size="sm">@{event.channelUsername} (тестовий пост)</Text>}
            </Group>
            {event.postText && (
              <Tooltip label={event.postText} multiline w={360} withArrow>
                <Text size="xs" c="dimmed" lineClamp={2} maw={260}>{event.postText}</Text>
              </Tooltip>
            )}
            {event.aiConfidence != null && <Text size="xs" c="dimmed">впевненість ШІ {Math.round(event.aiConfidence * 100)}% <Hint text="Наскільки штучний інтелект певен, що правильно зрозумів допис. Менше 80% — прочитайте допис перед підтвердженням." /></Text>}
          </Stack>
        ) : (
          <Text size="sm">вручну</Text>
        )}
      </Table.Td>
      <Table.Td>
        <Badge color={statusColors[event.status]} variant="light">{statusLabels[event.status]}</Badge>
        {event.autoConfirmed && (
          <Tooltip label="Підтверджено автоматично: ШІ достатньо впевнений і місце розпізнано. Якщо подія помилкова — відхиліть її." multiline w={280}>
            <Badge size="xs" color="violet" variant="light" ml={4}>авто (ШІ)</Badge>
          </Tooltip>
        )}
        {event.moderatedBy && <Text size="xs" c="dimmed">{event.moderatedBy}</Text>}
      </Table.Td>
      <Table.Td>
        <Group gap={4} justify="flex-end">
          {event.status === 'New' && (
            <Button size="xs" loading={confirm.isPending} onClick={() => confirm.mutate(undefined)}>Підтвердити</Button>
          )}
          {(event.status === 'New' || event.status === 'Confirmed') && (
            <Button size="xs" variant="light" color="gray" loading={reject.isPending} onClick={() => reject.mutate(undefined)}>Відхилити</Button>
          )}
          {event.status === 'Confirmed' && (
            <Button size="xs" variant="light" loading={finish.isPending} onClick={() => finish.mutate(undefined)}>Завершити</Button>
          )}
        </Group>
      </Table.Td>
    </Table.Tr>
  );
}
