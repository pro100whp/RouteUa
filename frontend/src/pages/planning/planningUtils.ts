import dayjs from 'dayjs';

// Спільне для сторінки «Планування»: кольори маршрутів, назви видів пояснень, формат часу.

// Кольори маршрутів на карті й у картках (за порядком маршруту в плані).
const routeColors = ['#1c7ed6', '#f76707', '#ae3ec9', '#0ca678', '#e03131', '#66a80f', '#1098ad', '#d6336c'];
export const routeColor = (index: number) => routeColors[index % routeColors.length];

// Вид пояснення (RouteExplanations.Kind) → підпис і колір бейджа.
export const explanationKinds: Record<string, { label: string; color: string }> = {
  Summary: { label: 'Підсумок', color: 'blue' },
  Assignment: { label: 'Розподіл', color: 'gray' },
  Balance: { label: 'Рівномірність', color: 'cyan' },
  RoadEvent: { label: 'Мости й події', color: 'orange' },
  Outage: { label: 'Світло', color: 'yellow' },
  Window: { label: 'Вікна', color: 'violet' },
  Capacity: { label: 'Місткість', color: 'red' },
  Postponed: { label: 'На завтра', color: 'red' },
  Idle: { label: 'Без маршруту', color: 'gray' },
  IdleImpossible: { label: 'Без маршруту', color: 'gray' },
  CourierCheck: { label: 'Чому не підійшов', color: 'red' },
  Manual: { label: 'Ручні правки', color: 'teal' },
  Replan: { label: 'Перепланування', color: 'pink' },
};

// Колір смужки завантаження зміни: понад 100 % — кур'єр не встигає.
export const usageColor = (percent: number) => (percent > 100 ? 'red' : percent > 90 ? 'orange' : 'teal');

// «2026-12-06T11:37:00» → «11:37»
export const clock = (value: string | null) => (value ? dayjs(value).format('HH:mm') : '—');

// Тривалість між двома моментами або в хвилинах: «3 год 42 хв».
export function duration(minutes: number | null | undefined) {
  if (minutes == null) return '—';
  const hours = Math.floor(minutes / 60);
  return hours > 0 ? `${hours} год ${Math.round(minutes % 60)} хв` : `${Math.round(minutes)} хв`;
}

export const minutesBetween = (from: string | null, to: string | null) =>
  from && to ? dayjs(to).diff(dayjs(from), 'minute') : null;

// Пояснення до плану загалом починаються з номерів замовлень: «№1, №2 (вулиця …) запропоновано на завтра…».
// Так знаходимо причину для нерозміщеного замовлення (у БД воно не прив'язане до зупинки).
export function mentionsOrder(text: string, orderId: number) {
  const numbers = /^(?:⚠️ )?((?:№\d+(?:, )?)+)/.exec(text)?.[1] ?? '';
  return numbers.split(', ').includes(`№${orderId}`);
}

// Статус зупинки для диспетчера (після відправлення плану кур'єри змінюють його з телефона).
export const stopStatusLabels: Record<string, { label: string; color: string }> = {
  Arrived: { label: 'Кур\'єр на місці', color: 'blue' },
  InDelivery: { label: 'Кур\'єр на місці', color: 'blue' },
  Delivered: { label: 'Доставлено', color: 'green' },
  Failed: { label: 'Не вдалося', color: 'red' },
  Cancelled: { label: 'Скасовано', color: 'dark' },
};

// Скільки зупинок маршруту вже завершено (доставлено / не вдалося / скасовано).
export function routeProgress(stops: { statusCode: string | null }[]) {
  const delivered = stops.filter((s) => s.statusCode === 'Delivered').length;
  const failed = stops.filter((s) => s.statusCode === 'Failed').length;
  const cancelled = stops.filter((s) => s.statusCode === 'Cancelled').length;
  return { delivered, failed, done: delivered + failed + cancelled, total: stops.length };
}

// «щойно», «5 хв тому», «2 год 10 хв тому» — коли кур'єр востаннє надсилав позицію.
export function ago(utc: string) {
  const minutes = Math.max(0, dayjs().diff(dayjs(utc), 'minute'));
  if (minutes < 1) return 'щойно';
  return `${duration(minutes)} тому`;
}
