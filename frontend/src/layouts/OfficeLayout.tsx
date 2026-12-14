import { NavLink as RouterNavLink, Outlet, useLocation } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { AppShell, Badge, Burger, Group, NavLink, Title } from '@mantine/core';
import { api } from '../api/client';
import { useDisclosure } from '@mantine/hooks';
import { ErrorBoundary } from '../components/ErrorBoundary';
import { useAuth } from '../auth/AuthContext';
import { menuItems } from './menu';
import { UserMenu } from './UserMenu';

// Layout диспетчера, власника і адміна платформи: шапка + бокове меню (пункти залежать від ролі) + сторінка.
export function OfficeLayout() {
  const { user } = useAuth();
  const location = useLocation();
  const [isMenuOpen, { toggle, close }] = useDisclosure();

  const visibleItems = menuItems.filter((item) => user && item.roles.includes(user.role));
  // Скільки дорожніх подій чекають модерації — оновлюємо щохвилини (фонове читання Telegram додає нові).
  const newEvents = useQuery({
    queryKey: ['road-events-count'],
    queryFn: () => api<number>('/api/road-events/new-count'),
    enabled: visibleItems.some((item) => item.showNewEventsCount),
    refetchInterval: 60_000,
  });

  // Активний пункт — найдовший шлях, з якого починається поточна адреса (щоб /orders/import не підсвічував /orders).
  const activePath = visibleItems
    .map((item) => item.path)
    .filter((path) => (path === '/' ? location.pathname === '/' : location.pathname.startsWith(path)))
    .sort((a, b) => b.length - a.length)[0];

  return (
    <AppShell header={{ height: 60 }} navbar={{ width: 240, breakpoint: 'sm', collapsed: { mobile: !isMenuOpen } }} padding="md">
      <AppShell.Header>
        <Group h="100%" px="md" justify="space-between">
          <Group>
            <Burger opened={isMenuOpen} onClick={toggle} hiddenFrom="sm" size="sm" />
            <Title order={3}>RouteUA</Title>
          </Group>
          <UserMenu />
        </Group>
      </AppShell.Header>

      <AppShell.Navbar p="sm">
        {visibleItems.map((item) => (
          <NavLink
            key={item.path}
            component={RouterNavLink}
            to={item.path}
            label={item.label}
            leftSection={item.icon}
            rightSection={item.showNewEventsCount && (newEvents.data ?? 0) > 0
              ? <Badge size="sm" color="red" circle={(newEvents.data ?? 0) < 10}>{newEvents.data}</Badge>
              : null}
            active={item.path === activePath}
            onClick={close}
          />
        ))}
      </AppShell.Navbar>

      <AppShell.Main>
        <ErrorBoundary key={location.pathname}><Outlet /></ErrorBoundary>
      </AppShell.Main>
    </AppShell>
  );
}
