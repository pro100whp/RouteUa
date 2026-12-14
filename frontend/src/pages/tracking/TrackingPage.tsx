import { useParams } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Card, Center, Group, Skeleton, Stack, Stepper, Text, Title } from '@mantine/core';
import { IconAlertTriangle, IconBan, IconCheck, IconPackage, IconPhone, IconTruck, IconUser } from '@tabler/icons-react';
import { api, errorText } from '../../api/client';
import type { Tracking } from '../../api/types';
import { Logo } from '../../components/Logo';
import { formatDate, formatTime, plural } from '../../utils/format';

// Публічна сторінка для клієнта: /t/{токен}, без входу. Час прибуття — великим, далі кроки доставки. Оновлюється раз на хвилину.
export function TrackingPage() {
  const { token } = useParams();
  const tracking = useQuery({
    queryKey: ['track', token],
    queryFn: () => api<Tracking>(`/api/track/${token}`),
    refetchInterval: 60_000,
    retry: false,
  });
  return (
    <Center mih="100dvh" p="md" bg="var(--app-bg)">
      <Stack w="100%" maw={440} gap="md">
        {tracking.isLoading && <Skeleton height={360} radius="lg" aria-label="Завантаження" />}
        {tracking.isError && <Alert color="red" icon={<IconAlertTriangle size={18} />}>{errorText(tracking.error)}</Alert>}
        {tracking.data && <TrackingCard t={tracking.data} />}
        <Group justify="center" opacity={0.7}><Logo /></Group>
      </Stack>
    </Center>
  );
}

// Номер поточного кроку: 0 — прийнято, 1 — у маршруті, 2 — кур'єр на місці, 4 — усе виконано.
const steps: Record<string, number> = { New: 0, Planned: 1, Arrived: 2, InDelivery: 2, Delivered: 4 };

function TrackingCard({ t }: { t: Tracking }) {
  const isStopped = t.statusCode === 'Failed' || t.statusCode === 'Cancelled';
  return (
    <Card padding="lg">
      <Text size="sm" c="dimmed">{t.businessName} · замовлення <span className="mono">№{t.orderId}</span></Text>
      <Headline t={t} />

      {!isStopped && (
        <Stepper active={steps[t.statusCode] ?? 0} orientation="vertical" size="sm" mt="lg" iconSize={34} color={t.statusCode === 'Delivered' ? 'green' : undefined}>
          <Stepper.Step icon={<IconPackage size={18} />} label="Замовлення прийнято" description={`Доставка ${formatDate(t.deliveryDate)}`} />
          <Stepper.Step icon={<IconTruck size={18} />} label="У маршруті кур'єра" description={t.courierName ? `Кур'єр — ${t.courierName}` : 'Призначимо кур\'єра перед виїздом'} />
          <Stepper.Step icon={<IconUser size={18} />} label="Кур'єр біля вас" />
          <Stepper.Step icon={<IconCheck size={18} />} label="Доставлено" description={t.deliveredAt ? `о ${t.deliveredAt.slice(11, 16)}` : undefined} />
        </Stepper>
      )}

      {t.businessPhone && (
        <Button mt="lg" fullWidth size="md" variant="light" leftSection={<IconPhone size={18} />} component="a" href={`tel:${t.businessPhone}`}>
          Подзвонити: {t.businessPhone}
        </Button>
      )}
    </Card>
  );
}

// Головне, що хоче знати клієнт: коли приїде (або що сталося).
function Headline({ t }: { t: Tracking }) {
  if (t.statusCode === 'Delivered') return <Title order={1} mt={4}>Доставлено. Дякуємо!</Title>;
  if (t.statusCode === 'Cancelled') return <Title order={2} mt={4}><IconBan size={22} style={{ verticalAlign: -3 }} /> Замовлення скасовано</Title>;
  if (t.statusCode === 'Failed') {
    return (
      <>
        <Title order={2} mt={4}>Доставити не вдалося</Title>
        <Text mt={4}>{t.nextAttemptDate ? `Привеземо ще раз ${formatDate(t.nextAttemptDate)}.` : "З вами зв'яжеться диспетчер."}</Text>
      </>
    );
  }
  if (t.statusCode === 'Arrived' || t.statusCode === 'InDelivery') return <Title order={1} mt={4}>Кур'єр уже на місці</Title>;
  if (t.etaFrom && t.etaTo) {
    return (
      <>
        <Text mt="sm">Кур'єр буде приблизно</Text>
        <Text fz={40} fw={700} lh={1.15} className="num">{formatTime(t.etaFrom)}–{formatTime(t.etaTo)}</Text>
        {t.stopsBefore != null && (
          <Text c="dimmed">
            {t.stopsBefore === 0 ? "Ви — наступні, кур'єр прямує до вас." : `Перед вами ще ${t.stopsBefore} ${plural(t.stopsBefore, 'адреса', 'адреси', 'адрес')}.`}
          </Text>
        )}
      </>
    );
  }
  return (
    <>
      <Title order={2} mt={4}>Доставимо {formatDate(t.deliveryDate)}</Title>
      <Text c="dimmed" mt={4}>Точний час з'явиться тут, коли складемо маршрути.</Text>
    </>
  );
}
