import { useEffect, useMemo, useRef, useState, type ReactNode, type RefObject } from 'react';
import { useQuery } from '@tanstack/react-query';
import { latLngBounds, type DivIcon, type Marker as LeafletMarker } from 'leaflet';
import { MapContainer, Marker, Polyline, Popup, TileLayer, Tooltip, useMap } from 'react-leaflet';
import { Badge, Group, Stack, Text } from '@mantine/core';
import 'leaflet/dist/leaflet.css';
import { api } from '../../api/client';
import type { OrderListItem, OrderPower, PlanExplanation, PlanningDay, PlanRoute, PlanStop, RoadEventMarker, RouteLine } from '../../api/types';
import { courierIcon, depotIcon, glyph, liftTag, mapColors, pin, pinHtml } from '../../components/mapIcons';
import { MapLegend } from '../../components/MapLegend';
import { formatKg, formatWindow } from '../../utils/format';
import { isStopTouched, statusView } from '../../utils/statuses';
import { setHovered, useIsHovered } from './hoverStore';
import { ago, clock, courierColor } from './planningUtils';

// Маркери замовлень за номером — щоб відкрити попап по кліку в списку.
type MarkerRegistry = RefObject<Map<number, LeafletMarker>>;
// Світло за номером замовлення: «потрібен ліфт» і графік відключень будинку.
type PowerByOrder = Map<number, OrderPower>;

// Карта OpenStreetMap: склад, маршрути кольорами (лінії дорогами з OSRM, поки вантажиться — прямі),
// нумеровані зупинки (значок ліфта — потрібен ліфт; доставлені — зелені, «не вдалося» — червоні), остання позиція кур'єра,
// нерозміщені замовлення сірим, підтверджені дорожні події.
// focus.at — щоб повторний клік по тому самому замовленню знову наблизив карту.
// Наведення на маркер підсвічує зупинку в таймлайні і списку, і навпаки (hoverStore).
export function PlanningMap({ day, focus, minHeight = 420 }: { day: PlanningDay; focus: { orderId: number; at: number } | null; minHeight?: number }) {
  const markers = useRef(new Map<number, LeafletMarker>());
  const planned = new Set(day.plan?.routes.flatMap((r) => r.stops.map((s) => s.orderId)) ?? []);
  const loose = day.orders.filter((o) => !planned.has(o.id) && o.statusCode !== 'Cancelled');
  const explanations = day.plan?.explanations ?? [];
  const power: PowerByOrder = useMemo(() => new Map(day.power.map((p) => [p.orderId, p])), [day.power]);

  return (
    <div style={{ position: 'relative', height: '100%', minHeight }}>
    <MapContainer center={[day.depot.latitude, day.depot.longitude]} zoom={11}
      style={{ position: 'absolute', inset: 0, borderRadius: 10, border: '1px solid var(--mantine-color-default-border)' }}>
      <TileLayer attribution='&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>' url="https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png" />
      <KeepSize />
      <FitBounds day={day} />
      <FocusOrder focus={focus} markers={markers} />

      <Marker position={[day.depot.latitude, day.depot.longitude]} icon={depotIcon}>
        <Tooltip>Склад: {day.depot.address}</Tooltip>
      </Marker>

      {day.plan?.routes.map((route) => (
        <RouteLayer key={route.id} route={route} color={courierColor(route.courierId)} day={day} explanations={explanations} markers={markers} power={power} />
      ))}

      {loose.map((order) => (
        <OrderMarker key={order.id} orderId={order.id} position={[order.latitude, order.longitude]} icon={power.get(order.id)?.needsLift ? looseLiftIcon : looseIcon} markers={markers}>
          <LoosePopup order={order} isUnplaced={day.plan != null} explanations={explanations} power={power.get(order.id)} />
        </OrderMarker>
      ))}

      {day.roadEvents.map((event) => <RoadEventLayer key={event.id} event={event} />)}
    </MapContainer>
    <MapLegend />
    </div>
  );
}

// Маркер замовлення: попап по кліку, підсвічування при наведенні тут, у таймлайні чи списку.
function OrderMarker({ orderId, position, icon, markers, children }: {
  orderId: number; position: [number, number]; icon: DivIcon; markers: MarkerRegistry; children: ReactNode;
}) {
  const isHovered = useIsHovered(orderId);
  const [marker, setMarker] = useState<LeafletMarker | null>(null);
  useEffect(() => {
    if (!marker) return;
    markers.current.set(orderId, marker);
    marker.getElement()?.classList.toggle('is-hovered', isHovered);
    marker.setZIndexOffset(isHovered ? 2000 : 0);
  }, [marker, markers, orderId, isHovered, icon]);
  return (
    <Marker position={position} icon={icon} ref={setMarker}
      eventHandlers={{ mouseover: () => setHovered(orderId), mouseout: () => setHovered(null) }}>
      <Popup>{children}</Popup>
    </Marker>
  );
}

