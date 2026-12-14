import { useState } from 'react';
import { Alert, Badge, Button, Group, List, Modal, ScrollArea, SegmentedControl, Stack, Text, TextInput, UnstyledButton } from '@mantine/core';
import { DateInput, TimeInput } from '@mantine/dates';
import { IconSearch } from '@tabler/icons-react';
import dayjs from 'dayjs';
import type { OrderListItem, PlanningDay } from '../../api/types';
import { emptyToNull, formatKg, formatWindow, todayIso } from '../../utils/format';
import type { PlanEdits } from './usePlanEdits';

// Діалоги ручного керування: відмова правила («Все одно зробити?»), додати замовлення в маршрут, інша дата, вікно клієнта.

export function RefusalDialog({ edits }: { edits: PlanEdits }) {
  if (!edits.refusal) return null;
  const { request, error } = edits.refusal;
  return (
    <Modal opened onClose={edits.closeRefusal} title={`Не вдалося: ${error.message}`} size="lg">
      <Stack gap="sm">
        <Text size="sm">Що буде, якщо все одно зробити:</Text>
        <List size="sm" spacing={4}>
          {error.details.map((detail) => <List.Item key={detail}>{detail}</List.Item>)}
        </List>
        {error.alternative && !error.details.some((d) => d.includes('пішки')) && <Alert color="yellow" p="xs">{error.alternative}</Alert>}
        <Text size="xs" c="dimmed">Зупинка отримає позначку «вручну, всупереч правилу», дію можна буде скасувати.</Text>
        <Group justify="flex-end">
          <Button variant="default" onClick={edits.closeRefusal}>Не робити</Button>
          {error.alternative && (
            <Button color="yellow" variant="light" loading={edits.isBusy} onClick={() => edits.place({ ...request, ignoreLight: true, force: true })}>
              Нести пішки, без ліфта
            </Button>
          )}
          <Button color="red" loading={edits.isBusy} onClick={() => edits.place({ ...request, force: true })}>Все одно зробити</Button>
        </Group>
      </Stack>
    </Modal>
  );
}

// «+ Додати замовлення» в маршрут кур'єра: нерозміщені — першими, далі — з інших маршрутів; пошук за №, адресою, клієнтом.
export function AddOrderModal({ day, edits, courierId, courierName, onClose }: {
  day: PlanningDay; edits: PlanEdits; courierId: number; courierName: string; onClose: () => void;
}) {
  const [search, setSearch] = useState('');
  const [place, setPlace] = useState('best');
  const courierOf = new Map(day.plan?.routes.flatMap((r) => r.stops.map((s) => [s.orderId, r] as const)) ?? []);
  const text = search.trim().toLowerCase().replace('№', '');
  const list = day.orders
    .filter((o) => (o.statusCode === 'New' || o.statusCode === 'Planned') && courierOf.get(o.id)?.courierId !== courierId)
    .filter((o) => !text || String(o.id) === text || [o.customerName, o.customerPhone, o.street].some((v) => v.toLowerCase().includes(text)))
    .sort((a, b) => Number(courierOf.has(a.id)) - Number(courierOf.has(b.id)) || a.id - b.id);

  const add = (order: OrderListItem) => {
    edits.place({ orderId: order.id, courierId, atEnd: place === 'end' });
    onClose();
  };

  return (
    <Modal opened onClose={onClose} title={`Додати замовлення: ${courierName}`} size="lg">
      <Stack gap="sm">
        <Group>
          <TextInput leftSection={<IconSearch size={16} />} placeholder="№, адреса, клієнт або телефон" value={search} data-autofocus
            onChange={(e) => setSearch(e.currentTarget.value)} style={{ flex: 1 }} />
          <SegmentedControl size="xs" value={place} onChange={setPlace}
            data={[{ value: 'best', label: 'У найкраще місце' }, { value: 'end', label: 'У кінець маршруту' }]} />
        </Group>
        <ScrollArea.Autosize mah={420}>
          <Stack gap={4}>
            {list.map((order) => {
              const owner = courierOf.get(order.id);
              const option = edits.optionsOf(order.id)?.couriers.find((c) => c.courierId === courierId);
              return (
                <UnstyledButton key={order.id} onClick={() => add(order)} p={8}
                  style={{ border: '1px solid var(--mantine-color-default-border)', borderRadius: 8 }}>
                  <Group justify="space-between" wrap="nowrap">
                    <div>
                      <Text size="sm"><b>№{order.id}</b> {order.street}, {order.house} · {order.customerName}</Text>
                      <Text size="xs" c="dimmed">
                        {formatKg(order.totalWeightKg)}{order.windowFrom || order.windowTo ? ` · вікно ${formatWindow(order.windowFrom, order.windowTo)}` : ''}
                      </Text>
                      {option && <Text size="xs" c={option.fits ? 'teal' : 'orange.8'}>{option.fits ? option.text : `порушить правило: ${option.text}`}</Text>}
                    </div>
                    <Badge variant="light" color={owner ? 'gray' : 'red'} style={{ flexShrink: 0 }}>{owner ? `зараз: ${owner.courierName}` : 'не розміщено'}</Badge>
                  </Group>
                </UnstyledButton>
              );
            })}
            {list.length === 0 && (
              <Text c="dimmed" ta="center" p="md">
                {text ? 'Нічого не знайдено серед замовлень цього дня.' : 'Усі замовлення дня вже в цьому маршруті.'}
              </Text>
            )}
          </Stack>
        </ScrollArea.Autosize>
      </Stack>
    </Modal>
  );
}

