import { Group, Paper, Text, Tooltip } from '@mantine/core';
import type { OrderPower, PlanningDay, PlanStop } from '../../api/types';
import { CourierAvatar } from '../../components/CourierAvatar';
import { formatWindow, kyivNow, todayIso } from '../../utils/format';
import { statusView } from '../../utils/statuses';
import { dragSource, useDropTarget } from './dragOrder';
import { hoverProps, useHovered, useIsHovered } from './hoverStore';
import { clock, courierColor, shortName } from './planningUtils';
import type { PlanEdits } from './usePlanEdits';

const LABEL_WIDTH = 168;

interface TimelineRow {
  courierId: number;
  courierName: string;
  shiftStart: string;
  shiftEnd: string;
  plannedStart: string | null;
  plannedEnd: string | null;
  stops: PlanStop[];
}

// «09:30:00» або «2026-12-14T09:30:00» → хвилини від початку доби.
function toMinutes(value: string) {
  const time = value.includes('T') ? value.split('T')[1] : value;
  const [hours, minutes] = time.split(':').map(Number);
  return hours * 60 + minutes;
}

// Шкала дня: від найранішої до найпізнішої події серед усіх кур'єрів, по цілих годинах. x — відсоток ширини.
function makeScale(rows: TimelineRow[]) {
  const times = rows.flatMap((r) => [toMinutes(r.shiftStart), toMinutes(r.shiftEnd), ...[r.plannedStart, r.plannedEnd].filter((t) => t != null).map(toMinutes)]);
  const from = Math.floor(Math.min(...times) / 60) * 60;
  const to = Math.ceil(Math.max(...times) / 60) * 60;
  const x = (minutes: number) => `${((Math.min(Math.max(minutes, from), to) - from) / (to - from)) * 100}%`;
  return { from, to, x, width: (start: number, end: number) => `calc(${x(end)} - ${x(start)})` };
}

type Scale = ReturnType<typeof makeScale>;

// Часова шкала дня (Gantt): рядок на кожного кур'єра, зупинки — блоками за часом.
// Зупинку можна перетягнути до іншого кур'єра або на інший час того самого — сервер перевірить правила, як і в картках.
export function Timeline({ day, edits, onFocus }: { day: PlanningDay; edits: PlanEdits; onFocus: (orderId: number) => void }) {
  const plan = day.plan!;
  const rows: TimelineRow[] = [...plan.routes, ...plan.idleCouriers.map((c) => ({ ...c, plannedStart: null, plannedEnd: null, stops: [] }))];
  if (rows.length === 0) return null;
  const scale = makeScale(rows);
  const hours = Array.from({ length: (scale.to - scale.from) / 60 + 1 }, (_, index) => scale.from + index * 60);
  const now = toMinutes(kyivNow().slice(11));
  const isNowVisible = day.date === todayIso() && now > scale.from && now < scale.to;
  const power = new Map(day.power.map((p) => [p.orderId, p]));

  return (
    <Paper withBorder p="xs" pr="md" style={{ flexShrink: 0 }}>
      <div style={{ position: 'relative', marginLeft: LABEL_WIDTH, height: 18 }}>
        {hours.map((hour) => (
          <Text key={hour} span c="dimmed" fz={11} className="mono" style={{ position: 'absolute', left: scale.x(hour), transform: hour === scale.to ? 'translateX(-100%)' : 'translateX(-50%)' }}>
            {String(hour / 60).padStart(2, '0')}:00
          </Text>
        ))}
      </div>
      <div style={{ position: 'relative' }}>
        <div style={{ position: 'absolute', inset: `0 0 0 ${LABEL_WIDTH}px`, pointerEvents: 'none' }}>
          {hours.map((hour) => <div key={hour} style={{ position: 'absolute', left: scale.x(hour), top: 0, bottom: 0, width: 1, background: 'var(--mantine-color-default-border)' }} />)}
          {isNowVisible && <div title="Зараз" style={{ position: 'absolute', left: scale.x(now), top: 0, bottom: 0, width: 2, background: 'var(--mantine-color-red-6)', zIndex: 4 }} />}
        </div>
        {rows.map((row) => <CourierRow key={row.courierId} row={row} scale={scale} power={power} edits={edits} onFocus={onFocus} />)}
      </div>
      <TimelineLegend canEdit={edits.canEdit} />
    </Paper>
  );
}

