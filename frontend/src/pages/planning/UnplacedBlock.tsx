import { useState } from 'react';
import { ActionIcon, Anchor, Badge, Box, Button, Card, Checkbox, Collapse, Divider, Group, List, Menu, Modal, Stack, Text } from '@mantine/core';
import {
  IconCalendarShare, IconClockEdit, IconDotsVertical, IconGripVertical, IconPhone, IconStairs, IconUser, IconWand, IconX,
} from '@tabler/icons-react';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { PlanningDay } from '../../api/types';
import { ConfirmModal } from '../../components/ConfirmModal';
import { formatKg, formatWindow } from '../../utils/format';
import { MoveDateModal, WindowModal } from './PlanDialogs';
import { dragSource } from './dragOrder';
import { groupUnplaced, type UnplacedGroup, type UnplacedItem } from './unplacedGroups';
import type { PlanEdits } from './usePlanEdits';

// «Не розміщено»: замовлення поза планом, згруповані за причиною, і що з ними можна зробити — по одному або кілька разом.
export function UnplacedBlock({ day, edits, onFocus }: { day: PlanningDay; edits: PlanEdits; onFocus: (orderId: number) => void }) {
  const [selected, setSelected] = useState<number[]>([]);
  const [bulk, setBulk] = useState<'onFoot' | 'date' | null>(null);
  const unplaced = day.orders.filter((o) => day.plan!.unplacedOrderIds.includes(o.id));
  if (unplaced.length === 0) return null;

  const removed = new Set(day.decisions.filter((d) => d.excludedFromPlan).map((d) => d.orderId));
  const groups = groupUnplaced(unplaced, day.plan!.explanations, removed);
  // Нічого не вибрано — масова дія стосується всіх.
  const chosen = selected.filter((id) => unplaced.some((o) => o.id === id));
  const ids = chosen.length > 0 ? chosen : unplaced.map((o) => o.id);
  const lightIds = ids.filter((id) => edits.optionsOf(id)?.onFoot);
  const scope = chosen.length > 0 ? `вибрані (${ids.length})` : 'всі';
  const toggle = (id: number) => setSelected(chosen.includes(id) ? chosen.filter((x) => x !== id) : [...chosen, id]);

  return (
    <Card padding="sm" style={{ flexShrink: 0, borderLeft: '3px solid var(--mantine-color-red-6)' }}>
      <Text fw={600} size="sm">Не розміщено: {unplaced.length}</Text>
      <Text size="xs" c="dimmed">
        {edits.canEdit ? 'Виберіть дію в «⋯» або перетягніть до кур\'єра — на картку чи часову шкалу.' : 'Не потрапили в жоден маршрут.'}
      </Text>
      {edits.canEdit && unplaced.length > 1 && (
        <Group gap="xs" mt="xs">
          {lightIds.length > 0 && (
            <Button size="compact-xs" variant="light" color="orange" leftSection={<IconStairs size={14} />} disabled={edits.isBusy} onClick={() => setBulk('onFoot')}>
              Включити {scope} без світла
            </Button>
          )}
          <Button size="compact-xs" variant="default" leftSection={<IconCalendarShare size={14} />} disabled={edits.isBusy} onClick={() => setBulk('date')}>
            Перенести {scope} на завтра
          </Button>
        </Group>
      )}
      <Stack gap="sm" mt="sm">
        {groups.map((group) => (
          <UnplacedGroupBlock key={group.key} group={group} day={day} edits={edits} selected={chosen} onToggle={unplaced.length > 1 ? toggle : undefined} onFocus={onFocus} />
        ))}
      </Stack>
      {bulk === 'date' && <MoveDateModal orderIds={ids} date={day.date} edits={edits} onClose={() => { setBulk(null); setSelected([]); }} />}
      {bulk === 'onFoot' && (
        <OnFootModal orderIds={lightIds} edits={edits} onClose={() => setBulk(null)}
          onConfirm={() => { edits.placeMany(lightIds, true); setSelected([]); }} />
      )}
    </Card>
  );
}

