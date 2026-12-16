import type { ReactNode } from 'react';
import { Paper, Skeleton, Stack, Table } from '@mantine/core';
import { EmptyState } from './EmptyState';
import { ErrorAlert } from './ErrorAlert';

export function DataState({ isLoading, error, isEmpty, emptyText = 'Нічого не знайдено', emptyHint, emptyAction, children }: {
  isLoading: boolean;
  error: unknown;
  isEmpty: boolean;
  emptyText?: string;
  emptyHint?: ReactNode;
  emptyAction?: ReactNode;
  children: ReactNode;
}) {
  if (isLoading) return <LoadingRows />;
  if (error) return <ErrorAlert error={error} />;
  if (isEmpty) return <Paper withBorder><EmptyState title={emptyText} text={emptyHint}>{emptyAction}</EmptyState></Paper>;
  return <>{children}</>;
}

export function LoadingRows({ rows = 6 }: { rows?: number }) {
  return (
    <Paper withBorder p="md" aria-busy="true" aria-label="Завантаження">
      <Stack gap="md">
        {Array.from({ length: rows }, (_, index) => <Skeleton key={index} height={18} width={`${95 - (index % 3) * 12}%`} />)}
      </Stack>
    </Paper>
  );
}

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
