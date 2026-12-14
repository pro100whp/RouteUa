import { Outlet } from 'react-router';
import { AppShell, Group, Text } from '@mantine/core';
import { ErrorBoundary } from '../components/ErrorBoundary';
import { UserMenu } from './UserMenu';

// Мобільний layout кур'єра (PWA): вузька шапка з кнопкою «Вийти» і сторінка на всю ширину телефона.
export function CourierLayout() {
  return (
    <AppShell header={{ height: 52 }} padding="sm">
      <AppShell.Header>
        <Group h="100%" px="sm" justify="space-between">
          <Text fw={700}>RouteUA · Кур'єр</Text>
          <UserMenu compact />
        </Group>
      </AppShell.Header>
      <AppShell.Main maw={600} mx="auto">
        <ErrorBoundary><Outlet /></ErrorBoundary>
      </AppShell.Main>
    </AppShell>
  );
}
