import { useParams } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Alert, Badge, Card, Center, Loader, Stack, Text, Title } from '@mantine/core';
import { api, errorText } from '../../api/client';
import type { Tracking } from '../../api/types';
import { formatDate, formatTime } from '../../utils/format';

const statusColors: Record<string, string> = {
  New: 'gray', Planned: 'blue', InDelivery: 'cyan', Arrived: 'teal', Delivered: 'green', Failed: 'red', Cancelled: 'gray',
};

// Публічна сторінка для клієнта: /t/{токен}, без входу. Оновлюється раз на хвилину.
export function TrackingPage() {
  const { token } = useParams();
  const tracking = useQuery({
    queryKey: ['track', token],
    queryFn: () => api<Tracking>(`/api/track/${token}`),
    refetchInterval: 60_000,
    retry: false,
  });
  const t = tracking.data;

  return (
    <Center mih="100vh" p="md" bg="gray.0">
      <Card withBorder shadow="sm" radius="md" padding="lg" w="100%" maw={420}>
        {tracking.isLoading && <Center><Loader /></Center>}
        {tracking.isError && <Alert color="red">{errorText(tracking.error)}</Alert>}
        {t && (
          <Stack gap="sm">
            <Text c="dimmed" size="sm">{t.businessName}</Text>
            <Title order={3}>Замовлення №{t.orderId}</Title>
            <Text>Дата доставки: <b>{formatDate(t.deliveryDate)}</b></Text>
            <Badge size="lg" color={statusColors[t.statusCode] ?? 'gray'} variant="light">{t.statusName}</Badge>

            {t.courierName && t.statusCode !== 'Delivered' && <Text>Кур'єр: <b>{t.courierName}</b></Text>}
            {t.etaFrom && t.etaTo && (
              <Text size="lg">Орієнтовне прибуття: <b>{formatTime(t.etaFrom)}–{formatTime(t.etaTo)}</b></Text>
            )}
            {t.stopsBefore != null && t.etaFrom && (
              <Text c="dimmed">
                {t.stopsBefore === 0 ? "Ви — наступні, кур'єр прямує до вас." : `Кур'єр за ${t.stopsBefore} ${stopsWord(t.stopsBefore)} від вас.`}
              </Text>
            )}
            {t.statusCode === 'Delivered' && t.deliveredAt && <Text>Доставлено о {t.deliveredAt.slice(11, 16)}. Дякуємо!</Text>}
            {t.statusCode === 'Failed' && (
              <Text>
                Доставити не вдалося.{' '}
                {t.nextAttemptDate ? `Повторна спроба — ${formatDate(t.nextAttemptDate)}.` : "З вами зв'яжеться диспетчер."}
              </Text>
            )}
            {t.businessPhone && <Text size="sm" c="dimmed">Питання: {t.businessPhone}</Text>}
          </Stack>
        )}
      </Card>
    </Center>
  );
}

// 1 зупинку, 2–4 зупинки, 5+ зупинок
function stopsWord(n: number) {
  const last = n % 10, lastTwo = n % 100;
  if (last === 1 && lastTwo !== 11) return 'зупинку';
  if (last >= 2 && last <= 4 && (lastTwo < 12 || lastTwo > 14)) return 'зупинки';
  return 'зупинок';
}
