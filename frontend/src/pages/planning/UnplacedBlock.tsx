import { useState } from 'react';
import { ActionIcon, Alert, Badge, Group, Menu, Stack, Text } from '@mantine/core';
import { IconCalendarShare, IconClockEdit, IconDotsVertical, IconGripVertical, IconUser, IconWand } from '@tabler/icons-react';
import type { OrderListItem, PlanningDay } from '../../api/types';
import { formatKg, formatWindow } from '../../utils/format';
import { MoveDateModal, WindowModal } from './PlanDialogs';
import { dragSource } from './dragOrder';
import type { PlanEdits } from './usePlanEdits';

// «Не розміщено»: замовлення поза планом з причиною. Їх можна перетягнути на картку кур'єра або вибрати дію в «⋯».
export function UnplacedBlock({ day, edits, onFocus }: { day: PlanningDay; edits: PlanEdits; onFocus: (orderId: number) => void }) {
  const plan = day.plan!;
  const unplaced = day.orders.filter((o) => plan.unplacedOrderIds.includes(o.id));
  if (unplaced.length === 0) return null;

  return (
    <Alert color="red" title={`Не розміщено: ${unplaced.length}`} p="sm">
      <Stack gap={6}>
        {unplaced.map((order) => <UnplacedRow key={order.id} order={order} day={day} edits={edits} onFocus={onFocus} />)}
      </Stack>
    </Alert>
  );
}

function UnplacedRow({ order, day, edits, onFocus }: { order: OrderListItem; day: PlanningDay; edits: PlanEdits; onFocus: (orderId: number) => void }) {
  const [dialog, setDialog] = useState<'date' | 'window' | null>(null);
  const reason = day.plan!.explanations.find((e) => e.orderId === order.id && e.kind !== 'CourierCheck');
  const removed = day.decisions.some((d) => d.orderId === order.id && d.excludedFromPlan);
  const options = edits.optionsOf(order.id);
  return (
    <Group gap={6} wrap="nowrap" align="flex-start" {...dragSource(order.id, edits.canEdit)} style={{ cursor: edits.canEdit ? 'grab' : undefined }}>
      {edits.canEdit && <IconGripVertical size={14} style={{ marginTop: 4, opacity: 0.4, flexShrink: 0 }} />}
      <div style={{ flex: 1 }} onClick={() => onFocus(order.id)}>
        <Text size="sm" component="div">
          <b>№{order.id}</b> {order.street}, {order.house} · {formatKg(order.totalWeightKg)}
          {(order.windowFrom || order.windowTo) && ` · вікно ${formatWindow(order.windowFrom, order.windowTo)}`}{' '}
          {removed && <Badge size="xs" color="teal" variant="light">прибрано вручну</Badge>}
        </Text>
        {reason && <Text size="xs" c="dimmed">{reason.text}</Text>}
      </div>
      {edits.canEdit && (
        <Menu position="bottom-end" width={300}>
          <Menu.Target>
            <ActionIcon size="sm" variant="subtle" aria-label={`Дії із замовленням №${order.id}`} disabled={edits.isBusy}><IconDotsVertical size={14} /></ActionIcon>
          </Menu.Target>
          <Menu.Dropdown>
            <Menu.Item leftSection={<IconWand size={14} />} onClick={() => edits.place({ orderId: order.id })}>Включити в найкращий маршрут</Menu.Item>
            <Menu.Label>Призначити кур'єру…</Menu.Label>
            {(options?.couriers ?? []).map((courier) => (
              <Menu.Item key={courier.courierId} leftSection={<IconUser size={14} />} onClick={() => edits.place({ orderId: order.id, courierId: courier.courierId })}>
                <Text size="sm">{courier.courierName}</Text>
                <Text size="xs" c={courier.fits ? 'teal' : 'orange.8'}>{courier.fits ? courier.text : `порушить правило: ${courier.text}`}</Text>
              </Menu.Item>
            ))}
            <Menu.Divider />
            <Menu.Item leftSection={<IconClockEdit size={14} />} onClick={() => setDialog('window')}>Змінити вікно клієнта</Menu.Item>
            <Menu.Item leftSection={<IconCalendarShare size={14} />} onClick={() => setDialog('date')}>Перенести на іншу дату</Menu.Item>
          </Menu.Dropdown>
        </Menu>
      )}
      {dialog === 'date' && <MoveDateModal orderIds={[order.id]} date={day.date} hint={options?.tomorrow} edits={edits} onClose={() => setDialog(null)} />}
      {dialog === 'window' && <WindowModal order={order} edits={edits} onClose={() => setDialog(null)} />}
    </Group>
  );
}
