import { useSyncExternalStore } from 'react';
import { api, ApiError } from '../../api/client';
import type { CourierToday, FailReason } from '../../api/types';

// Черга статусів кур'єра. Кожна дія спершу пишеться в localStorage, потім відправляється на сервер по черзі.
// Немає зв'язку — дія лишається в черзі («очікує відправки») і піде, коли зв'язок з'явиться.
// Сервер відмовив (наприклад, зупинку вже завершено) — дію прибираємо з черги й показуємо помилку.

export type StopActionKind = 'arrived' | 'delivered' | 'failed';

export interface QueuedAction {
  id: string;
  stopId: number;
  kind: StopActionKind;
  occurredAt: string; // коли натиснули кнопку (UTC) — сервер запише саме цей час
  latitude: number | null;
  longitude: number | null;
  reason?: FailReason;
  comment?: string;
}

const STORAGE_KEY = 'routeua.courier.queue';
let queue: QueuedAction[] = read();
const listeners = new Set<() => void>();
let isFlushing = false;

function read(): QueuedAction[] {
  try {
    return JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '[]') as QueuedAction[];
  } catch {
    return [];
  }
}

function write(next: QueuedAction[]) {
  queue = next;
  localStorage.setItem(STORAGE_KEY, JSON.stringify(next));
  listeners.forEach((listener) => listener());
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

// Черга як стан React: компонент перемальовується, коли вона змінюється.
export const useQueue = () => useSyncExternalStore(subscribe, () => queue);

export function enqueue(action: Omit<QueuedAction, 'id' | 'occurredAt'>) {
  write([...queue, { ...action, id: `${Date.now()}-${Math.random()}`, occurredAt: new Date().toISOString() }]);
}

// Очистити чергу (при виході з облікового запису).
export const clearQueue = () => write([]);

// Відправити чергу по одній дії. Повертає відповідь сервера на останню успішну дію (свіжий маршрут) і помилки.
export async function flushQueue(): Promise<{ today: CourierToday | null; errors: string[] }> {
  const result = { today: null as CourierToday | null, errors: [] as string[] };
  if (isFlushing) return result;
  isFlushing = true;
  try {
    while (queue.length > 0) {
      const action = queue[0];
      try {
        result.today = await send(action);
      } catch (error) {
        // Немає зв'язку або треба знову увійти — чекаємо наступної спроби; інша помилка — дію відкидаємо.
        if (error instanceof ApiError && (error.status === 0 || error.status === 401)) break;
        result.errors.push(error instanceof ApiError ? error.message : 'Не вдалося відправити статус.');
      }
      write(queue.filter((item) => item.id !== action.id));
    }
  } finally {
    isFlushing = false;
  }
  return result;
}

function send(action: QueuedAction) {
  const body = {
    occurredAt: action.occurredAt,
    latitude: action.latitude,
    longitude: action.longitude,
    ...(action.kind === 'failed' ? { reason: action.reason, comment: action.comment } : {}),
  };
  return api<CourierToday>(`/api/courier/stops/${action.stopId}/${action.kind}`, { method: 'POST', body });
}

// Маршрут з урахуванням дій, які ще не дійшли до сервера: кур'єр одразу бачить результат своєї кнопки.
export function applyQueue(today: CourierToday, pending: QueuedAction[]): CourierToday {
  if (!today.route || pending.length === 0) return today;
  const statusByKind = { arrived: 'Arrived', delivered: 'Delivered', failed: 'Failed' } as const;
  const stops = today.route.stops.map((stop) => {
    const last = pending.filter((a) => a.stopId === stop.id).at(-1);
    if (!last) return stop;
    // «На місці» після завершення зупинки нічого не змінює (так само й на сервері).
    if (last.kind === 'arrived' && (stop.statusCode === 'Delivered' || stop.statusCode === 'Failed')) return stop;
    return { ...stop, statusCode: statusByKind[last.kind], statusReason: last.kind === 'failed' ? reasonText(last) : null };
  });
  return { ...today, route: { ...today.route, stops } };
}

export const failReasons: { value: FailReason; label: string }[] = [
  { value: 'NotHome', label: 'Немає вдома' },
  { value: 'Refused', label: 'Відмова' },
  { value: 'NoAccess', label: 'Немає доступу' },
  { value: 'Other', label: 'Інше' },
];

const reasonText = (action: QueuedAction) =>
  `Не вдалося: ${failReasons.find((r) => r.value === action.reason)?.label.toLowerCase() ?? ''}${action.comment ? ` — ${action.comment}` : ''}`;

// Зупинка ще не завершена: очікує або кур'єр на місці (InDelivery — так «На місці» записувалось до етапу 10).
export const isOpenStatus = (status: string) => status === 'Planned' || status === 'Arrived' || status === 'InDelivery';