// Маршрут: лінія, нумеровані зупинки і остання позиція кур'єра («5 хв тому»).
function RouteLayer({ route, color, day, explanations, markers, power }: {
  route: PlanRoute; color: string; day: PlanningDay; explanations: PlanExplanation[]; markers: MarkerRegistry; power: PowerByOrder;
}) {
  const straight = useMemo<[number, number][]>(() => {
    const depot: [number, number] = [day.depot.latitude, day.depot.longitude];
    return [depot, ...route.stops.map((s): [number, number] => [s.latitude, s.longitude]), depot];
  }, [route, day.depot]);

  // Лінія дорогами залежить від порядку зупинок — він у ключі запиту.
  const line = useQuery({
    queryKey: ['route-line', route.id, route.stops.map((s) => s.id).join(',')],
    queryFn: () => api<RouteLine>(`/api/planning/routes/${route.id}/line`),
    staleTime: Infinity,
  });

  return (
    <>
      <Polyline positions={line.data?.points ?? straight} pathOptions={{ color, weight: 4, opacity: 0.75, dashArray: line.data?.isRoad ? undefined : '6 8' }} />
      {route.stops.map((stop) => (
        <OrderMarker key={stop.id} orderId={stop.orderId} position={[stop.latitude, stop.longitude]} icon={stopIcon(stop, color, power.get(stop.orderId)?.isUnknown)} markers={markers}>
          <StopPopup stop={stop} route={route} explanations={explanations.filter((e) => e.orderId === stop.orderId)} power={power.get(stop.orderId)} />
        </OrderMarker>
      ))}
      {route.lastPosition && (
        <Marker position={[route.lastPosition.latitude, route.lastPosition.longitude]} icon={courierIcon(color)} zIndexOffset={1000}>
          <Tooltip direction="top" offset={[0, -14]}>{route.courierName} · {ago(route.lastPosition.recordedAt)}{route.actualEnd ? ' · маршрут завершено' : ''}</Tooltip>
        </Marker>
      )}
    </>
  );
}