function UnplacedGroupBlock({ group, day, edits, selected, onToggle, onFocus }: {
  group: UnplacedGroup & { items: UnplacedItem[] }; day: PlanningDay; edits: PlanEdits; selected: number[];
  onToggle?: (id: number) => void; onFocus: (orderId: number) => void;
}) {
  return (
    <div>
      <Group gap={6}><Text size="sm" fw={600}>{group.title}</Text><Badge size="xs" variant="light" color="red">{group.items.length}</Badge></Group>
      <Text size="xs" c="dimmed" mb={4} lh={1.35}>{group.advice}</Text>
      <Stack gap={6}>
        {group.items.map((item) => (
          <UnplacedRow key={item.order.id} item={item} day={day} edits={edits} isSelected={selected.includes(item.order.id)}
            onToggle={onToggle && (() => onToggle(item.order.id))} onFocus={onFocus} />
        ))}
      </Stack>
    </div>
  );
}

function UnplacedRow({ item: { order, reason }, day, edits, isSelected, onToggle, onFocus }: {
  item: UnplacedItem; day: PlanningDay; edits: PlanEdits; isSelected: boolean; onToggle?: () => void; onFocus: (orderId: number) => void;
}) {
  const [dialog, setDialog] = useState<'date' | 'window' | 'onFoot' | 'cancel' | null>(null);
  const [isOpen, setIsOpen] = useState(false);
  const options = edits.optionsOf(order.id);
  const checks = day.plan!.explanations.filter((e) => e.orderId === order.id && e.kind === 'CourierCheck');
  // Найкорисніша підказка — одним рядком; решта — у «Чому?».
  const hint = options?.windowHint ?? options?.tomorrow;
  const cancel = useApiMutation(
    () => api(`/api/orders/${order.id}/cancel`, { method: 'POST', body: { reason: 'Скасовано диспетчером: не вдалося включити в маршрути' } }),
    { invalidate: ['orders', 'planning'], success: `Замовлення №${order.id} скасовано`, onSuccess: () => setDialog(null) },
  );

  return (
    <Group gap={6} wrap="nowrap" align="flex-start" {...dragSource(order.id, edits.canEdit)} style={{ cursor: edits.canEdit ? 'grab' : undefined }}>
      {edits.canEdit && <IconGripVertical size={14} style={{ marginTop: 4, opacity: 0.4, flexShrink: 0 }} />}
      {edits.canEdit && onToggle && <Checkbox size="xs" mt={3} checked={isSelected} onChange={onToggle} aria-label={`Вибрати №${order.id}`} />}
      <Box style={{ flex: 1, minWidth: 0 }}>
        <Text size="sm" style={{ cursor: 'pointer' }} onClick={() => onFocus(order.id)}>
          <b className="mono">№{order.id}</b> {order.street}, {order.house} · {formatKg(order.totalWeightKg)}
          {(order.windowFrom || order.windowTo) && ` · вікно ${formatWindow(order.windowFrom, order.windowTo)}`}
        </Text>
        {hint && edits.canEdit && <Text size="xs" c="teal">Підказка: {hint}</Text>}
        {reason && (
          <>
            <Anchor component="button" size="xs" onClick={() => setIsOpen(!isOpen)} aria-expanded={isOpen}>{isOpen ? 'Сховати' : 'Чому?'}</Anchor>
            <Collapse expanded={isOpen}>
              <Text size="xs" c="dimmed">{reason.text}</Text>
              {checks.map((c) => <Text key={c.id} size="xs" c="dimmed">• {c.text}</Text>)}
            </Collapse>
          </>
        )}
      </Box>
      {edits.canEdit && (
        <Menu position="bottom-end" width={320}>
          <Menu.Target>
            <ActionIcon size="sm" variant="subtle" aria-label={`Дії із замовленням №${order.id}`} disabled={edits.isBusy}><IconDotsVertical size={14} /></ActionIcon>
          </Menu.Target>
          <Menu.Dropdown>
            {options?.onFoot
              ? <Menu.Item leftSection={<IconStairs size={14} />} color="orange" onClick={() => setDialog('onFoot')}>Все одно включити — нести пішки…</Menu.Item>
              : <Menu.Item leftSection={<IconWand size={14} />} onClick={() => edits.place({ orderId: order.id })}>Включити в найкращий маршрут</Menu.Item>}
            <Menu.Label>Призначити кур'єру…</Menu.Label>
            {(options?.couriers ?? []).map((courier) => (
              <Menu.Item key={courier.courierId} leftSection={<IconUser size={14} />} onClick={() => edits.place({ orderId: order.id, courierId: courier.courierId })}>
                <Text size="sm">{courier.courierName}</Text>
                <Text size="xs" c={courier.fits ? 'teal' : 'orange'}>{courier.fits ? courier.text : `порушить правило: ${courier.text}`}</Text>
              </Menu.Item>
            ))}
            <Menu.Divider />
            <Menu.Item leftSection={<IconPhone size={14} />} component="a" href={`tel:${order.customerPhone}`}>
              Подзвонити: {order.customerName}<Text size="xs" c="dimmed">{order.customerPhone}</Text>
            </Menu.Item>
            <Menu.Item leftSection={<IconClockEdit size={14} />} onClick={() => setDialog('window')}>Змінити вікно клієнта</Menu.Item>
            <Menu.Item leftSection={<IconCalendarShare size={14} />} onClick={() => setDialog('date')}>Перенести на іншу дату</Menu.Item>
            <Menu.Item leftSection={<IconX size={14} />} color="red" onClick={() => setDialog('cancel')}>Скасувати замовлення</Menu.Item>
          </Menu.Dropdown>
        </Menu>
      )}
      {dialog === 'date' && <MoveDateModal orderIds={[order.id]} date={day.date} hint={options?.tomorrow} edits={edits} onClose={() => setDialog(null)} />}
      {dialog === 'window' && <WindowModal order={order} edits={edits} onClose={() => setDialog(null)} />}
      {dialog === 'onFoot' && (
        <OnFootModal orderIds={[order.id]} edits={edits} onClose={() => setDialog(null)} onConfirm={() => edits.place({ orderId: order.id, ignoreLight: true })} />
      )}
      {dialog === 'cancel' && (
        <ConfirmModal title={`Скасувати замовлення №${order.id}?`} confirmLabel="Скасувати замовлення" isLoading={cancel.isPending}
          message={`${order.customerName}, ${order.customerPhone}. Замовлення лишиться в історії, але його не доставлятимуть. Спершу попередьте клієнта.`}
          onConfirm={() => cancel.mutate(undefined)} onClose={() => setDialog(null)} />
      )}
    </Group>
  );
}

