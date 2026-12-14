import type { ReactNode } from 'react';
import { Center, Loader, Table } from '@mantine/core';
import { EmptyState } from './EmptyState';
import { ErrorAlert } from './ErrorAlert';

// Стан таблиці: завантаження / помилка / порожньо / дані. Щоб не повторювати ці перевірки на кожній сторінці.
export function DataState({ isLoading, error, isEmpty, emptyText = 'Нічого не знайдено', emptyHint, emptyAction, children }: {
  isLoading: boolean;
  error: unknown;
  isEmpty: boolean;
  emptyText?: string;        // що порожньо
  emptyHint?: ReactNode;     // чому і що зробити
  emptyAction?: ReactNode;   // кнопка дії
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
  if (isEmpty) return <EmptyState title={emptyText} text={emptyHint}>{emptyAction}</EmptyState>;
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