function CourierRow({ row, scale, power, edits, onFocus }: {
  row: TimelineRow; scale: Scale; power: Map<number, OrderPower>; edits: PlanEdits; onFocus: (orderId: number) => void;
}) {
  const color = courierColor(row.courierId);
  const canEdit = edits.canEdit && !edits.isBusy;
  // Місце в маршруті — за часом, на який кинули: після всіх зупинок, що раніше.
  const drop = useDropTarget((orderId, event) => {
    const box = event.currentTarget.getBoundingClientRect();
    const time = scale.from + ((event.clientX - box.left) / box.width) * (scale.to - scale.from);
    const others = row.stops.filter((s) => s.orderId !== orderId);
    const position = others.filter((s) => s.plannedArrival && toMinutes(s.plannedArrival) <= time).length + 1;
    if (row.stops.find((s) => s.orderId === orderId)?.sequence === position) return;
    edits.place(row.stops.length === 0 ? { orderId, courierId: row.courierId } : { orderId, courierId: row.courierId, position });
  }, canEdit);
  const option = drop.over ? edits.optionsOf(drop.over)?.couriers.find((c) => c.courierId === row.courierId) : undefined;
  // Зупинки поруч у часі: кожен блок щонайменше на 17 px правіше попереднього, щоб номери було видно. Точний час — у підказці.
  const lefts: string[] = [];
  for (const stop of row.stops) {
    const exact = scale.x(stop.plannedArrival ? toMinutes(stop.plannedArrival) : scale.from);
    lefts.push(lefts.length === 0 ? exact : `max(${exact}, ${lefts[lefts.length - 1]} + 17px)`);
  }
  const shiftStart = toMinutes(row.shiftStart);
  const shiftEnd = toMinutes(row.shiftEnd);

  return (
    <Group gap={0} wrap="nowrap" mt={3}>
      <Group gap={8} wrap="nowrap" w={LABEL_WIDTH} pr="sm" style={{ flexShrink: 0 }}>
        <CourierAvatar courierId={row.courierId} name={row.courierName} size={26} />
        <div style={{ minWidth: 0 }}>
          <Text size="sm" fw={550} truncate lh={1.25}>{shortName(row.courierName)}</Text>
          <Text size="xs" c="dimmed" lh={1.25}>{row.stops.length > 0 ? `${row.stops.length} зуп.` : 'без маршруту'}</Text>
        </div>
      </Group>
      <div className="timeline-row" data-over={drop.over ? true : undefined} style={{ flex: 1 }} {...drop.props}
        role="group" aria-label={`${row.courierName}: зміна ${row.shiftStart.slice(0, 5)}–${row.shiftEnd.slice(0, 5)}`}>
        <div style={{ position: 'absolute', inset: `0 auto 0 ${scale.x(shiftStart)}`, width: scale.width(shiftStart, shiftEnd), borderRadius: 6, background: 'var(--mantine-color-default-hover)' }} />
        {row.plannedStart && row.plannedEnd && (
          <div style={{ position: 'absolute', top: 18, height: 2, left: scale.x(toMinutes(row.plannedStart)), width: scale.width(toMinutes(row.plannedStart), toMinutes(row.plannedEnd)), background: color, opacity: 0.55 }} />
        )}
        {row.stops.map((stop) => <StopLanes key={stop.id} stop={stop} power={power.get(stop.orderId)} scale={scale} />)}
        {row.stops.map((stop, index) => (
          <StopBlock key={stop.id} stop={stop} left={lefts[index]} color={color} power={power.get(stop.orderId)} scale={scale} canEdit={canEdit} onFocus={onFocus} />
        ))}
        {drop.over && (
          <Text size="xs" fw={600} px={8} style={{ position: 'absolute', right: 4, top: 9, borderRadius: 4, pointerEvents: 'none', background: 'var(--mantine-color-body)', zIndex: 5 }}
            c={option && !option.fits ? 'yellow' : 'indigo'}>
            №{drop.over} → {shortName(row.courierName)}{option ? `: ${option.text}` : ''}
          </Text>
        )}
      </div>
    </Group>
  );
}