function StopPopup({ stop, route, explanations, power }: { stop: PlanStop; route: PlanRoute; explanations: PlanExplanation[]; power?: OrderPower }) {
  return (
    <Stack gap={4} miw={240}>
      <Text fw={600} size="sm">№{stop.orderId} · {stop.customerName}</Text>
      <Text size="xs">{stop.addressText}, поверх {stop.floor}</Text>
      <Text size="xs" c="dimmed">{stop.customerPhone}</Text>
      {isStopTouched(stop.statusCode) && (
        <Text size="xs" fw={600} c={statusView(stop.statusCode).color}>
          {statusView(stop.statusCode).label}{stop.actualArrival ? ` о ${clock(stop.actualArrival)}` : ''}
        </Text>
      )}
      <Group gap={4}>
        <Badge size="xs" variant="light">{route.courierName}, зупинка {stop.sequence}</Badge>
        <Badge size="xs" variant="outline">прибуття {clock(stop.plannedArrival)}</Badge>
        {stop.windowFrom && <Badge size="xs" color="indigo" variant="light">вікно {formatWindow(stop.windowFrom, stop.windowTo)}</Badge>}
      </Group>
      <Text size="xs">{formatKg(stop.weightKg)} · обслуговування {stop.serviceMinutes} хв{stop.needsLift ? ' · потрібен ліфт' : ''}</Text>
      <OutageLine power={power} />
      {stop.needsLift && stop.noPowerWarning && <Text size="xs" fw={600} c="orange">Без ліфта — кур'єр нестиме пішки на {stop.floor} поверх.</Text>}
      {!stop.needsLift && stop.noPowerWarning && <Text size="xs" c="dimmed">На час прибуття світла немає, але ліфт не потрібен.</Text>}
      {explanations.map((e) => <Text key={e.id} size="xs" c="dimmed">• {e.text}</Text>)}
    </Stack>
  );
}

function LoosePopup({ order, isUnplaced, explanations, power }: {
  order: OrderListItem; isUnplaced: boolean; explanations: PlanExplanation[]; power?: OrderPower;
}) {
  const reasons = explanations.filter((e) => e.orderId === order.id && e.kind !== 'CourierCheck');
  return (
    <Stack gap={4} miw={220}>
      <Text fw={600} size="sm">№{order.id} · {order.customerName}</Text>
      <Text size="xs">{order.street}, {order.house}{order.apartment ? `, кв. ${order.apartment}` : ''}, поверх {order.floor}</Text>
      <Text size="xs">{formatKg(order.totalWeightKg)}{order.windowFrom ? ` · вікно ${formatWindow(order.windowFrom, order.windowTo)}` : ''}{power?.needsLift ? ' · потрібен ліфт' : ''}</Text>
      <OutageLine power={power} />
      <Text size="xs" c={isUnplaced ? 'red' : 'dimmed'}>{isUnplaced ? 'Не розміщено — не потрапило в жоден маршрут' : statusView(order.statusCode).label}</Text>
      {reasons.map((e) => <Text key={e.id} size="xs" c="dimmed">• {e.text}</Text>)}
    </Stack>
  );
}

// Графік відключень будинку на дату (або що відключень немає — для «потрібен ліфт»).
function OutageLine({ power }: { power?: OrderPower }) {
  if (!power) return null;
  if (power.isUnknown) return <Text size="xs" c="orange">Графік світла невідомий{power.needsLift ? ' — правило ліфта не застосовано' : ''}.</Text>;
  if (power.outages.length === 0) return <Text size="xs" c="dimmed">Відключень світла за адресою на цю дату немає.</Text>;
  return <Text size="xs" c="orange">Без світла: {power.outages.join(', ')}</Text>;
}

function RoadEventLayer({ event }: { event: RoadEventMarker }) {
  return (
    <Marker position={[event.latitude, event.longitude]} icon={eventIcon(event)}>
      <Popup>
        <Stack gap={4} miw={220}>
          <Text fw={600} size="sm">{event.typeName}{event.severity === 'High' ? ' — проїзду немає' : ''}</Text>
          <Text size="xs">{event.locationText}</Text>
          <Text size="xs" c="dimmed">Серйозність: {severityName[event.severity]} · джерело: {event.source}</Text>
        </Stack>
      </Popup>
    </Marker>
  );
}

// Показати всі точки дня при першому відкритті та при зміні дати.
function FitBounds({ day }: { day: PlanningDay }) {
  const map = useMap();
  useEffect(() => {
    const points: [number, number][] = [[day.depot.latitude, day.depot.longitude], ...day.orders.map((o): [number, number] => [o.latitude, o.longitude])];
    if (points.length > 1) map.fitBounds(latLngBounds(points), { padding: [30, 30] });
  }, [map, day.date, day.depot, day.orders]);
  return null;
}

// Leaflet сам не помічає, що змінився розмір блоку (згорнули меню, з'явився таймлайн) — кажемо йому.
function KeepSize() {
  const map = useMap();
  useEffect(() => {
    const observer = new ResizeObserver(() => map.invalidateSize());
    observer.observe(map.getContainer());
    return () => observer.disconnect();
  }, [map]);
  return null;
}

// Клік по замовленню в списку → наблизити карту і відкрити його попап.
function FocusOrder({ focus, markers }: { focus: { orderId: number; at: number } | null; markers: MarkerRegistry }) {
  const map = useMap();
  useEffect(() => {
    const marker = focus ? markers.current.get(focus.orderId) : undefined;
    if (!marker) return;
    map.flyTo(marker.getLatLng(), Math.max(map.getZoom(), 14), { duration: 0.6 });
    marker.openPopup();
  }, [focus, markers, map]);
  return null;
}

const severityName = { Low: 'низька', Medium: 'середня', High: 'висока' };

const looseIcon = pin(pinHtml(mapColors.loose), 16);

// Нерозміщене «потрібен ліфт» — сіра точка зі значком ліфта.
const looseLiftIcon = pin(pinHtml(mapColors.loose, glyph('lift', 13)), 24);

// Колір зупинки: доставлена — зелена, «не вдалося» — червона, скасована — сіра, інакше — колір маршруту.
const stopColor = (stop: PlanStop, routeColor: string) =>
  ['Delivered', 'Failed', 'Cancelled'].includes(stop.statusCode ?? '') ? statusView(stop.statusCode).hex : routeColor;

// Кур'єр на місці — обводка кольору «на місці»; потрібен ліфт — значок на кутку.
const stopIcon = (stop: PlanStop, color: string, isLightUnknown = false) => pin(pinHtml(
  stopColor(stop, color),
  stop.sequence + (stop.needsLift ? liftTag(isLightUnknown) : ''),
  stop.statusCode === 'Arrived' || stop.statusCode === 'InDelivery' ? `border-color:${statusView('Arrived').hex}` : '',
));

const eventIcon = (event: RoadEventMarker) => pin(event.severity === 'High'
  ? pinHtml(mapColors.blocked, glyph('ban', 16)) : pinHtml(mapColors.slow, glyph('cone', 16)), 28);
