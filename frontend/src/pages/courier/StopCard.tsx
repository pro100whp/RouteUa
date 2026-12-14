import { useState } from 'react';
import { Badge, Button, Card, Group, Modal, SegmentedControl, SimpleGrid, Stack, Text, Textarea } from '@mantine/core';
import { IconBrandWaze, IconCheck, IconMapPin, IconNavigation, IconPhone, IconX } from '@tabler/icons-react';
import type { CourierStop, FailReason } from '../../api/types';
import { formatKg, formatWindow } from '../../utils/format';
import { clock } from '../planning/planningUtils';
import { NotesBlock } from './NotesBlock';
import { failReasons, isOpenStatus, type StopActionKind } from './offlineQueue';

// Підпис і колір статусу зупинки.
const stopStatus: Record<string, { label: string; color: string }> = {
  Planned: { label: 'Очікує', color: 'gray' },
  Arrived: { label: 'На місці', color: 'blue' },
  InDelivery: { label: 'На місці', color: 'blue' },   // так «На місці» записувалось до етапу 10
  Delivered: { label: 'Доставлено', color: 'green' },
  Failed: { label: 'Не вдалося', color: 'red' },
  Cancelled: { label: 'Скасовано', color: 'dark' },
};

export interface StopActionRequest {
  stop: CourierStop;
  kind: StopActionKind;
  reason?: FailReason;
  comment?: string;
}

// Картка зупинки. Розгорнута (поточна або вибрана) — усе, що треба на місці, і великі кнопки;
// згорнута — один рядок: номер, адреса, ETA, статус.
export function StopCard({ stop, expanded, isCurrent, isPending, online, onToggle, onAction }: {
  stop: CourierStop;
  expanded: boolean;
  isCurrent: boolean;
  isPending: boolean;     // статус ще не відправлено на сервер
  online: boolean;
  onToggle: () => void;
  onAction: (request: StopActionRequest) => void;
}) {
  const status = stopStatus[stop.statusCode] ?? stopStatus.Planned;
  const isOpen = isOpenStatus(stop.statusCode);

  return (
    <Card withBorder radius="md" padding="md" shadow={isCurrent ? 'md' : undefined}
      style={{ borderColor: isCurrent ? 'var(--mantine-color-blue-5)' : undefined, borderWidth: isCurrent ? 2 : 1, opacity: isOpen || expanded ? 1 : 0.7 }}>
      <Group justify="space-between" wrap="nowrap" onClick={onToggle} style={{ cursor: 'pointer' }}>
        <Group gap="sm" wrap="nowrap">
          <Badge size="xl" circle variant={isCurrent ? 'filled' : 'light'} color={isOpen ? 'blue' : status.color}>{stop.sequence}</Badge>
          <div>
            <Text fw={600} lh={1.2}>{stop.addressText}</Text>
            <Text size="sm" c="dimmed">ETA {clock(stop.plannedArrival)}{stop.windowFrom || stop.windowTo ? ` · вікно ${formatWindow(stop.windowFrom, stop.windowTo)}` : ''}</Text>
          </div>
        </Group>
        <Stack gap={4} align="flex-end">
          <Badge color={status.color} variant="light">{status.label}</Badge>
          {isPending && <Badge color="orange" variant="outline" size="sm">⏳ очікує відправки</Badge>}
        </Stack>
      </Group>

      {expanded && <StopDetails stop={stop} isOpen={isOpen} online={online} onAction={onAction} />}
    </Card>
  );
}

