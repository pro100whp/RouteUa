export interface StatusView { label: string; color: string; hex: string }

export const orderStatuses: Record<string, StatusView> = {
  New: { label: 'Нове', color: 'gray', hex: '#6b7380' },
  Planned: { label: 'Заплановано', color: 'indigo', hex: '#4a62e8' },
  Arrived: { label: 'Кур\'єр на місці', color: 'cyan', hex: '#0c8599' },
  InDelivery: { label: 'Кур\'єр на місці', color: 'cyan', hex: '#0c8599' },   // старе значення «на місці»
  Delivered: { label: 'Доставлено', color: 'green', hex: '#15803d' },
  Failed: { label: 'Не вдалося', color: 'red', hex: '#cf2f23' },
  Cancelled: { label: 'Скасовано', color: 'gray', hex: '#98a0ad' },
};

export const statusView = (code: string | null | undefined): StatusView =>
  orderStatuses[code ?? ''] ?? { label: code ?? '—', color: 'gray', hex: '#98a0ad' };

export const statusOptions = Object.entries(orderStatuses).filter(([code]) => code !== 'InDelivery').map(([value, s]) => ({ value, label: s.label }));

export const isStopTouched = (code: string | null) => !!code && code !== 'New' && code !== 'Planned';
