import { useQuery } from '@tanstack/react-query';
import { api } from '../../api/client';
import type { ReportKind } from '../../api/types';
import { reportQuery, type ReportFilter } from './reportUtils';

// Звіт з API за поточним фільтром.
export function useReport<T>(kind: ReportKind, filter: ReportFilter) {
  return useQuery({ queryKey: ['reports', kind, filter], queryFn: () => api<T>(`/api/reports/${kind}?${reportQuery(filter)}`) });
}

// Чому звіт може бути порожнім — однаково для всіх вкладок.
export const emptyReportHint = 'У звіт потрапляють лише дні, коли маршрути відправлено кур\'єрам. Виберіть довший період.';
