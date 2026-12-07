import { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../../api/client';
import type { CourierShift, Vehicle } from '../../api/types';

// Рядок блоку «Хто працює»: години — «HH:mm», машина — id рядком для Select (null — будь-яка вільна).
export interface ShiftRow {
  courierId: number;
  courierName: string;
  isWorking: boolean;
  start: string;
  end: string;
  vehicleId: string | null;
  isCustom: boolean;
}

const toRow = (s: CourierShift): ShiftRow => ({
  courierId: s.courierId,
  courierName: s.courierName,
  isWorking: s.isWorking,
  start: s.startTime.slice(0, 5),
  end: s.endTime.slice(0, 5),
  vehicleId: s.vehicleId ? String(s.vehicleId) : null,
  isCustom: s.isCustom,
});

// Помилки за кур'єром: години «з» < «до» і одна машина не може бути у двох кур'єрів одночасно.
// Сервер перевіряє те саме — тут лише щоб показати помилку одразу.
export function shiftErrors(rows: ShiftRow[], vehicles: Vehicle[]): Record<number, string> {
  const errors: Record<number, string> = {};
  const working = rows.filter((r) => r.isWorking);
  for (const row of working) {
    if (!row.start || !row.end || row.start >= row.end) errors[row.courierId] = 'Початок зміни має бути раніше за кінець';
  }
  for (const a of working) {
    for (const b of working) {
      const overlaps = a.start < b.end && b.start < a.end;
      if (a.courierId < b.courierId && a.vehicleId && a.vehicleId === b.vehicleId && overlaps) {
        const name = vehicles.find((v) => String(v.id) === a.vehicleId)?.name ?? 'Машина';
        errors[b.courierId] = `«${name}» у цей час уже в ${a.courierName}`;
      }
    }
  }
  return errors;
}

// Стан блоку: зміни з сервера + незбережені правки (для поточної дати). save() — зберегти перед «Сформувати».
export function useShiftsEditor(date: string | null) {
  const queryClient = useQueryClient();
  const shifts = useQuery({ queryKey: ['shifts', date], queryFn: () => api<CourierShift[]>(`/api/planning/${date}/shifts`), enabled: !!date });
  const vehicles = useQuery({ queryKey: ['vehicles'], queryFn: () => api<Vehicle[]>('/api/vehicles') });
  const [edited, setEdited] = useState<{ date: string | null; rows: ShiftRow[] } | null>(null);

  const isDirty = edited != null && edited.date === date;
  const rows = isDirty ? edited.rows : (shifts.data ?? []).map(toRow);
  const activeVehicles = (vehicles.data ?? []).filter((v) => v.isActive);
  const errors = shiftErrors(rows, activeVehicles);

  const update = (courierId: number, change: Partial<ShiftRow>) =>
    setEdited({ date, rows: rows.map((r) => (r.courierId === courierId ? { ...r, ...change } : r)) });

  const save = async () => {
    const body = rows.map((r) => ({ courierId: r.courierId, isWorking: r.isWorking, startTime: r.start, endTime: r.end, vehicleId: r.vehicleId ? Number(r.vehicleId) : null }));
    const saved = await api<CourierShift[]>(`/api/planning/${date}/shifts`, { method: 'PUT', body });
    queryClient.setQueryData(['shifts', date], saved);
    setEdited(null);
  };

  return {
    rows, vehicles: activeVehicles, errors, isDirty, isLoading: shifts.isLoading,
    hasErrors: Object.keys(errors).length > 0,
    update, save, reset: () => setEdited(null),
  };
}

export type ShiftsEditor = ReturnType<typeof useShiftsEditor>;
