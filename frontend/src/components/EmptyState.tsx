import type { ReactNode } from 'react';
import { Stack, Text, ThemeIcon } from '@mantine/core';
import { IconInbox } from '@tabler/icons-react';

// Порожньо: що саме, чому і що зробити далі (кнопка або посилання — children).
export function EmptyState({ title, text, icon, children }: { title: string; text?: ReactNode; icon?: ReactNode; children?: ReactNode }) {
  return (
    <Stack align="center" gap={6} py="xl" px="md">
      <ThemeIcon size={44} radius="xl" variant="light" color="gray">{icon ?? <IconInbox size={24} />}</ThemeIcon>
      <Text fw={600} ta="center">{title}</Text>
      {text && <Text size="sm" c="dimmed" ta="center" maw={480} component="div">{text}</Text>}
      {children}
    </Stack>
  );
}
