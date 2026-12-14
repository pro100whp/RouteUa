import dayjs from 'dayjs';

// Форматування значень для таблиць і форм (українські формати).

export const formatMoney = (value: number) => `${value.toLocaleString('uk-UA', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} ₴`;

export const formatKg = (value: number) => `${value.toLocaleString('uk-UA', { maximumFractionDigits: 1 })} кг`;

// «09:00:00» → «09:00»
export const formatTime = (value: string | null) => (value ? value.slice(0, 5) : '');

// Вікно доставки «09:00–12:00», «з 09:00», «до 12:00» або порожньо.
export function formatWindow(from: string | null, to: string | null) {
  if (from && to) return `${formatTime(from)}–${formatTime(to)}`;
  if (from) return `з ${formatTime(from)}`;
  if (to) return `до ${formatTime(to)}`;
  return '';
}

export const formatDate = (value: string) => dayjs(value).format('DD.MM.YYYY');

export const formatDateTime = (value: string) => dayjs(value).format('DD.MM.YYYY HH:mm');

// Сьогоднішня дата у форматі API (YYYY-MM-DD) — за часом браузера (у Києві).
export const todayIso = () => dayjs().format('YYYY-MM-DD');

// Порожній рядок з форми → null для API.
export const emptyToNull = (value: string | null | undefined) => (value && value.trim() ? value.trim() : null);

// Українська множина: plural(2, 'замовлення', 'замовлення', 'замовлень') → форма для «2».
export function plural(count: number, one: string, few: string, many: string) {
  const tens = count % 100;
  const units = count % 10;
  if (tens >= 11 && tens <= 14) return many;
  return units === 1 ? one : units >= 2 && units <= 4 ? few : many;
}
