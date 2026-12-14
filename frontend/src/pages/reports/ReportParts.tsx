import type { ReactNode } from 'react';
import { Card, SimpleGrid, Text, Title } from '@mantine/core';

// Спільні частини вкладок звіту.

// Головний висновок вкладки одним-двома реченнями.
export const Conclusion = ({ children }: { children: ReactNode }) => <Text size="lg" fw={500}>{children}</Text>;

export const StatRow = ({ children }: { children: ReactNode }) => <SimpleGrid cols={{ base: 1, xs: 2, md: 4 }}>{children}</SimpleGrid>;

export function ChartCard({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Card withBorder>
      <Title order={5} mb="sm">{title}</Title>
      {children}
    </Card>
  );
}
