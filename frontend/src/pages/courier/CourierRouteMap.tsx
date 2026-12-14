import { useEffect, useMemo, useRef } from 'react';
import { useQuery } from '@tanstack/react-query';
import { latLngBounds } from 'leaflet';
import { MapContainer, Marker, Polyline, TileLayer, Tooltip, useMap } from 'react-leaflet';
import 'leaflet/dist/leaflet.css';
import { api } from '../../api/client';
import type { CourierRoute, RouteLine } from '../../api/types';
import { depotIcon, mapColors, pin, pinHtml } from '../../components/mapIcons';
import { statusView } from '../../utils/statuses';
import { isOpenStatus } from './offlineQueue';
import type { Position } from './useCourierLocation';

// Міні-карта маршруту: склад, зупинки по порядку (виконані — зелені/червоні), лінія дорогами і «я тут».
// Лінію дорогами дає сервер (OSRM); без інтернету — прямі відрізки між точками.
export function CourierRouteMap({ route, currentStopId, position }: { route: CourierRoute; currentStopId: number | null; position: Position | null }) {
  const depot: [number, number] = [route.depot.latitude, route.depot.longitude];
  const straight = useMemo<[number, number][]>(() => {
    const start: [number, number] = [route.depot.latitude, route.depot.longitude];
    return [start, ...route.stops.map((s): [number, number] => [s.latitude, s.longitude]), start];
  }, [route]);
  const line = useQuery({
    queryKey: ['courier-line', route.id, route.stops.map((s) => s.id).join(',')],
    queryFn: () => api<RouteLine>('/api/courier/today/line'),
    staleTime: Infinity,
    retry: false,
  });

  return (
    <MapContainer center={depot} zoom={12} style={{ height: 300, borderRadius: 10 }} zoomControl={false}>
      <TileLayer attribution='&copy; OpenStreetMap' url="https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png" />
      <FitRoute routeId={route.id} points={straight} />
      <Polyline positions={line.data?.points ?? straight} pathOptions={{ color: mapColors.me, weight: 4, opacity: 0.7, dashArray: line.data?.isRoad ? undefined : '6 8' }} />
      <Marker position={depot} icon={depotIcon}><Tooltip>Склад</Tooltip></Marker>
      {route.stops.map((stop) => (
        <Marker key={stop.id} position={[stop.latitude, stop.longitude]} icon={stopIcon(stop.sequence, isOpenStatus(stop.statusCode) ? mapColors.me : statusView(stop.statusCode).hex, stop.id === currentStopId)}>
          <Tooltip>{stop.sequence}. {stop.addressText}</Tooltip>
        </Marker>
      ))}
      {position && (
        <Marker position={[position.latitude, position.longitude]} icon={pin(pinHtml('#2b6de8', '', 'box-shadow:0 0 0 5px #2b6de855'), 18)}>
          <Tooltip>Я тут</Tooltip>
        </Marker>
      )}
    </MapContainer>
  );
}

// Показати весь маршрут при відкритті карти (один раз — оновлення даних не скидає масштаб кур'єра).
function FitRoute({ routeId, points }: { routeId: number; points: [number, number][] }) {
  const map = useMap();
  const fittedRouteId = useRef<number | null>(null);
  useEffect(() => {
    if (fittedRouteId.current === routeId || points.length < 2) return;
    fittedRouteId.current = routeId;
    map.fitBounds(latLngBounds(points), { padding: [20, 20] });
  }, [map, routeId, points]);
  return null;
}

const stopIcon = (sequence: number, color: string, isCurrent: boolean) => pin(pinHtml(color, sequence), isCurrent ? 34 : 25);
