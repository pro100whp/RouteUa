import { useEffect, useMemo, useRef, type RefObject } from 'react';
import { useQuery } from '@tanstack/react-query';
import { divIcon, latLngBounds, type Marker as LeafletMarker } from 'leaflet';
import { MapContainer, Marker, Polyline, Popup, TileLayer, Tooltip, useMap } from 'react-leaflet';
import { Badge, Group, Stack, Text } from '@mantine/core';
import 'leaflet/dist/leaflet.css';
import { api } from '../../api/client';
import type { OrderListItem, PlanExplanation, PlanningDay, PlanRoute, PlanStop, RoadEventMarker, RouteLine } from '../../api/types';
import { formatKg, formatWindow } from '../../utils/format';
import { clock, mentionsOrder, routeColor } from './planningUtils';

// Маркери замовлень за номером — щоб відкрити попап по кліку в списку.
type MarkerRegistry = RefObject<Map<number, LeafletMarker>>;

// Карта OpenStreetMap: склад, маршрути кольорами (лінії дорогами з OSRM, поки вантажиться — прямі),
// нумеровані зупинки (⚠️ — ліфт без світла), нерозміщені замовлення сірим, підтверджені дорожні події.
// focus.at — щоб повторний клік по тому самому замовленню знову наблизив карту.
export function PlanningMap({ day, focus }: { day: PlanningDay; focus: { orderId: number; at: number } | null }) {
  const markers = useRef(new Map<number, LeafletMarker>());
  const planned = new Set(day.plan?.routes.flatMap((r) => r.stops.map((s) => s.orderId)) ?? []);
  const loose = day.orders.filter((o) => !planned.has(o.id) && o.statusCode !== 'Cancelled');
  const explanations = day.plan?.explanations ?? [];

  return (
    <MapContainer center={[day.depot.latitude, day.depot.longitude]} zoom={11} style={{ height: '100%', minHeight: 560, borderRadius: 8 }}>
      <TileLayer attribution='&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>' url="https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png" />
      <FitBounds day={day} />
      <FocusOrder focus={focus} markers={markers} />

      <Marker position={[day.depot.latitude, day.depot.longitude]} icon={depotIcon}>
        <Tooltip>Склад: {day.depot.address}</Tooltip>
      </Marker>

      {day.plan?.routes.map((route, index) => (
        <RouteLayer key={route.id} route={route} color={routeColor(index)} day={day} explanations={explanations} markers={markers} />
      ))}

      {loose.map((order) => (
        <Marker key={order.id} position={[order.latitude, order.longitude]} icon={looseIcon}
          ref={(m) => { if (m) markers.current.set(order.id, m); }}>
          <Popup><LoosePopup order={order} isUnplaced={day.plan != null} explanations={explanations} /></Popup>
        </Marker>
      ))}

      {day.roadEvents.map((event) => <RoadEventLayer key={event.id} event={event} />)}
    </MapContainer>
  );
}

// Маршрут: лінія і нумеровані зупинки.
function RouteLayer({ route, color, day, explanations, markers }: {
  route: PlanRoute; color: string; day: PlanningDay; explanations: PlanExplanation[]; markers: MarkerRegistry;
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
        <Marker key={stop.id} position={[stop.latitude, stop.longitude]} icon={stopIcon(stop, color)}
          ref={(m) => { if (m) markers.current.set(stop.orderId, m); }}>
          <Popup>
            <StopPopup stop={stop} route={route} explanations={explanations.filter((e) => e.orderId === stop.orderId)} />
          </Popup>
        </Marker>
      ))}
    </>
  );
}

function StopPopup({ stop, route, explanations }: { stop: PlanStop; route: PlanRoute; explanations: PlanExplanation[] }) {
  return (
    <Stack gap={4} miw={240}>
      <Text fw={600} size="sm">№{stop.orderId} · {stop.customerName}</Text>
      <Text size="xs">{stop.addressText}, поверх {stop.floor}</Text>
      <Text size="xs" c="dimmed">{stop.customerPhone}</Text>
      <Group gap={4}>
        <Badge size="xs" variant="light">{route.courierName}, зупинка {stop.sequence}</Badge>
        <Badge size="xs" variant="outline">ETA {clock(stop.plannedArrival)}</Badge>
        {stop.windowFrom && <Badge size="xs" color="violet" variant="light">вікно {formatWindow(stop.windowFrom, stop.windowTo)}</Badge>}
      </Group>
      <Text size="xs">{formatKg(stop.weightKg)} · обслуговування {stop.serviceMinutes} хв{stop.needsLift ? ' · потрібен ліфт' : ''}</Text>
      {stop.noPowerWarning && <Text size="xs" c="red">⚠️ На час прибуття за графіком немає світла — підйом пішки.</Text>}
      {explanations.map((e) => <Text key={e.id} size="xs" c="dimmed">• {e.text}</Text>)}
    </Stack>
  );
}

function LoosePopup({ order, isUnplaced, explanations }: { order: OrderListItem; isUnplaced: boolean; explanations: PlanExplanation[] }) {
  const reasons = explanations.filter((e) => e.routeStopId == null && mentionsOrder(e.text, order.id));
  return (
    <Stack gap={4} miw={220}>
      <Text fw={600} size="sm">№{order.id} · {order.customerName}</Text>
      <Text size="xs">{order.street}, {order.house}{order.apartment ? `, кв. ${order.apartment}` : ''}, поверх {order.floor}</Text>
      <Text size="xs">{formatKg(order.totalWeightKg)}{order.windowFrom ? ` · вікно ${formatWindow(order.windowFrom, order.windowTo)}` : ''}</Text>
      <Text size="xs" c={isUnplaced ? 'red' : 'dimmed'}>{isUnplaced ? 'Не розміщено в плані' : order.statusName}</Text>
      {reasons.map((e) => <Text key={e.id} size="xs" c="dimmed">• {e.text}</Text>)}
    </Stack>
  );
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

// Іконки — HTML (divIcon): стандартні картинки маркерів Leaflet не потрібні.
const pin = (html: string, size = 26) => divIcon({ html, className: '', iconSize: [size, size], iconAnchor: [size / 2, size / 2], popupAnchor: [0, -size / 2] });

const depotIcon = pin('<div style="width:30px;height:30px;border-radius:6px;background:#212529;color:#fff;display:flex;align-items:center;justify-content:center;font-size:16px;box-shadow:0 1px 4px #0006">🏭</div>', 30);

const looseIcon = pin('<div style="width:14px;height:14px;border-radius:50%;background:#adb5bd;border:2px solid #fff;box-shadow:0 1px 3px #0006"></div>', 14);

const stopIcon = (stop: PlanStop, color: string) => pin(
  `<div style="position:relative;width:26px;height:26px;border-radius:50%;background:${color};color:#fff;border:2px solid #fff;` +
  `display:flex;align-items:center;justify-content:center;font:600 12px sans-serif;box-shadow:0 1px 4px #0006">${stop.sequence}` +
  (stop.noPowerWarning ? '<span style="position:absolute;top:-10px;right:-10px;font-size:14px">⚠️</span>' : '') + '</div>');

const eventIcon = (event: RoadEventMarker) => pin(
  `<div style="width:28px;height:28px;border-radius:50%;background:${event.severity === 'High' ? '#e03131' : '#f59f00'};` +
  `display:flex;align-items:center;justify-content:center;font-size:15px;border:2px solid #fff;box-shadow:0 1px 4px #0006">` +
  `${event.severity === 'High' ? '⛔' : '🚧'}</div>`, 28);