export function MoveDateModal({ orderIds, date, hint, edits, onClose }: {
  orderIds: number[]; date: string; hint?: string | null; edits: PlanEdits; onClose: () => void;
}) {
  const [newDate, setNewDate] = useState<string | null>(dayjs(date).add(1, 'day').format('YYYY-MM-DD'));
  return (
    <Modal opened onClose={onClose} title={orderIds.length === 1 ? `Перенести №${orderIds[0]} на іншу дату` : `Перенести замовлень: ${orderIds.length}`}>
      <Stack gap="sm">
        <DateInput label="Нова дата доставки" value={newDate} onChange={setNewDate} valueFormat="DD.MM.YYYY" minDate={todayIso()} />
        {hint && <Text size="sm" c="dimmed">Підказка: {hint}.</Text>}
        <Text size="sm" c="dimmed">Замовлення зникне з цього дня і чекатиме на планування нового. Попередьте клієнта.</Text>
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>Скасувати</Button>
          <Button disabled={!newDate || newDate === date} onClick={() => { edits.moveToDate(orderIds, newDate!); onClose(); }}>Перенести</Button>
        </Group>
      </Stack>
    </Modal>
  );
}

export function WindowModal({ order, edits, onClose }: { order: OrderListItem; edits: PlanEdits; onClose: () => void }) {
  const [from, setFrom] = useState(order.windowFrom?.slice(0, 5) ?? '');
  const [to, setTo] = useState(order.windowTo?.slice(0, 5) ?? '');
  const options = edits.optionsOf(order.id);
  return (
    <Modal opened onClose={onClose} title={`Вікно доставки №${order.id}`}>
      <Stack gap="sm">
        <Text size="sm" c="dimmed">Коли клієнт чекає на доставку. Порожні поля — будь-який час. Спершу узгодьте з клієнтом: {order.customerPhone}.</Text>
        <Group grow>
          <TimeInput label="З" value={from} onChange={(e) => setFrom(e.currentTarget.value)} />
          <TimeInput label="До" value={to} onChange={(e) => setTo(e.currentTarget.value)} />
        </Group>
        {options?.windowHint && (
          <Alert color="blue" p="xs">
            Підказка алгоритму: {options.windowHint}.{' '}
            <Button size="compact-xs" variant="light" onClick={() => { setFrom(options.hintFrom!.slice(0, 5)); setTo(options.hintTo!.slice(0, 5)); }}>
              Підставити
            </Button>
          </Alert>
        )}
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>Скасувати</Button>
          <Button disabled={!!from && !!to && from >= to} onClick={() => { edits.changeWindow(order.id, emptyToNull(from), emptyToNull(to)); onClose(); }}>Зберегти</Button>
        </Group>
      </Stack>
    </Modal>
  );
}
