import type { ReactNode } from 'react';
import { Center, Loader, Table, Text } from '@mantine/core';
import { ErrorAlert } from './ErrorAlert';

// Стан таблиці: завантаження / помилка / порожньо / дані. Щоб не повторювати ці перевірки на кожній сторінці.
export function DataState({ isLoading, error, isEmpty, emptyText = 'Нічого не знайдено', children }: {
  isLoading: boolean;
  error: unknown;
  isEmpty: boolean;
  emptyText?: string;
  children: ReactNode;
}) {
  if (isLoading) {
    return (
      <Center p="xl">
        <Loader />
      </Center>
    );
  }
  if (error) return <ErrorAlert error={error} />;
  if (isEmpty) {
    return (
      <Text c="dimmed" ta="center" p="xl">
        {emptyText}
      </Text>
    );
  }
  return <>{children}</>;
}

// Таблиця з типовими налаштуваннями (рядки підсвічуються при наведенні, горизонтальна прокрутка на вузьких екранах).
export function DataTable({ children }: { children: ReactNode }) {
  return (
    <Table.ScrollContainer minWidth={700}>
      <Table striped highlightOnHover verticalSpacing="xs">
        {children}
      </Table>
    </Table.ScrollContainer>
  );
}
