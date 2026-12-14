import type { ReactNode } from 'react';
import { Paper, Skeleton, Stack, Table } from '@mantine/core';
import { EmptyState } from './EmptyState';
import { ErrorAlert } from './ErrorAlert';

// Стан сторінки: завантаження / помилка / порожньо / дані. Щоб не повторювати ці перевірки на кожній сторінці.
export function DataState({ isLoading, error, isEmpty, emptyText = 'Нічого не знайдено', emptyHint, emptyAction, children }: {
  isLoading: boolean;
  error: unknown;
  isEmpty: boolean;
  emptyText?: string;        // що порожньо
  emptyHint?: ReactNode;     // чому і що зробити
  emptyAction?: ReactNode;   // кнопка дії
  children: ReactNode;
}) {
  if (isLoading) return <LoadingRows />;
  if (error) return <ErrorAlert error={error} />;
  if (isEmpty) return <Paper withBorder><EmptyState title={emptyText} text={emptyHint}>{emptyAction}</EmptyState></Paper>;
  return <>{children}</>;
}

// Скелетон списку: сторінка не «стрибає», коли прийдуть дані.
export function LoadingRows({ rows = 6 }: { rows?: number }) {
  return (
    <Paper withBorder p="md" aria-busy="true" aria-label="Завантаження">
      <Stack gap="md">
        {Array.from({ length: rows }, (_, index) => <Skeleton key={index} height={18} width={`${95 - (index % 3) * 12}%`} />)}
      </Stack>
    </Paper>
  );
}

// Щільна таблиця в рамці: заголовок липкий (прокручується лише таблиця), на вузьких екранах — горизонтальна прокрутка.
export function DataTable({ children, minWidth = 700 }: { children: ReactNode; minWidth?: number }) {
  return (
    <Paper withBorder style={{ overflow: 'hidden' }}>
      <Table.ScrollContainer minWidth={minWidth} maxHeight="calc(100dvh - 190px)" type="native">
        <Table highlightOnHover stickyHeader className="data-table" horizontalSpacing="md">
          {children}
        </Table>
      </Table.ScrollContainer>
    </Paper>
  );
}
