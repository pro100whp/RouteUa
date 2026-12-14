import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, ApiError } from '../../api/client';
import type { OrderOptions, PlanEditResult, PlanningDay } from '../../api/types';
import { notifyError, notifySuccess } from '../../utils/notify';

// Куди поставити замовлення: кур'єр (null — найкращий маршрут), місце (з 1) або в кінець; без них — найкраще місце.
export interface PlaceRequest {
  orderId: number;
  courierId?: number | null;
  position?: number;
  atEnd?: boolean;
  ignoreLight?: boolean;
  force?: boolean;
}

// Сервер відмовив через правило — показуємо наслідки і питаємо «Все одно зробити?».
export interface PlanRefusal {
  request: PlaceRequest;
  error: ApiError;
}

// Ручні зміни чернетки плану. Сервер перевіряє правила, перераховує час, км і рівномірність і повертає оновлений день.
export function usePlanEdits(date: string | null, day: PlanningDay | undefined) {
  const queryClient = useQueryClient();
  const [refusal, setRefusal] = useState<PlanRefusal | null>(null);
  const plan = day?.plan ?? null;
  const canEdit = plan?.status === 'Draft';

  // Підказки «куди можна» залежать від порядку всіх зупинок і вікон — вони в ключі запиту.
  const signature = day && plan
    ? plan.routes.map((r) => `${r.courierId}:${r.stops.map((s) => s.orderId).join(',')}`).join(';')
      + day.orders.map((o) => `${o.id}${o.windowFrom}${o.windowTo}`).join()
    : '';
  const options = useQuery({
    queryKey: ['plan-options', date, signature],
    queryFn: () => api<{ orders: OrderOptions[] }>(`/api/planning/${date}/options`),
    enabled: canEdit,
    staleTime: 60_000,
  });

  const run = useMutation({
    mutationFn: ({ path, method = 'POST', body }: { path: string; method?: string; body?: unknown; place?: PlaceRequest }) =>
      api<PlanEditResult>(`/api/planning/${date}/${path}`, { method, body: body ?? {} }),
    onSuccess: (result) => {
      queryClient.setQueryData(['planning', date], result.day);
      queryClient.invalidateQueries({ queryKey: ['orders'] });
      setRefusal(null);
      notifySuccess(result.message);
    },
    onError: (error, variables) => {
      if (error instanceof ApiError && error.canForce && variables.place) setRefusal({ request: variables.place, error });
      else notifyError(error);
    },
  });

  return {
    canEdit,
    isBusy: run.isPending,
    optionsOf: (orderId: number) => options.data?.orders.find((o) => o.orderId === orderId),
    refusal,
    closeRefusal: () => setRefusal(null),
    place: (request: PlaceRequest) => {
      const { orderId, ...body } = request;
      run.mutate({ path: `orders/${orderId}/place`, body, place: request });
    },
    placeMany: (orderIds: number[], ignoreLight: boolean) => run.mutate({ path: 'orders/place-many', body: { orderIds, ignoreLight } }),
    remove: (orderId: number) => run.mutate({ path: `orders/${orderId}/remove` }),
    unpin: (orderId: number) => run.mutate({ path: `orders/${orderId}/unpin` }),
    changeWindow: (orderId: number, from: string | null, to: string | null) =>
      run.mutate({ path: `orders/${orderId}/window`, method: 'PUT', body: { from, to } }),
    moveToDate: (orderIds: number[], newDate: string) => run.mutate({ path: 'orders/move-date', body: { orderIds, newDate } }),
    undo: () => run.mutate({ path: 'undo' }),
  };
}

export type PlanEdits = ReturnType<typeof usePlanEdits>;
