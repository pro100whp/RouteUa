import { useState } from 'react';
import { Button, Group, Modal, SegmentedControl, Stack, Text, Textarea } from '@mantine/core';
import { IconCheck, IconMapPin, IconNavigation, IconX } from '@tabler/icons-react';
import type { CourierStop, FailReason } from '../../api/types';
import { failReasons, type StopActionKind } from './offlineQueue';

export interface StopActionRequest {
  stop: CourierStop;
  kind: StopActionKind;
  reason?: FailReason;
  comment?: string;
}

// Дії зупинки — закріплені внизу екрана, під великим пальцем.
// Ще їде: головні «Їхати» і «На місці»; уже на місці: головна «Доставлено».
export function StopActions({ stop, onAction }: { stop: CourierStop; onAction: (request: StopActionRequest) => void }) {
  const [failOpen, setFailOpen] = useState(false);
  const isDriving = stop.statusCode === 'Planned';
  return (
    <div className="thumb-bar">
      <Stack gap={8} maw={600} mx="auto">
        <Text size="xs" c="dimmed" truncate>Зупинка {stop.sequence} · {stop.addressText}</Text>
        {isDriving && (
          <Group gap={8} grow>
            <Button size="lg" leftSection={<IconNavigation size={20} />} component="a" target="_blank" rel="noreferrer"
              href={`https://www.google.com/maps/dir/?api=1&destination=${stop.latitude},${stop.longitude}&travelmode=driving`}>
              Їхати
            </Button>
            <Button size="lg" variant="light" leftSection={<IconMapPin size={20} />} onClick={() => onAction({ stop, kind: 'arrived' })}>На місці</Button>
          </Group>
        )}
        <Group gap={8} grow>
          <Button px="xs" size={isDriving ? 'md' : 'xl'} color="green" variant={isDriving ? 'light' : 'filled'} leftSection={<IconCheck size={20} />}
            onClick={() => onAction({ stop, kind: 'delivered' })}>
            Доставлено
          </Button>
          <Button px="xs" size={isDriving ? 'md' : 'xl'} color="red" variant="light" leftSection={<IconX size={20} />} onClick={() => setFailOpen(true)}>Не вдалося</Button>
        </Group>
      </Stack>
      {failOpen && (
        <FailModal onClose={() => setFailOpen(false)} onConfirm={(reason, comment) => {
          setFailOpen(false);
          onAction({ stop, kind: 'failed', reason, comment });
        }} />
      )}
    </div>
  );
}

// «Не вдалося»: вибір причини (великі кнопки) і необов'язковий коментар.
function FailModal({ onClose, onConfirm }: { onClose: () => void; onConfirm: (reason: FailReason, comment?: string) => void }) {
  const [reason, setReason] = useState<FailReason>('NotHome');
  const [comment, setComment] = useState('');

  return (
    <Modal opened onClose={onClose} title="Чому не вдалося доставити?">
      <Stack>
        <SegmentedControl fullWidth orientation="vertical" size="lg" value={reason} onChange={(v) => setReason(v as FailReason)} data={failReasons} />
        <Textarea label="Коментар (необов'язково)" size="md" maxLength={200} value={comment} onChange={(e) => setComment(e.currentTarget.value)} />
        <Button size="lg" color="red" onClick={() => onConfirm(reason, comment.trim() || undefined)}>Підтвердити</Button>
      </Stack>
    </Modal>
  );
}
