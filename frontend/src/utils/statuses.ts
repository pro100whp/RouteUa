// Статуси замовлення: одна назва й один колір усюди — у таблицях, на карті, в застосунку кур'єра, на сторінці клієнта.
// Коди — з довідника OrderStatuses (schema.sql). hex — для маркерів карти (там немає кольорів Mantine).
export interface StatusView { label: string; color: string; hex: string }

export const orderStatuses: Record<string, StatusView> = {
  New: { label: 'Нове', color: 'blue', hex: '#1c7ed6' },
  Planned: { label: 'Заплановано', color: 'violet', hex: '#7048e8' },
  Arrived: { label: 'Кур\'єр на місці', color: 'cyan', hex: '#0c8599' },
  InDelivery: { label: 'Кур\'єр на місці', color: 'cyan', hex: '#0c8599' },   // так «на місці» записувалось до етапу 10
  Delivered: { label: 'Доставлено', color: 'green', hex: '#2f9e44' },
  Failed: { label: 'Не вдалося', color: 'red', hex: '#e03131' },
  Cancelled: { label: 'Скасовано', color: 'gray', hex: '#868e96' },
};

export const statusView = (code: string | null | undefined): StatusView =>
  orderStatuses[code ?? ''] ?? { label: code ?? '—', color: 'gray', hex: '#868e96' };

// Для фільтрів «Статус»: без дубля «на місці».
export const statusOptions = Object.entries(orderStatuses).filter(([code]) => code !== 'InDelivery').map(([value, s]) => ({ value, label: s.label }));

// Чи кур'єр уже щось зробив із зупинкою (для неї показуємо статус; «Заплановано» на зупинці плану — зайве).
export const isStopTouched = (code: string | null) => !!code && code !== 'New' && code !== 'Planned';
