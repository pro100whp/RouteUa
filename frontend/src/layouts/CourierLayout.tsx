import { Outlet } from 'react-router';
import { AppShell, Group, Text } from '@mantine/core';
import { UserMenu } from './UserMenu';

// Мобільний layout кур'єра: вузька шапка й сторінка на всю ширину. Повноцінний PWA — етап 7.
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
        <Outlet />
      </AppShell.Main>
    </AppShell>
  );
}
