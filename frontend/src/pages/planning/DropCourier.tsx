import { useState, type MouseEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { ActionIcon, Alert, Button, Group, Menu, Modal, Radio, Stack, Text, TextInput } from '@mantine/core';
import { IconDotsVertical, IconUserOff } from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { PlanningDay, PlanRoute } from '../../api/types';

// Зупинки, які ще можна передати іншим (кур'єр туди не доїхав).
const stopsLeft = (route: PlanRoute) => route.stops.filter((s) => s.statusCode === 'Planned' || s.statusCode === 'New').length;

// Картка кур'єра сама реагує на натискання (показує зупинку на карті) — меню й вікна не мають її зачіпати.
const stop = (event: MouseEvent) => event.stopPropagation();

// Меню «⋯» на картці кур'єра («Сьогодні», «Планування»): «Кур'єр вибув (захворів / зламалась машина)».
export function CourierMenu({ date, route }: { date: string; route: PlanRoute }) {
  const [opened, setOpened] = useState(false);
  return (
    <span onClick={stop}>
      <Menu position="bottom-end" withinPortal>
        <Menu.Target>
          <ActionIcon size="sm" variant="subtle" color="gray" aria-label={`Дії з кур'єром ${route.courierName}`}><IconDotsVertical size={16} /></ActionIcon>
        </Menu.Target>
        <Menu.Dropdown>
          <Menu.Item color="red" leftSection={<IconUserOff size={14} />} onClick={() => setOpened(true)}>
            Кур'єр вибув (захворів / зламалась машина)
          </Menu.Item>
        </Menu.Dropdown>
      </Menu>
      {opened && <DropCourierModal date={date} route={route} onClose={() => setOpened(false)} />}
    </span>
  );
}

// Кур'єр уже вибув: причина і, якщо за ним ще лишились зупинки, — кнопка передати їх іншим.
export function DropNote({ date, route }: { date: string; route: PlanRoute }) {
  const replan = useDrop(date, () => {});
  if (!route.dropNote) return null;
  const left = route.actualEnd ? 0 : stopsLeft(route);
  return (
    <Alert color="orange" p="xs" mt={6} onClick={stop}>
      <Text size="xs" fw={600}>{route.courierName} {route.dropNote}</Text>
      {left > 0 && (
        <Group gap="xs" mt={4}>
          <Text size="xs">Не передано зупинок: {left}</Text>
          <Button size="compact-xs" color="orange" loading={replan.isPending}
            onClick={() => replan.mutate({ courierId: route.courierId, reason: route.dropNote!.split(': ').slice(1).join(': '), replan: true })}>
            Перепланувати їх
          </Button>
        </Group>
      )}
    </Alert>
  );
}

interface DropRequest { courierId: number; reason: string; replan: boolean }

function useDrop(date: string, onDone: () => void) {
  const queryClient = useQueryClient();
  return useApiMutation(
    ({ courierId, reason, replan }: DropRequest) =>
      api<PlanningDay>(`/api/planning/${date}/couriers/${courierId}/drop`, { method: 'POST', body: { reason, replan } }),
    {
      invalidate: ['orders', 'shifts'],
      success: (day) => (day.plan?.unplacedOrderIds.length
        ? `Зміну кур'єра закінчено. Не розміщено замовлень: ${day.plan.unplacedOrderIds.length} — вирішіть їх на «Плануванні»`
        : "Зміну кур'єра закінчено"),
      onSuccess: (day) => { queryClient.setQueryData(['planning', date], day); onDone(); },
    },
  );
}

const reasons = ['захворів', 'зламалась машина', 'особисті обставини'];

// Крок 1 — причина, крок 2 (у тих самих кнопках) — чи передати його зупинки іншим.
function DropCourierModal({ date, route, onClose }: { date: string; route: PlanRoute; onClose: () => void }) {
  const [reason, setReason] = useState<string | null>(null);
  const [other, setOther] = useState('');
  const drop = useDrop(date, onClose);
  const left = stopsLeft(route);
  const text = reason === 'other' ? other.trim() : reason;
  const send = (replan: boolean) => drop.mutate({ courierId: route.courierId, reason: text!, replan });

  return (
    <Modal opened onClose={onClose} title={`${route.courierName} вибув`}>
      <Stack gap="sm">
        <Radio.Group label="Що сталося?" value={reason} onChange={setReason}>
          <Stack gap={6} mt={6}>
            {reasons.map((r) => <Radio key={r} value={r} label={r[0].toUpperCase() + r.slice(1)} />)}
            <Radio value="other" label="Інше" />
          </Stack>
        </Radio.Group>
        {reason === 'other' && <TextInput placeholder="Коротко: що сталося" maxLength={200} value={other} onChange={(e) => setOther(e.currentTarget.value)} />}

        <Text size="sm">
          {left > 0
            ? <>Зміна закінчиться зараз. <b>Перепланувати його {left} {left === 1 ? 'зупинку' : left < 5 ? 'зупинки' : 'зупинок'}?</b> Їх отримають інші кур'єри на зміні; уже виконані доставки не зміняться.</>
            : "Зміна закінчиться зараз. Недоставлених зупинок у нього немає."}
        </Text>
        <Text size="xs" c="dimmed">Якщо кур'єр повернеться — поновіть його зміну в блоці «Хто працює» на «Плануванні».</Text>

        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>Скасувати</Button>
          <Button variant={left > 0 ? 'light' : 'filled'} color="red" disabled={!text} loading={drop.isPending && !drop.variables?.replan} onClick={() => send(false)}>
            Лише позначити
          </Button>
          {left > 0 && (
            <Button color="red" disabled={!text} loading={drop.isPending && drop.variables?.replan} onClick={() => send(true)}>Перепланувати</Button>
          )}
        </Group>
      </Stack>
    </Modal>
  );
}
