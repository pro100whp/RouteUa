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
  Manual: { label: 'Ручні правки', color: 'teal' },
};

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
