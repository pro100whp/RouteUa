import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { Alert, Button, Checkbox, Group, List, Modal, Stack, Text } from '@mantine/core';
import { IconRefresh } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import { Hint } from '../../components/Hint';
import type { PlanningDay, PlanRoute } from '../../api/types';

// «Перепланувати залишок дня» (сьогоднішній відправлений план) — для «Планування» і «Сьогодні».
// Диспетчер позначає кур'єрів, які вибули сьогодні; сервер перерозподіляє лише недоставлені зупинки.
export function ReplanButton({ date, routes, onDone }: { date: string; routes: PlanRoute[]; onDone?: (day: PlanningDay) => void }) {
  const [opened, setOpened] = useState(false);
  return (
    <Group gap={4} wrap="nowrap">
      <Button color="indigo" variant="light" leftSection={<IconRefresh size={16} />} onClick={() => setOpened(true)}>
        Перепланувати залишок дня
      </Button>
      <Hint text="Заново розподіляє лише недоставлені замовлення — якщо кур'єр вибув або перекрили дорогу. Виконані доставки не змінюються." />
      {opened && <ReplanModal date={date} routes={routes} onClose={() => setOpened(false)} onDone={onDone} />}
    </Group>
  );
}

function ReplanModal({ date, routes, onClose, onDone }: {
  date: string; routes: PlanRoute[]; onClose: () => void; onDone?: (day: PlanningDay) => void;
}) {
  const [dropped, setDropped] = useState<string[]>([]);
  const queryClient = useQueryClient();
  const active = routes.filter((r) => !r.actualEnd);   // хто вже завершив маршрут — не переплановується

  const replan = useApiMutation(
    () => api<PlanningDay>(`/api/planning/${date}/replan`, { method: 'POST', body: { droppedCourierIds: dropped.map(Number) } }),
    {
      invalidate: ['orders'],
      success: (day) => ({
        text: 'Залишок дня переплановано, кур\'єри вже бачать нові маршрути.' +
          (day.plan?.unplacedOrderIds.length ? ` Не вдалося розмістити: ${day.plan.unplacedOrderIds.length}.` : ''),
        link: { to: '/planning', label: 'Що змінилось — «Чому так»' },
      }),
      onSuccess: (day) => {
        queryClient.setQueryData(['planning', date], day);
        onDone?.(day);
        onClose();
      },
    },
  );

  return (
    <Modal opened onClose={onClose} title="Перепланувати залишок дня" size="lg">
      <Stack gap="sm">
        <List size="sm" spacing={4}>
          <List.Item>Беремо лише <b>недоставлені</b> зупинки. Виконані й ті, де кур'єр зараз «на місці», не змінюються.</List.Item>
          <List.Item>Кур'єр продовжує з останньої позиції з телефона або з останньої виконаної зупинки, з поточного часу.</List.Item>
          <List.Item>Враховуються нові підтверджені дорожні події (перекриті мости, ДТП).</List.Item>
          <List.Item>Зупинки кур'єрів, які вибули, передаються іншим; чому — у «Чому так» → «Перепланування».</List.Item>
        </List>

        <Text fw={500} size="sm">Хто вибув сьогодні (зміна закінчиться зараз):</Text>
        <Checkbox.Group value={dropped} onChange={setDropped}>
          <Stack gap={6}>
            {active.map((route) => {
              const left = route.stops.filter((s) => s.statusCode === 'Planned').length;
              return (
                <Checkbox key={route.courierId} value={String(route.courierId)}
                  label={`${route.courierName} — недоставлених зупинок: ${left}`} />
              );
            })}
          </Stack>
        </Checkbox.Group>
        {active.length === 0 && <Alert color="gray">Усі маршрути вже завершено.</Alert>}

        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onClose}>Скасувати</Button>
          <Button color="indigo" loading={replan.isPending} disabled={active.length === 0} onClick={() => replan.mutate(undefined)}>
            Перепланувати
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}
