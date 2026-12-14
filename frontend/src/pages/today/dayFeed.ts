import type { PlanRoute } from '../../api/types';
import { plural } from '../../utils/format';
import { statusView } from '../../utils/statuses';

export interface FeedEvent {
  key: string;
  at: string;               // київський час, «2026-12-14T11:37:00»
  courierId: number;
  courierName: string;
  color: string;            // колір статусу (Mantine)
  title: string;
  text: string;
  orderId: number | null;   // клік — показати на карті
}

// Стрічка дня з фактичних часів маршрутів: виїзд, прибуття, доставлено / не вдалося, завершення. Найновіші — зверху.
export function dayFeed(routes: PlanRoute[]): FeedEvent[] {
  return routes.flatMap((route) => {
    const base = { courierId: route.courierId, courierName: route.courierName };
    const events: FeedEvent[] = route.stops
      .filter((stop) => stop.actualArrival)
      .map((stop) => ({
        ...base, key: `stop-${stop.id}`, at: stop.actualArrival!, orderId: stop.orderId,
        color: statusView(stop.statusCode).color, title: statusView(stop.statusCode).label, text: `№${stop.orderId} · ${stop.addressText}`,
      }));
    if (route.actualStart) {
      events.push({ ...base, key: `start-${route.id}`, at: route.actualStart, orderId: null, color: 'indigo', title: 'Почав маршрут',
        text: `${route.stops.length} ${plural(route.stops.length, 'зупинка', 'зупинки', 'зупинок')}, ${route.vehicleName}` });
    }
    if (route.actualEnd) {
      events.push({ ...base, key: `end-${route.id}`, at: route.actualEnd, orderId: null, color: 'green', title: 'Завершив маршрут', text: 'Усі зупинки пройдено' });
    }
    return events;
  }).sort((a, b) => b.at.localeCompare(a.at));
}
