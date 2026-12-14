import { Badge, Button, Card, Group, Select, Switch, Table, Text, Tooltip } from '@mantine/core';
import { TimeInput } from '@mantine/dates';
import { formatDate, formatKg } from '../../utils/format';
import type { ShiftsEditor } from './useShiftsEditor';

// Блок «Хто працює»: для кожного кур'єра — працює так/ні, години зміни, машина.
export function ShiftsPanel({ editor, date, disabled, isSaving, onSave }: {
  editor: ShiftsEditor;
  date: string;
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
    <Card withBorder padding="sm">
      <Group justify="space-between" mb="xs">
        <Group gap="xs">
          <Text fw={600}>Хто працює {formatDate(date)}</Text>
          <Badge variant="light">{working} з {editor.rows.length}</Badge>
          {editor.isDirty && (
            <Tooltip multiline w={280} label="Ви змінили, хто працює або години зміни, але ще не натиснули «Зберегти». Під час побудови маршрутів зміни збережуться самі.">
              <Badge color="orange" variant="light" tt="none" tabIndex={0}>Зміни не збережено</Badge>
            </Tooltip>
          )}
        </Group>
        <Group gap="xs">
          {editor.isDirty && <Button size="xs" variant="default" onClick={editor.reset}>Скасувати зміни</Button>}
          <Button size="xs" disabled={disabled || !editor.isDirty || editor.hasErrors} loading={isSaving} onClick={onSave}>Зберегти</Button>
        </Group>
      </Group>
      <Table verticalSpacing={4} fz="sm">
        <Table.Tbody>
          {editor.rows.map((row) => (
            <Table.Tr key={row.courierId}>
              <Table.Td w={70}>
                <Switch checked={row.isWorking} disabled={disabled} aria-label="Працює"
                  onChange={(e) => editor.update(row.courierId, { isWorking: e.currentTarget.checked })} />
              </Table.Td>
              <Table.Td>
                <Text size="sm" c={row.isWorking ? undefined : 'dimmed'}>{row.courierName}</Text>
                {row.isCustom && <Text size="xs" c="dimmed">окрема зміна на цей день</Text>}
              </Table.Td>
              <Table.Td w={110}>
                <TimeInput size="xs" value={row.start} disabled={disabled || !row.isWorking} aria-label="З"
                  onChange={(e) => editor.update(row.courierId, { start: e.currentTarget.value })} />
              </Table.Td>
              <Table.Td w={110}>
                <TimeInput size="xs" value={row.end} disabled={disabled || !row.isWorking} aria-label="До"
                  onChange={(e) => editor.update(row.courierId, { end: e.currentTarget.value })} />
              </Table.Td>
              <Table.Td w={280}>
                <Select size="xs" data={vehicleOptions} value={row.vehicleId ?? ''} disabled={disabled || !row.isWorking}
                  allowDeselect={false} aria-label="Машина" error={editor.errors[row.courierId]}
                  onChange={(value) => editor.update(row.courierId, { vehicleId: value || null })} />
              </Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
      <Text size="xs" c="dimmed" mt={4}>Зміни зберігаються автоматично перед «Сформувати маршрути». Без машини — алгоритм видасть найбільшу вільну.</Text>
    </Card>
  );
}