// Над рядком — коли в будинках із ліфтом немає світла (сіра штриховка), під рядком — вікна клієнтів.
// Навели на зупинку — її зони розгортаються на всю висоту, решта зникає.
function StopLanes({ stop, power, scale }: { stop: PlanStop; power?: OrderPower; scale: Scale }) {
  const hovered = useHovered();
  const isHovered = hovered === stop.orderId;
  if (hovered != null && !isHovered) return null;
  const outages = stop.needsLift ? (power?.outages ?? []).map((range) => range.split('–').map(toMinutes)) : [];
  const window = stop.windowFrom || stop.windowTo
    ? [stop.windowFrom ? toMinutes(stop.windowFrom) : scale.from, stop.windowTo ? toMinutes(stop.windowTo) : scale.to] : null;
  return (
    <>
      {outages.map(([from, to]) => (
        <div key={from} className="timeline-hatch" style={{
          position: 'absolute', left: scale.x(from), width: scale.width(from, to === 0 ? 1440 : to), top: 0, height: isHovered ? '100%' : 7, borderRadius: 3,
        }} />
      ))}
      {window && (
        <div style={{
          position: 'absolute', left: scale.x(window[0]), width: scale.width(window[0], window[1]), bottom: 0, height: isHovered ? '100%' : 3, borderRadius: 3,
          background: 'var(--mantine-color-indigo-5)', opacity: isHovered ? 0.22 : 0.45,
        }} />
      )}
    </>
  );
}

function StopBlock({ stop, left, color, power, scale, canEdit, onFocus }: {
  stop: PlanStop; left: string; color: string; power?: OrderPower; scale: Scale; canEdit: boolean; onFocus: (orderId: number) => void;
}) {
  const isHovered = useIsHovered(stop.orderId);
  if (!stop.plannedArrival) return null;
  const arrival = toMinutes(stop.plannedArrival);
  const isFinished = ['Delivered', 'Failed', 'Cancelled'].includes(stop.statusCode ?? '');
  const window = formatWindow(stop.windowFrom, stop.windowTo);
  const details = [
    `${clock(stop.plannedArrival)} · №${stop.orderId}, ${stop.customerName}`,
    stop.addressText,
    window && `вікно клієнта ${window}`,
    stop.needsLift && `потрібен ліфт, ${stop.floor} поверх${power?.outages.length ? `; без світла ${power.outages.join(', ')}` : power?.isUnknown ? '; графік світла невідомий' : ''}`,
    stop.waitMinutes > 0 && `кур'єр чекатиме ${stop.waitMinutes} хв`,
    isFinished && statusView(stop.statusCode).label,
  ].filter((line) => typeof line === 'string' && line !== '');
  return (
    <Tooltip multiline maw={320} label={details.map((line) => <div key={line as string}>{line}</div>)}>
      <button type="button" className="timeline-stop" data-hovered={isHovered || undefined}
        aria-label={`Зупинка ${stop.sequence}: ${details.join(', ')}`}
        style={{
          left, minWidth: 18, width: scale.width(arrival, arrival + stop.serviceMinutes),
          background: isFinished ? statusView(stop.statusCode).hex : color,
          // Без ліфта — пішки: жовта лінія зверху
          boxShadow: stop.needsLift && stop.noPowerWarning ? 'inset 0 3px 0 var(--mantine-color-yellow-3)' : undefined,
        }}
        onClick={() => onFocus(stop.orderId)} {...hoverProps(stop.orderId)} {...dragSource(stop.orderId, canEdit)}>
        {stop.sequence}
      </button>
    </Tooltip>
  );
}

function TimelineLegend({ canEdit }: { canEdit: boolean }) {
  const swatch = (style: React.CSSProperties, className?: string) => <span className={className} style={{ width: 22, height: 8, borderRadius: 2, display: 'inline-block', ...style }} />;
  return (
    <Group gap="sm" wrap="nowrap" mt={6} c="dimmed" fz={11} style={{ whiteSpace: 'nowrap' }}>
      <Group gap={6} wrap="nowrap">{swatch({ background: 'var(--mantine-color-default-hover)', border: '1px solid var(--mantine-color-default-border)' })} зміна кур'єра</Group>
      <Group gap={6} wrap="nowrap">{swatch({}, 'timeline-hatch')} немає світла, а ліфт потрібен</Group>
      <Group gap={6} wrap="nowrap">{swatch({ background: 'var(--mantine-color-indigo-5)', opacity: 0.5, height: 3 })} вікна клієнтів</Group>
      {canEdit && <span>· зупинки можна перетягувати</span>}
    </Group>
  );
}
