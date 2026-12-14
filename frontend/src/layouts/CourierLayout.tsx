import { Outlet } from 'react-router';
import { AppShell, Group } from '@mantine/core';
import { ErrorBoundary } from '../components/ErrorBoundary';
import { Logo } from '../components/Logo';
import { UserMenu } from './UserMenu';

// Мобільний layout кур'єра (PWA): вузька шапка і сторінка на всю ширину телефона. Тема — як у телефоні (змінюється в меню).
export function CourierLayout() {
  return (
    <AppShell header={{ height: 52 }} padding="sm">
      <AppShell.Header>
        <Group h="100%" px="sm" justify="space-between" maw={600} mx="auto">
          <Logo suffix="Кур'єр" />
          <UserMenu compact />
        </Group>
      </AppShell.Header>
      <AppShell.Main className="app-main">
        <div style={{ maxWidth: 600, margin: '0 auto' }}><ErrorBoundary><Outlet /></ErrorBoundary></div>
      </AppShell.Main>
    </AppShell>
  );
}
