import dayjs from 'dayjs';

export const formatMoney = (value: number) => `${value.toLocaleString('uk-UA', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} ₴`;

export const formatKg = (value: number) => `${value.toLocaleString('uk-UA', { maximumFractionDigits: 1 })} кг`;

export const num = (value: number, digits = 1) => value.toLocaleString('uk-UA', { maximumFractionDigits: digits });

export const formatTime = (value: string | null) => (value ? value.slice(0, 5) : '');

export function formatWindow(from: string | null, to: string | null) {
  if (from && to) return `${formatTime(from)}–${formatTime(to)}`;
  if (from) return `з ${formatTime(from)}`;
  if (to) return `до ${formatTime(to)}`;
  return '';
}

export const formatDate = (value: string) => dayjs(value).format('DD.MM.YYYY');

export const formatDateTime = (value: string) => dayjs(value).format('DD.MM.YYYY HH:mm');

// Поточний київський час «2026-12-14 11:37» — як на сервері, навіть якщо комп'ютер в іншому часовому поясі.
export const kyivNow = () => new Date().toLocaleString('sv-SE', { timeZone: 'Europe/Kyiv' }).slice(0, 16);

export const todayIso = () => kyivNow().slice(0, 10);

export const emptyToNull = (value: string | null | undefined) => (value && value.trim() ? value.trim() : null);

export function plural(count: number, one: string, few: string, many: string) {
  const tens = count % 100;
  const units = count % 10;
  if (tens >= 11 && tens <= 14) return many;
  return units === 1 ? one : units >= 2 && units <= 4 ? few : many;
}
