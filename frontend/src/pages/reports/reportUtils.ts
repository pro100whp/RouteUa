import dayjs from 'dayjs';
import { useState } from 'react';
import { todayIso } from '../../utils/format';

export interface ReportFilter {
  from: string;
  to: string;
  courierId: string | null;
  status: string | null;
}

export type Preset = 'today' | 'week' | 'month' | 'custom';

const iso = (d: dayjs.Dayjs) => d.format('YYYY-MM-DD');

export function presetRange(preset: Preset): { from: string; to: string } {
  const today = dayjs(todayIso());
  if (preset === 'week') return { from: iso(today.subtract(6, 'day')), to: iso(today) };
  if (preset === 'month') return { from: iso(today.subtract(29, 'day')), to: iso(today) };
  return { from: iso(today), to: iso(today) };
}

export function useReportFilter(initial: Preset = 'week') {
  const [preset, setPreset] = useState<Preset>(initial);
  const [filter, setFilter] = useState<ReportFilter>({ ...presetRange(initial), courierId: null, status: null });
  return { preset, setPreset, filter, setFilter };
}

export function reportQuery(filter: ReportFilter) {
  const params = new URLSearchParams({ from: filter.from, to: filter.to });
  if (filter.courierId) params.set('courierId', filter.courierId);
  if (filter.status) params.set('status', filter.status);
  return params.toString();
}

export const shortDate = (value: string) => dayjs(value).format('DD.MM');
