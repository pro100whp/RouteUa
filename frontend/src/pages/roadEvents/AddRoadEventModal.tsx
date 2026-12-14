import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { divIcon } from 'leaflet';
import { MapContainer, Marker, TileLayer, useMapEvents } from 'react-leaflet';
import { Button, Group, Modal, SegmentedControl, Select, Stack, Text, TextInput } from '@mantine/core';
import { useForm } from '@mantine/form';
import 'leaflet/dist/leaflet.css';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { RoadEvent, RoadEventLookups, Severity } from '../../api/types';
import { severityLabels } from './roadEventUtils';

const KyivCenter: [number, number] = [50.45, 30.52];

// Ручне додавання події: міст із довідника АБО точка на карті. Подію вводить диспетчер — вона одразу підтверджена.
export function AddRoadEventModal({ onClose }: { onClose: () => void }) {
  const lookups = useQuery({ queryKey: ['road-event-lookups'], queryFn: () => api<RoadEventLookups>('/api/road-events/lookups'), staleTime: Infinity });
  const [mode, setMode] = useState<'bridge' | 'point'>('bridge');
  const [point, setPoint] = useState<[number, number] | null>(null);

  const form = useForm({
    initialValues: {
      typeCode: '',
      keyLocationId: '',
      locationText: '',
      direction: '',
      severity: 'High' as Severity,
      endsAt: '',   // datetime-local, київський час браузера
      advice: '',
    },
    validate: {
      typeCode: (v) => (v ? null : 'Виберіть тип'),
      keyLocationId: (v) => (mode === 'bridge' && !v ? 'Виберіть міст' : null),
      locationText: (v) => (mode === 'point' && !v.trim() ? 'Опишіть місце, наприклад «вулиця Хрещатик біля Бессарабки»' : null),
      endsAt: (v) => (v && new Date(v) <= new Date() ? 'Час завершення має бути в майбутньому' : null),
    },
  });

  const save = useApiMutation(
    (values: typeof form.values) =>
      api<RoadEvent>('/api/road-events', {
        method: 'POST',
        body: {
          typeCode: values.typeCode,
          keyLocationId: mode === 'bridge' ? Number(values.keyLocationId) : null,
          latitude: mode === 'point' ? point?.[0] : null,
          longitude: mode === 'point' ? point?.[1] : null,
          locationText: values.locationText.trim() || null,
          direction: values.direction.trim() || null,
          severity: values.severity,
          endsAt: values.endsAt ? new Date(values.endsAt).toISOString() : null,
          advice: values.advice.trim() || null,
        },
      }),
    { invalidate: ['road-events', 'planning'], success: 'Подію додано і підтверджено', onSuccess: onClose },
  );

  const submit = form.onSubmit((values) => {
    if (mode === 'point' && !point) return form.setFieldError('locationText', 'Клацніть на карті, де сталася подія');
    save.mutate(values);
  });

  return (
    <Modal opened onClose={onClose} title="Нова дорожня подія" size="lg">
      <form onSubmit={submit}>
        <Stack>
          <Group grow>
            <Select label="Тип" withAsterisk data={(lookups.data?.types ?? []).map((t) => ({ value: t.code, label: t.name }))}
              {...form.getInputProps('typeCode')} />
            <Select label="Серйозність" withAsterisk allowDeselect={false}
              data={(['High', 'Medium', 'Low'] as Severity[]).map((s) => ({ value: s, label: severityLabels[s] }))}
              {...form.getInputProps('severity')} />
          </Group>

          <SegmentedControl value={mode} onChange={(v) => setMode(v as 'bridge' | 'point')}
            data={[{ value: 'bridge', label: 'Міст із довідника' }, { value: 'point', label: 'Точка на карті' }]} />

          {mode === 'bridge' ? (
            <Select label="Міст" withAsterisk searchable
              data={(lookups.data?.keyLocations ?? []).map((k) => ({ value: String(k.id), label: k.name }))}
              {...form.getInputProps('keyLocationId')} />
          ) : (
            <Stack gap={4}>
              <Text size="sm">Клацніть на карті, де сталася подія{point ? `: ${point[0].toFixed(5)}, ${point[1].toFixed(5)}` : ''}</Text>
              <div style={{ height: 260, borderRadius: 8, overflow: 'hidden' }}>
                <MapContainer center={KyivCenter} zoom={11} style={{ height: '100%' }}>
                  <TileLayer attribution='&copy; OpenStreetMap' url="https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png" />
                  <PointPicker point={point} onPick={setPoint} />
                </MapContainer>
              </div>
            </Stack>
          )}

          <TextInput label="Опис місця" withAsterisk={mode === 'point'}
            placeholder={mode === 'bridge' ? 'необов\'язково — інакше назва мосту' : 'вулиця Хрещатик біля Бессарабки'}
            {...form.getInputProps('locationText')} />
          <Group grow>
            <TextInput label="Напрямок" placeholder="на лівий берег" {...form.getInputProps('direction')} />
            <TextInput label="Діє до" type="datetime-local" description="порожньо — згасне через 2 год" {...form.getInputProps('endsAt')} />
          </Group>
          <TextInput label="Порада" placeholder="об'їзд через Дарницький міст" {...form.getInputProps('advice')} />

          <Group justify="flex-end">
            <Button variant="default" onClick={onClose}>Скасувати</Button>
            <Button type="submit" loading={save.isPending}>Додати</Button>
          </Group>
        </Stack>
      </form>
    </Modal>
  );
}

const pickIcon = divIcon({
  html: '<div style="width:18px;height:18px;border-radius:50%;background:#cf2f23;border:3px solid #fff;box-shadow:0 1px 4px #0008"></div>',
  className: '',
  iconSize: [18, 18],
  iconAnchor: [9, 9],
});

// Клік по карті ставить точку події.
function PointPicker({ point, onPick }: { point: [number, number] | null; onPick: (p: [number, number]) => void }) {
  useMapEvents({ click: (e) => onPick([e.latlng.lat, e.latlng.lng]) });
  return point ? <Marker position={point} icon={pickIcon} /> : null;
}
