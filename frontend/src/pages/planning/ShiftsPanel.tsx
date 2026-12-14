import { Badge, Button, Group, Select, Stack, Switch, Text, Tooltip } from '@mantine/core';
import { TimeInput } from '@mantine/dates';
import { CourierAvatar } from '../../components/CourierAvatar';
import { formatKg } from '../../utils/format';
import type { ShiftsEditor } from './useShiftsEditor';

// Блок «Хто працює»: для кожного кур'єра — працює так/ні, години зміни, машина.
export function ShiftsPanel({ editor, disabled, isSaving, onSave }: {
  editor: ShiftsEditor;
  disabled: boolean;
  isSaving: boolean;
  onSave: () => void;
}) {
  const vehicleOptions = [
    { value: '', label: 'Будь-яка вільна' },
    ...editor.vehicles.map((v) => ({ value: String(v.id), label: `${v.name} (${formatKg(v.capacityKg)}, ${v.capacitySeats} бутлів)` })),
  ];
  const working = editor.rows.filter((r) => r.isWorking).length;

  return (
    <Stack gap="sm">
      <Group justify="space-between">
        <Group gap="xs">
          <Text fw={600} size="sm">Працюють {working} з {editor.rows.length}</Text>
          {editor.isDirty && (
            <Tooltip multiline w={280} label="Ви змінили, хто працює або години зміни, але ще не натиснули «Зберегти». Під час побудови маршрутів зміни збережуться самі.">
              <Badge color="yellow" tabIndex={0}>Зміни не збережено</Badge>
            </Tooltip>
          )}
        </Group>
        <Group gap="xs">
          {editor.isDirty && <Button size="compact-xs" variant="default" onClick={editor.reset}>Скасувати</Button>}
          <Button size="compact-xs" disabled={disabled || !editor.isDirty || editor.hasErrors} loading={isSaving} onClick={onSave}>Зберегти</Button>
        </Group>
      </Group>
      {editor.rows.map((row) => (
        <div key={row.courierId} style={{ borderTop: '1px solid var(--mantine-color-default-border)', paddingTop: 10 }}>
          <Group justify="space-between" wrap="nowrap">
            <Group gap={8} wrap="nowrap" style={{ opacity: row.isWorking ? 1 : 0.55 }}>
              <CourierAvatar courierId={row.courierId} name={row.courierName} size={26} />
              <div>
                <Text size="sm" fw={550}>{row.courierName}</Text>
                {row.isCustom && <Text size="xs" c="dimmed">окрема зміна на цей день</Text>}
              </div>
            </Group>
            <Switch checked={row.isWorking} disabled={disabled} aria-label={`Працює: ${row.courierName}`}
              onChange={(e) => editor.update(row.courierId, { isWorking: e.currentTarget.checked })} />
          </Group>
          {row.isWorking && (
            <Group gap={6} mt={6} wrap="nowrap" align="flex-start">
              <TimeInput size="xs" w={86} value={row.start} disabled={disabled} aria-label="Початок зміни"
                onChange={(e) => editor.update(row.courierId, { start: e.currentTarget.value })} />
              <TimeInput size="xs" w={86} value={row.end} disabled={disabled} aria-label="Кінець зміни"
                onChange={(e) => editor.update(row.courierId, { end: e.currentTarget.value })} />
              <Select size="xs" style={{ flex: 1 }} data={vehicleOptions} value={row.vehicleId ?? ''} disabled={disabled}
                allowDeselect={false} aria-label="Машина" error={editor.errors[row.courierId]}
                onChange={(value) => editor.update(row.courierId, { vehicleId: value || null })} />
            </Group>
          )}
        </div>
      ))}
      <Text size="xs" c="dimmed">Зміни зберігаються автоматично перед «Сформувати маршрути». Без машини — система видасть найбільшу вільну.</Text>
    </Stack>
  );
}
