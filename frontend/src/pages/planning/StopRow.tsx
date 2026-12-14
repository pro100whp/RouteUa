import { useState } from 'react';
import { ActionIcon, Badge, Group, Menu, Stack, Text, Tooltip } from '@mantine/core';
import {
  IconArrowDown, IconArrowUp, IconCalendarShare, IconDotsVertical, IconGripVertical, IconMapPin, IconPinnedOff, IconTrash, IconUser,
} from '@tabler/icons-react';
import type { ManualDecision, OrderListItem, PlanRoute, PlanStop } from '../../api/types';
import { formatKg, formatWindow } from '../../utils/format';
import { MoveDateModal, WindowModal } from './PlanDialogs';
import { dragSource, useDropTarget } from './dragOrder';
import { hoverProps, useIsHovered } from './hoverStore';
import { isStopTouched, statusView } from '../../utils/statuses';
import { clock } from './planningUtils';
import type { PlanEdits } from './usePlanEdits';

// Рядок зупинки в картці маршруту: час, адреса, позначки, стрілки, меню «⋯». Його можна перетягнути, і на нього можна кинути інше замовлення.
export function StopRow({ stop, route, date, order, decision, isLightUnknown, edits, canEdit, onFocus }: {
  stop: PlanStop;
  route: PlanRoute;
  date: string;
  order: OrderListItem | undefined;
  decision: ManualDecision | undefined;
  isLightUnknown: boolean;
  edits: PlanEdits;
  canEdit: boolean;
  onFocus: (orderId: number) => void;
}) {
  const [dialog, setDialog] = useState<'date' | 'window' | null>(null);
  const isHovered = useIsHovered(stop.orderId);
  const options = edits.optionsOf(stop.orderId);
  const isFirst = stop.sequence === 1;
  const isLast = stop.sequence === route.stops.length;
  const shift = (delta: number) => edits.place({ orderId: stop.orderId, courierId: route.courierId, position: stop.sequence + delta });

  // Кинули замовлення на цю зупинку: стає на її місце (якщо тягнули зверху вниз у цьому ж маршруті — після неї).
  const drop = useDropTarget((orderId) => {
    if (orderId === stop.orderId) return;
    edits.place({ orderId, courierId: route.courierId, position: stop.sequence });
  }, canEdit);

  return (
    <Group gap={8} wrap="nowrap" align="flex-start" {...dragSource(stop.orderId, canEdit)} {...drop.props} {...hoverProps(stop.orderId)}
      style={{
        borderTop: '1px solid var(--mantine-color-default-border)', padding: '6px 0', marginInline: -4, paddingInline: 4, borderRadius: 4, cursor: canEdit ? 'grab' : undefined,
        background: drop.over && drop.over !== stop.orderId ? 'var(--mantine-primary-color-light)' : isHovered ? 'var(--mantine-color-default-hover)' : undefined,
      }}>
      {canEdit && <IconGripVertical size={14} style={{ marginTop: 4, opacity: 0.4, flexShrink: 0 }} />}
      <Text fw={600} size="sm" w={44} className="mono">{clock(stop.plannedArrival)}</Text>
      <Stack gap={2} style={{ flex: 1, minWidth: 0 }} onClick={() => onFocus(stop.orderId)}>
        <Text size="sm">{stop.sequence}. {stop.addressText}</Text>
        <Text size="xs" c="dimmed"><span className="mono">№{stop.orderId}</span> · {stop.customerName} · {formatKg(stop.weightKg)}</Text>
        <Group gap={4}>
          {stop.manualNote && (
            <Tooltip label="Так вирішив диспетчер. «⋯ → Зняти ручне рішення» — і при перебудові місце вибере алгоритм." multiline w={260}>
              <Badge size="xs" variant="light" color={stop.manualNote === 'вручну' ? 'teal' : 'orange'} style={{ height: 'auto' }}>{stop.manualNote}</Badge>
            </Tooltip>
          )}
          {(stop.windowFrom || stop.windowTo) && <Badge size="xs" variant="light" color="indigo">вікно {formatWindow(stop.windowFrom, stop.windowTo)}</Badge>}
          {stop.reloadBefore && <Badge size="xs" variant="light" color="blue">перед цим — на склад</Badge>}
          {stop.waitMinutes > 0 && <Badge size="xs" variant="light" color="gray">чекає {stop.waitMinutes} хв</Badge>}
          {stop.needsLift && (stop.noPowerWarning
            ? <Badge size="xs" color="orange">без ліфта — пішки на {stop.floor} поверх</Badge>
            : <Badge size="xs" variant="light" color="yellow">потрібен ліфт, {stop.floor} пов.</Badge>)}
          {stop.needsLift && isLightUnknown && (
            <Tooltip label="Графіка відключень для цього будинку немає, тому час зупинки вибрано без огляду на ліфт. Натисніть «Оновити світло» або уточніть у клієнта." multiline w={280}>
              <Badge size="xs" variant="light" color="orange" style={{ height: 'auto' }}>графік світла невідомий — правило ліфта не застосовано</Badge>
            </Tooltip>
          )}
          {stop.noPowerWarning && !stop.needsLift && <Badge size="xs" variant="light" color="gray">без світла, ліфт не потрібен</Badge>}
          {isStopTouched(stop.statusCode) && (
            <Badge size="xs" color={statusView(stop.statusCode).color}>
              {statusView(stop.statusCode).label}{stop.actualArrival ? ` ${clock(stop.actualArrival)}` : ''}
            </Badge>
          )}
        </Group>
      </Stack>

      {canEdit && (
        <Group gap={2} wrap="nowrap">
          <ArrowButton label="Раніше" blocked={isFirst ? 'Це перша зупинка' : options?.earlierBlocked} onClick={() => shift(-1)}><IconArrowUp size={14} /></ArrowButton>
          <ArrowButton label="Пізніше" blocked={isLast ? 'Це остання зупинка' : options?.laterBlocked} onClick={() => shift(1)}><IconArrowDown size={14} /></ArrowButton>
          <Menu position="bottom-end" width={280} withinPortal>
            <Menu.Target>
              <ActionIcon size="sm" variant="subtle" aria-label={`Дії із замовленням №${stop.orderId}`}><IconDotsVertical size={14} /></ActionIcon>
            </Menu.Target>
            <Menu.Dropdown>
              <Menu.Label>Перенести до…</Menu.Label>
              {(options?.couriers ?? []).filter((c) => c.courierId !== route.courierId).map((courier) => (
                <Menu.Item key={courier.courierId} leftSection={<IconUser size={14} />}
                  onClick={() => edits.place({ orderId: stop.orderId, courierId: courier.courierId })}>
                  <Text size="sm">{courier.courierName}</Text>
                  <Text size="xs" c={courier.fits ? 'teal' : 'orange'}>{courier.fits ? courier.text : `порушить правило: ${courier.text}`}</Text>
                </Menu.Item>
              ))}
              <Menu.Divider />
              <Menu.Item leftSection={<IconMapPin size={14} />} onClick={() => onFocus(stop.orderId)}>Показати на карті</Menu.Item>
              {order && <Menu.Item leftSection={<IconCalendarShare size={14} />} onClick={() => setDialog('window')}>Змінити вікно клієнта</Menu.Item>}
              <Menu.Item leftSection={<IconCalendarShare size={14} />} onClick={() => setDialog('date')}>Перенести на іншу дату</Menu.Item>
              {decision && <Menu.Item leftSection={<IconPinnedOff size={14} />} onClick={() => edits.unpin(stop.orderId)}>Зняти ручне рішення</Menu.Item>}
              <Menu.Item color="red" leftSection={<IconTrash size={14} />} onClick={() => edits.remove(stop.orderId)}>Прибрати з маршруту</Menu.Item>
            </Menu.Dropdown>
          </Menu>
        </Group>
      )}
      {dialog === 'date' && <MoveDateModal orderIds={[stop.orderId]} date={date} edits={edits} onClose={() => setDialog(null)} />}
      {dialog === 'window' && order && <WindowModal order={order} edits={edits} onClose={() => setDialog(null)} />}
    </Group>
  );
}

// Стрілка ↑↓: якщо переставити не можна — неактивна, а підказка пояснює чому.
function ArrowButton({ label, blocked, onClick, children }: {
  label: string; blocked: string | null | undefined; onClick: () => void; children: React.ReactNode;
}) {
  return (
    <Tooltip label={blocked ? `${label} не можна: ${blocked}` : label} multiline maw={320}>
      <ActionIcon size="sm" variant="subtle" aria-label={label} data-disabled={blocked ? true : undefined} aria-disabled={!!blocked}
        onClick={(event) => (blocked ? event.preventDefault() : onClick())}>
        {children}
      </ActionIcon>
    </Tooltip>
  );
}
