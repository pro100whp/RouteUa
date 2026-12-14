import dayjs from 'dayjs';
import { useState } from 'react';

// Фільтр звітів: період, кур'єр, статус. Ті самі параметри йдуть і в експорт.
export interface ReportFilter {
  from: string;
  to: string;
  courierId: string | null;
  status: string | null;
}

export type Preset = 'today' | 'week' | 'month' | 'custom';

const iso = (d: dayjs.Dayjs) => d.format('YYYY-MM-DD');

// Готові періоди: сьогодні, останні 7 днів, останні 30 днів.
export function presetRange(preset: Preset): { from: string; to: string } {
  const today = dayjs();
  if (preset === 'week') return { from: iso(today.subtract(6, 'day')), to: iso(today) };
  if (preset === 'month') return { from: iso(today.subtract(29, 'day')), to: iso(today) };
  return { from: iso(today), to: iso(today) };
}

// Стан фільтра сторінки звітів (за замовчуванням — тиждень; виплати — місяць, щоб не загубити старі борги).
export function useReportFilter(initial: Preset = 'week') {
  const [preset, setPreset] = useState<Preset>(initial);
  const [filter, setFilter] = useState<ReportFilter>({ ...presetRange(initial), courierId: null, status: null });
  return { preset, setPreset, filter, setFilter };
}

// Рядок запиту для API: from=..&to=..&courierId=..&status=..
export function reportQuery(filter: ReportFilter) {
  const params = new URLSearchParams({ from: filter.from, to: filter.to });
  if (filter.courierId) params.set('courierId', filter.courierId);
  if (filter.status) params.set('status', filter.status);
  return params.toString();
}

// Число з комою: 12,5
export const num = (value: number, digits = 1) => value.toLocaleString('uk-UA', { maximumFractionDigits: digits });

// «2026-12-14» → «14.12» — підписи під графіками.
export const shortDate = (value: string) => dayjs(value).format('DD.MM');
