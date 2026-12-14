import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Alert, Anchor, Button, Group, Text } from '@mantine/core';
import { IconBulb, IconRefresh, IconTrafficCone } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { OutageRefreshResult, PlanningDay } from '../../api/types';
import { Hint } from '../../components/Hint';
import { plural, todayIso } from '../../utils/format';
import { ago } from './planningUtils';

// На яких даних стоїть план: чи актуальні графіки світла і чи немає дорожніх подій, які ще чекають на диспетчера.
export function DayDataStatus({ day }: { day: PlanningDay }) {
  if (day.orders.length === 0 || day.date < todayIso()) return null;
  return (
    <>
      <LightStatus day={day} />
      <PendingRoadEvents />
    </>
  );
}

function LightStatus({ day }: { day: PlanningDay }) {
  const { light } = day;
  const refresh = useApiMutation(() => api<OutageRefreshResult>(`/api/outages/${day.date}/refresh`, { method: 'POST' }), {
    invalidate: ['planning', 'outages'],
    success: (result) => result.notUpdated > 0
      ? `Графіки світла: оновлено ${result.updated + result.fromCache}, без відповіді — ${result.notUpdated}`
      : 'Графіки світла актуальні',
  });
  const isFine = light.fresh === light.total;
  const problems = [
    light.outdated > 0 && `${light.outdated} — застарілі`,
    light.unknown > 0 && `${light.unknown} — без даних`,
  ].filter(Boolean).join(', ');

  return (
    <Alert color={isFine ? 'teal' : 'orange'} p="xs" icon={<IconBulb size={18} />}>
      <Group justify="space-between" wrap="nowrap">
        <div>
          <Text size="sm" component="div">
            Графіки світла: <b>{light.fresh} з {light.total}</b> адрес актуальні{problems && `, ${problems}`}{' '}
            <Hint text="Коли в будинку немає світла, не працює ліфт. Тому важкі замовлення на високі поверхи система ставить на час, коли світло є." />
            {light.checkedAt && <Text span size="xs" c="dimmed"> · перевірено {ago(light.checkedAt)}</Text>}
          </Text>
          {light.unknown > 0 && (
            <Text size="xs" c="dimmed">
              Де графік невідомий, важкі замовлення на високі поверхи можуть потрапити на час без ліфта. {light.canRefresh ? 'Оновіть графіки або додайте' : 'Додайте'} їх{' '}
              <Anchor component={Link} to="/outages" size="xs">вручну</Anchor>.
            </Text>
          )}
        </div>
        {light.canRefresh && (
          <Button size="xs" variant="default" leftSection={<IconRefresh size={14} />} loading={refresh.isPending} onClick={() => refresh.mutate(undefined)}>
            Оновити світло
          </Button>
        )}
      </Group>
    </Alert>
  );
}

// Непідтверджені події на маршрути не впливають — диспетчер має вирішити до планування.
function PendingRoadEvents() {
  const pending = useQuery({ queryKey: ['road-events-count'], queryFn: () => api<number>('/api/road-events/new-count') });
  const count = pending.data ?? 0;
  if (count === 0) return null;
  return (
    <Alert color="orange" p="xs" icon={<IconTrafficCone size={18} />}>
      <Group justify="space-between" wrap="nowrap">
        <Text size="sm">
          Є {count} {plural(count, 'непідтверджена дорожня подія', 'непідтверджені дорожні події', 'непідтверджених дорожніх подій')}.
          На маршрути впливають лише підтверджені — вирішіть це до планування.
        </Text>
        <Button size="xs" variant="default" component={Link} to="/road-events">Переглянути</Button>
      </Group>
    </Alert>
  );
}
