import type { ReactNode } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Button, Drawer, Group, Paper, SimpleGrid, Stack, Text, ThemeIcon } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import { IconAlertTriangle, IconBulb, IconTrafficCone } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { AttentionOrder, OutageRefreshResult, PlanningDay } from '../../api/types';
import { Hint } from '../../components/Hint';
import { plural, todayIso } from '../../utils/format';
import { AttentionBlock } from './AttentionBlock';
import { ago } from './planningUtils';

// Що перевірити до планування, одним рядком плиток: замовлення, які чекають рішення, графіки світла, непідтверджені події.
// Плитки немає — з цим усе гаразд (або воно не стосується вибраного дня).
export function DayDataStatus({ day }: { day: PlanningDay }) {
  const attention = useQuery({ queryKey: ['orders', 'attention'], queryFn: () => api<AttentionOrder[]>('/api/orders/attention') });
  const pending = useQuery({ queryKey: ['road-events-count'], queryFn: () => api<number>('/api/road-events/new-count') });
  const attentionCount = attention.data?.length ?? 0;
  const isActual = day.orders.length > 0 && day.date >= todayIso();
  const eventsCount = isActual ? pending.data ?? 0 : 0;
  const tiles = [attentionCount > 0, isActual, eventsCount > 0].filter(Boolean).length;
  if (tiles === 0) return null;
  return (
    <SimpleGrid cols={{ base: 1, md: tiles }} spacing="sm">
      {attentionCount > 0 && <AttentionTile count={attentionCount} />}
      {isActual && <LightTile day={day} />}
      {eventsCount > 0 && (
        <Tile color="yellow" icon={<IconTrafficCone size={16} />} action={<Button size="compact-xs" variant="default" component={Link} to="/road-events">Переглянути</Button>}>
          {eventsCount} {plural(eventsCount, 'непідтверджена дорожня подія', 'непідтверджені дорожні події', 'непідтверджених дорожніх подій')}{' '}
          <Hint text="На маршрути впливають лише підтверджені події. Підтвердьте або відхиліть їх до планування." />
        </Tile>
      )}
    </SimpleGrid>
  );
}

function Tile({ color, icon, action, children }: { color: string; icon: ReactNode; action?: ReactNode; children: ReactNode }) {
  return (
    <Paper withBorder px="sm" py={6}>
      <Group justify="space-between" wrap="nowrap" gap="sm">
        <Group gap="xs" wrap="nowrap">
          <ThemeIcon size={26} variant="light" color={color}>{icon}</ThemeIcon>
          <Text fz={13} component="div" lh={1.35}>{children}</Text>
        </Group>
        {action && <div style={{ flexShrink: 0 }}>{action}</div>}
      </Group>
    </Paper>
  );
}

// Невдалі доставки, де повтори вичерпано: картки з історією спроб і діями — у бічній панелі, щоб не відсувати карту.
function AttentionTile({ count }: { count: number }) {
  const [opened, { open, close }] = useDisclosure();
  return (
    <Tile color="red" icon={<IconAlertTriangle size={16} />} action={<Button size="compact-xs" color="red" variant="light" onClick={open}>Вирішити</Button>}>
      <b>{count} {plural(count, 'замовлення чекає', 'замовлення чекають', 'замовлень чекають')}</b> на рішення{' '}
      <Hint text="Їх не вдалося доставити й після повторних спроб, тому система більше не планує їх сама." />
      <Drawer opened={opened} onClose={close} size="xl" title="Потребує уваги диспетчера">
        <Stack><AttentionBlock /></Stack>
      </Drawer>
    </Tile>
  );
}

function LightTile({ day }: { day: PlanningDay }) {
  const { light } = day;
  const refresh = useApiMutation(() => api<OutageRefreshResult>(`/api/outages/${day.date}/refresh`, { method: 'POST' }), {
    invalidate: ['planning', 'outages'],
    success: (result) => result.notUpdated > 0
      ? `Графіки світла: оновлено ${result.updated + result.fromCache}, без відповіді — ${result.notUpdated}`
      : 'Графіки світла актуальні',
  });
  const problems = [
    light.outdated > 0 && `${light.outdated} — застарілі`,
    light.unknown > 0 && `${light.unknown} — без даних`,
  ].filter(Boolean).join(', ');
  const hint = (light.checkedAt ? `Перевірено ${ago(light.checkedAt)}. ` : '')
    + 'Коли в будинку немає світла, не працює ліфт. Тому важкі замовлення на високі поверхи система ставить на час, коли світло є.'
    + (light.unknown > 0 ? ` Де графік невідомий, вони можуть потрапити на час без ліфта: ${light.canRefresh ? 'оновіть графіки або ' : ''}додайте їх вручну на сторінці «Відключення світла».` : '');

  return (
    <Tile color={light.fresh === light.total ? 'green' : 'yellow'} icon={<IconBulb size={16} />}
      action={light.canRefresh && (
        <Button size="compact-xs" variant="default" loading={refresh.isPending} onClick={() => refresh.mutate(undefined)}>
          Оновити
        </Button>
      )}>
      Світло: <b>{light.fresh} з {light.total}</b> графіків актуальні{problems && `, ${problems}`} <Hint text={hint} />
    </Tile>
  );
}
