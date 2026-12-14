import { Group, Text } from '@mantine/core';

// Знак RouteUA: маршрут між двома точками.
export function Logo({ withText = true, suffix }: { withText?: boolean; suffix?: string }) {
  return (
    <Group gap={8} wrap="nowrap">
      <svg width="26" height="26" viewBox="0 0 26 26" role="img" aria-label="RouteUA">
        <rect width="26" height="26" rx="7" fill="var(--mantine-color-indigo-6)" />
        <path d="M8 18.5h7.2a3.2 3.2 0 0 0 0-6.4h-4.4a3 3 0 0 1 0-6H18" fill="none" stroke="#fff" strokeWidth="2" strokeLinecap="round" />
        <circle cx="7.6" cy="18.5" r="2.4" fill="#fff" />
        <circle cx="18.4" cy="6.1" r="2.4" fill="var(--mantine-color-yellow-3)" />
      </svg>
      {withText && <Text fw={700} fz="md" lts="-0.01em">RouteUA{suffix && <Text span c="dimmed" fw={500}> {suffix}</Text>}</Text>}
    </Group>
  );
}
