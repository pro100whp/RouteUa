import dayjs from 'dayjs';

// Сусідні кольори перевірено на розрізнення при дальтонізмі.
const courierColors = ['#2b6de8', '#e8650a', '#0891b2', '#d6336c', '#a37b00', '#8b5cf6', '#4f9a10', '#c026d3'];
export const courierColor = (courierId: number) => courierColors[(courierId - 1) % courierColors.length];

export function shortName(name: string) {
  const [first, last] = name.split(' ');
  return last ? `${first} ${last[0]}.` : first;
}

export const explanationKinds: Record<string, { label: string; color: string }> = {
  Summary: { label: 'Підсумок', color: 'blue' },
  Assignment: { label: 'Розподіл', color: 'gray' },
  Balance: { label: 'Рівномірність', color: 'indigo' },
  RoadEvent: { label: 'Мости й події', color: 'orange' },
  Outage: { label: 'Світло', color: 'yellow' },
  Window: { label: 'Вікна', color: 'indigo' },
  Capacity: { label: 'Місткість', color: 'red' },
  Postponed: { label: 'На завтра', color: 'red' },
  CourierCheck: { label: 'Чому не підійшов', color: 'red' },
  Idle: { label: 'Без маршруту', color: 'gray' },
  IdleImpossible: { label: 'Без маршруту', color: 'gray' },
  Manual: { label: 'Ручні зміни', color: 'teal' },
  Replan: { label: 'Перепланування', color: 'indigo' },
};

export const usageColor = (percent: number) => (percent > 100 ? 'red' : percent > 90 ? 'orange' : 'teal');

export const clock = (value: string | null) => (value ? dayjs(value).format('HH:mm') : '—');

export function duration(minutes: number | null | undefined) {
  if (minutes == null) return '—';
  const hours = Math.floor(minutes / 60);
  return hours > 0 ? `${hours} год ${Math.round(minutes % 60)} хв` : `${Math.round(minutes)} хв`;
}

export const minutesBetween = (from: string | null, to: string | null) =>
  from && to ? dayjs(to).diff(dayjs(from), 'minute') : null;

export function routeProgress(stops: { statusCode: string | null }[]) {
  const delivered = stops.filter((s) => s.statusCode === 'Delivered').length;
  const failed = stops.filter((s) => s.statusCode === 'Failed').length;
  const cancelled = stops.filter((s) => s.statusCode === 'Cancelled').length;
  return { delivered, failed, done: delivered + failed + cancelled, total: stops.length };
}

export function ago(utc: string) {
  const minutes = Math.max(0, dayjs().diff(dayjs(utc), 'minute'));
  if (minutes < 1) return 'щойно';
  return `${duration(minutes)} тому`;
}
