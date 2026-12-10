import type { CourierToday } from '../../api/types';
import { todayIso } from '../../utils/format';

// Маршрут на день, збережений у телефоні: застосунок відкривається з ним навіть без інтернету.
// Вчорашній маршрут не показуємо.
const STORAGE_KEY = 'routeua.courier.today';

export function loadCachedToday(): CourierToday | undefined {
  try {
    const cached = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? 'null') as CourierToday | null;
    return cached && cached.date === todayIso() ? cached : undefined;
  } catch {
    return undefined;
  }
}

export const saveCachedToday = (today: CourierToday) => localStorage.setItem(STORAGE_KEY, JSON.stringify(today));
