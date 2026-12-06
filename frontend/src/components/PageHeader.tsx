import type { ReactNode } from 'react';
import { Group, Title } from '@mantine/core';

// Заголовок сторінки з кнопками дій праворуч.
export function PageHeader({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <Group justify="space-between" mb="md">
      <Title order={2}>{title}</Title>
      <Group>{children}</Group>
    </Group>
  );
}
