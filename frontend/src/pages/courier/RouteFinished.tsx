import { Card, SimpleGrid, Stack, Text, ThemeIcon, Title } from '@mantine/core';
import { IconFlag } from '@tabler/icons-react';
import type { CourierRoute } from '../../api/types';
import { formatMoney } from '../../utils/format';
import { duration } from '../planning/planningUtils';

// Екран «Маршрут завершено»: км, час, доставки, сума виплати.
// Якщо останні статуси ще в черзі (немає інтернету) — підсумок порахує сервер, коли вони дійдуть.
export function RouteFinished({ route, delivered, failed, hasPending }: {
  route: CourierRoute; delivered: number; failed: number; hasPending: boolean;
}) {
  const payout = route.payout;
  return (
    <Card withBorder radius="md" padding="lg">
      <Stack align="center" gap="xs">
        <ThemeIcon size={64} radius="xl" color="green"><IconFlag size={36} /></ThemeIcon>
        <Title order={2}>Маршрут завершено</Title>
        {payout ? (
          <>
            <SimpleGrid cols={2} w="100%" mt="sm">
              <Stat label="Кілометри" value={`${payout.km} км`} />
              <Stat label="Час" value={duration(Math.round(payout.hours * 60))} />
              <Stat label="Доставлено" value={String(payout.deliveries)} />
              <Stat label="Не вдалося" value={String(payout.failed)} />
            </SimpleGrid>
            <Text c="dimmed" mt="sm">Нараховано</Text>
            <Text fz={36} fw={700} c="green">{formatMoney(payout.amount)}</Text>
          </>
        ) : (
          <>
            <Text>Доставлено: {delivered} · не вдалося: {failed}</Text>
            <Text c="dimmed" ta="center" size="sm">
              {hasPending
                ? 'Статуси ще не відправлено — підсумок і сума виплати з\'являться, коли буде інтернет.'
                : 'Рахуємо виплату…'}
            </Text>
          </>
        )}
      </Stack>
    </Card>
  );
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <Card withBorder padding="sm" radius="sm">
      <Text size="xs" c="dimmed">{label}</Text>
      <Text fw={600} size="lg">{value}</Text>
    </Card>
  );
}