function StopDetails({ stop, isOpen, online, onAction }: {
  stop: CourierStop; isOpen: boolean; online: boolean; onAction: (request: StopActionRequest) => void;
}) {
  const [failOpen, setFailOpen] = useState(false);
  const place = [stop.entrance && `під'їзд ${stop.entrance}`, `поверх ${stop.floor}`, stop.apartment && `кв. ${stop.apartment}`].filter(Boolean).join(' · ');

  return (
    <Stack gap="sm" mt="md">
      <Text size="lg" fw={500}>{place}</Text>
      <Group gap={6}>
        {stop.needsLift && !stop.noPowerWarning && <Badge size="lg" color="yellow" variant="light">🛗 потрібен ліфт</Badge>}
        {stop.needsLift && stop.noPowerWarning && <Badge size="lg" color="orange">⚠ без ліфта — пішки на {stop.floor} поверх</Badge>}
        {!stop.needsLift && stop.noPowerWarning && <Badge size="lg" color="orange" variant="light">💡 без світла</Badge>}
      </Group>
      <div>
        <Text size="sm" c="dimmed">Клієнт</Text>
        <Text>{stop.customerName}</Text>
      </div>
      <div>
        <Text size="sm" c="dimmed">Що везти · {formatKg(stop.weightKg)}</Text>
        {stop.items.map((item) => <Text key={item.productName}>{item.productName} × {item.quantity}</Text>)}
      </div>
      {stop.comment && <Text size="sm">💬 {stop.comment}</Text>}
      {stop.statusReason && <Text size="sm" c="red">{stop.statusReason}</Text>}

      <SimpleGrid cols={2} spacing="xs">
        <Button size="lg" variant="light" leftSection={<IconNavigation size={20} />} component="a" target="_blank" rel="noreferrer"
          href={`https://www.google.com/maps/dir/?api=1&destination=${stop.latitude},${stop.longitude}&travelmode=driving`}>
          Їхати
        </Button>
        <Button size="lg" variant="default" leftSection={<IconBrandWaze size={20} />} component="a" target="_blank" rel="noreferrer"
          href={`https://waze.com/ul?ll=${stop.latitude},${stop.longitude}&navigate=yes`}>
          Waze
        </Button>
      </SimpleGrid>
      {stop.customerPhone && (
        <Button size="lg" variant="light" color="teal" leftSection={<IconPhone size={20} />} component="a" href={`tel:${stop.customerPhone}`}>
          Подзвонити {stop.customerPhone}
        </Button>
      )}

      {isOpen && (
        <>
          {stop.statusCode === 'Planned' && (
            <Button size="xl" variant="outline" leftSection={<IconMapPin size={22} />} onClick={() => onAction({ stop, kind: 'arrived' })}>
              На місці
            </Button>
          )}
          <SimpleGrid cols={2} spacing="xs">
            <Button size="xl" color="green" leftSection={<IconCheck size={22} />} onClick={() => onAction({ stop, kind: 'delivered' })}>
              Доставлено
            </Button>
            <Button size="xl" color="red" variant="light" leftSection={<IconX size={22} />} onClick={() => setFailOpen(true)}>
              Не вдалося
            </Button>
          </SimpleGrid>
        </>
      )}

      <NotesBlock stop={stop} online={online} />

      {failOpen && (
        <FailModal onClose={() => setFailOpen(false)} onConfirm={(reason, comment) => {
          setFailOpen(false);
          onAction({ stop, kind: 'failed', reason, comment });
        }} />
      )}
    </Stack>
  );
}

// «Не вдалося»: вибір причини (великі кнопки) і необов'язковий коментар.
function FailModal({ onClose, onConfirm }: { onClose: () => void; onConfirm: (reason: FailReason, comment?: string) => void }) {
  const [reason, setReason] = useState<FailReason>('NotHome');
  const [comment, setComment] = useState('');

  return (
    <Modal opened onClose={onClose} title="Чому не вдалося доставити?" centered>
      <Stack>
        <SegmentedControl fullWidth orientation="vertical" size="lg" value={reason} onChange={(v) => setReason(v as FailReason)} data={failReasons} />
        <Textarea label="Коментар (необов'язково)" maxLength={200} value={comment} onChange={(e) => setComment(e.currentTarget.value)} />
        <Button size="lg" color="red" onClick={() => onConfirm(reason, comment.trim() || undefined)}>Підтвердити</Button>
      </Stack>
    </Modal>
  );
}
