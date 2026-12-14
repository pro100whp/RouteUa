import type { ReactNode } from 'react';
import { Card, Group, Text } from '@mantine/core';
import { Hint } from './Hint';

// Плитка з одним головним числом: підпис, значення, коротке пояснення під ним.
export function StatCard({ label, value, note, hint, color }: { label: string; value: ReactNode; note?: ReactNode; hint?: string; color?: string }) {
  return (
    <Card withBorder padding="md">
      <Group gap={4} wrap="nowrap">
        <Text size="sm" c="dimmed">{label}</Text>
        {hint && <Hint text={hint} label={label} />}
      </Group>
      <Text fw={700} fz={26} lh={1.3} c={color} className="num">{value}</Text>
      {note && <Text size="xs" c="dimmed" component="div">{note}</Text>}
    </Card>
  );
}
