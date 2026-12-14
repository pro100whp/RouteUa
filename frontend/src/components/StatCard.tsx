import type { ReactNode } from 'react';
import { Card, Group, Text } from '@mantine/core';
import { Hint } from './Hint';

// Плитка з одним головним числом: підпис, значення, коротке пояснення під ним.
export function StatCard({ label, value, note, hint, color, icon }: {
  label: string; value: ReactNode; note?: ReactNode; hint?: string; color?: string; icon?: ReactNode;
}) {
  return (
    <Card padding="sm" px="md">
      <Group gap={6} wrap="nowrap">
        {icon && <Text span c={color ?? 'dimmed'} lh={0}>{icon}</Text>}
        <Text size="sm" c="dimmed">{label}</Text>
        {hint && <Hint text={hint} label={label} />}
      </Group>
      <Text fw={650} fz={26} lh={1.3} c={color} className="num">{value}</Text>
      {note && <Text size="xs" c="dimmed" component="div">{note}</Text>}
    </Card>
  );
}