// Підтвердження «нести пішки»: хто повезе, на який поверх і скільки це додасть часу та грошей.
function OnFootModal({ orderIds, edits, onConfirm, onClose }: { orderIds: number[]; edits: PlanEdits; onConfirm: () => void; onClose: () => void }) {
  return (
    <Modal opened onClose={onClose} title={orderIds.length === 1 ? `Включити №${orderIds[0]} без огляду на світло?` : `Включити замовлень без огляду на світло: ${orderIds.length}`} size="lg">
      <Stack gap="sm">
        <Text size="sm">Ліфт може не працювати, і кур'єр нестиме замовлення сходами. Що буде:</Text>
        <List size="sm" spacing={4}>
          {orderIds.map((id) => <List.Item key={id}>№{id}: {edits.optionsOf(id)?.onFoot}</List.Item>)}
        </List>
        {orderIds.length > 1 && <Text size="xs" c="dimmed">Час кожного порахований окремо: разом деякі можуть не вміститися — вони лишаться тут.</Text>}
        <Divider />
        <Text size="xs" c="dimmed">Зупинки отримають позначку «без ліфта — пішки». Рішення збережеться і при «Перебудувати»; його можна скасувати.</Text>
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>Не включати</Button>
          <Button color="orange" onClick={() => { onConfirm(); onClose(); }}>Включити, нести пішки</Button>
        </Group>
      </Stack>
    </Modal>
  );
}
