import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { notifyError, notifySuccess, type SuccessMessage } from '../utils/notify';
import { api } from './client';
import type { Lookup, Product } from './types';

export function useApiMutation<TVariables, TResult = unknown>(
  mutationFn: (variables: TVariables) => Promise<TResult>,
  options: {
    invalidate: string[];
    success: string | ((result: TResult) => string | SuccessMessage);
    onSuccess?: (result: TResult) => void;
    onError?: (error: unknown) => boolean;
  },
) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn,
    onSuccess: (result) => {
      options.invalidate.forEach((key) => queryClient.invalidateQueries({ queryKey: [key] }));
      notifySuccess(typeof options.success === 'string' ? options.success : options.success(result));
      options.onSuccess?.(result);
    },
    onError: (error) => {
      if (!options.onError?.(error)) notifyError(error);
    },
  });
}

export const useVehicleTypes = () =>
  useQuery({ queryKey: ['vehicle-types'], queryFn: () => api<Lookup[]>('/api/vehicle-types'), staleTime: Infinity });

export const useActiveProducts = () =>
  useQuery({ queryKey: ['products', 'active'], queryFn: () => api<Product[]>('/api/products?activeOnly=true') });
