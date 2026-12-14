import { Badge, Button, Card, Group, SimpleGrid, Stack, Text } from '@mantine/core';
import { IconBrandWaze, IconClockPause, IconElevator, IconMessage, IconPhone, IconStairs } from '@tabler/icons-react';
import type { CourierStop } from '../../api/types';
import { formatKg, formatWindow } from '../../utils/format';
import { isStopTouched, statusView } from '../../utils/statuses';
import { clock } from '../planning/planningUtils';
import { NotesBlock } from './NotesBlock';
import { isOpenStatus } from './offlineQueue';

// Картка зупинки. Розгорнута (поточна або вибрана) — усе, що треба на місці; кнопки дій — унизу екрана (StopActions).
// Згорнута — один рядок: номер, адреса, час, статус.
export function StopCard({ stop, expanded, isCurrent, isPending, online, onToggle }: {
  stop: CourierStop;
  expanded: boolean;
  isCurrent: boolean;
  isPending: boolean;     // статус ще не відправлено на сервер
  online: boolean;
  onToggle: () => void;
}) {
  const status = statusView(stop.statusCode);
  const isOpen = isOpenStatus(stop.statusCode);
  const window = formatWindow(stop.windowFrom, stop.windowTo);

  return (
    <Card padding={expanded ? 'md' : 'sm'}
      style={{ borderColor: isCurrent ? 'var(--mantine-primary-color-filled)' : undefined, borderWidth: isCurrent ? 2 : 1, opacity: isOpen || expanded ? 1 : 0.7 }}>
      <Group justify="space-between" wrap="nowrap" align="flex-start" onClick={onToggle} style={{ cursor: 'pointer' }} role="button" tabIndex={0}
        aria-expanded={expanded} onKeyDown={(e) => e.key === 'Enter' && onToggle()}>
        <Group gap="sm" wrap="nowrap" align="flex-start">
          <Badge size="xl" circle variant={isCurrent ? 'filled' : 'light'} color={isOpen ? 'indigo' : status.color}>{stop.sequence}</Badge>
          <div>
            <Text fw={650} lh={1.25} fz={expanded ? 20 : 16}>{stop.addressText}</Text>
            <Text size="sm" c="dimmed">близько {clock(stop.plannedArrival)}{window && ` · клієнт чекає ${window}`}</Text>
          </div>
        </Group>
        <Stack gap={4} align="flex-end" style={{ flexShrink: 0 }}>
          {isStopTouched(stop.statusCode) && <Badge color={status.color}>{status.label}</Badge>}
          {isPending && <Badge color="yellow" variant="outline" size="sm" leftSection={<IconClockPause size={12} />}>чекає інтернету</Badge>}
        </Stack>
      </Group>
      {expanded && <StopDetails stop={stop} online={online} />}
    </Card>
  );
}

function StopDetails({ stop, online }: { stop: CourierStop; online: boolean }) {
  const place = [
    { label: "Під'їзд", value: stop.entrance }, { label: 'Поверх', value: String(stop.floor) }, { label: 'Квартира', value: stop.apartment },
  ].filter((p) => p.value);

  return (
    <Stack gap="md" mt="md">
      <Group gap="xl">
        {place.map((p) => (
          <div key={p.label}>
            <Text size="sm" c="dimmed">{p.label}</Text>
            <Text fz={28} fw={700} lh={1.1} className="num">{p.value}</Text>
          </div>
        ))}
      </Group>
      {stop.needsLift && !stop.noPowerWarning && <Badge size="lg" color="yellow" leftSection={<IconElevator size={15} />}>Важке — піднімайте ліфтом</Badge>}
      {stop.needsLift && stop.noPowerWarning && <Badge size="lg" color="yellow" variant="filled" leftSection={<IconStairs size={15} />}>Ліфт без світла — пішки на {stop.floor} поверх</Badge>}
      {!stop.needsLift && stop.noPowerWarning && <Badge size="lg" color="yellow">У будинку немає світла</Badge>}

      <div>
        <Text size="sm" c="dimmed">Що везти · {formatKg(stop.weightKg)}</Text>
        {stop.items.map((item) => <Text key={item.productName} fw={500}>{item.productName} × {item.quantity}</Text>)}
      </div>
      <div>
        <Text size="sm" c="dimmed">Клієнт</Text>
        <Text fw={500}>{stop.customerName}</Text>
        {stop.comment && <Group gap={6} wrap="nowrap" align="flex-start" mt={4}><IconMessage size={16} style={{ marginTop: 3, flexShrink: 0 }} /><Text size="sm">{stop.comment}</Text></Group>}
      </div>
      {stop.statusReason && <Text size="sm" c="red">{stop.statusReason}</Text>}

      <SimpleGrid cols={stop.customerPhone ? 2 : 1} spacing="xs">
        {stop.customerPhone && (
          <Button size="md" px="xs" variant="default" leftSection={<IconPhone size={18} />} component="a" href={`tel:${stop.customerPhone}`} aria-label={`Подзвонити ${stop.customerPhone}`}>
            Подзвонити
          </Button>
        )}
        <Button size="md" px="xs" variant="default" aria-label="Відкрити у Waze" leftSection={<IconBrandWaze size={18} />} component="a" target="_blank" rel="noreferrer"
          href={`https://waze.com/ul?ll=${stop.latitude},${stop.longitude}&navigate=yes`}>
          Waze
        </Button>
      </SimpleGrid>
      <NotesBlock stop={stop} online={online} />
    </Stack>
  );
}
