import { Link, useLocation } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { ActionIcon, Badge, Box, Group, Indicator, NavLink, ScrollArea, Stack, Text, Tooltip } from '@mantine/core';
import { IconLayoutSidebarLeftCollapse, IconLayoutSidebarLeftExpand } from '@tabler/icons-react';
import { api } from '../api/client';
import type { AttentionOrder } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { Logo } from '../components/Logo';
import { menuGroups, menuItems, type MenuItem } from './menu';

// Бокове меню офісу: групи пунктів (за роллю) з лічильниками. Згорнуте — лише іконки з підказками.
export function Sidebar({ collapsed, onToggle, onNavigate }: { collapsed: boolean; onToggle: () => void; onNavigate: () => void }) {
  const { user } = useAuth();
  const { pathname } = useLocation();
  const isVisible = (item: MenuItem) => !!user && item.roles.includes(user.role);
  const groups = menuGroups.map((group) => ({ ...group, items: group.items.filter(isVisible) })).filter((group) => group.items.length > 0);
  const counters = useCounters(menuItems.filter(isVisible));

  // Активний пункт — найдовший шлях, з якого починається поточна адреса (щоб /orders/import не підсвічував /orders).
  const activePath = menuItems
    .map((item) => item.path)
    .filter((path) => (path === '/' ? pathname === '/' : pathname.startsWith(path)))
    .sort((a, b) => b.length - a.length)[0];

  return (
    <Stack h="100%" gap={0}>
      <Group h={52} px={collapsed ? 0 : 'md'} justify={collapsed ? 'center' : 'flex-start'} style={{ flexShrink: 0 }}>
        <Logo withText={!collapsed} />
      </Group>
      <ScrollArea style={{ flex: 1 }} px="xs" type="never">
        {groups.map((group) => (
          <Box key={group.title} component="nav" aria-label={group.title} mb="sm">
            {!collapsed && <Text size="xs" c="dimmed" px={10} mb={2} mt={4}>{group.title}</Text>}
            {group.items.map((item) => (
              <SidebarLink key={item.path} item={item} collapsed={collapsed} isActive={item.path === activePath}
                count={item.counter ? counters[item.counter] : 0} onClick={onNavigate} />
            ))}
          </Box>
        ))}
      </ScrollArea>
      <Group p="xs" justify={collapsed ? 'center' : 'flex-end'} visibleFrom="sm">
        <Tooltip label={collapsed ? 'Розгорнути меню' : 'Згорнути меню до іконок'} position="right">
          <ActionIcon variant="subtle" color="gray" onClick={onToggle} aria-label={collapsed ? 'Розгорнути меню' : 'Згорнути меню'} aria-expanded={!collapsed}>
            {collapsed ? <IconLayoutSidebarLeftExpand size={18} /> : <IconLayoutSidebarLeftCollapse size={18} />}
          </ActionIcon>
        </Tooltip>
      </Group>
    </Stack>
  );
}

function SidebarLink({ item, collapsed, isActive, count, onClick }: {
  item: MenuItem; collapsed: boolean; isActive: boolean; count: number; onClick: () => void;
}) {
  return (
    <Tooltip label={item.label} position="right" disabled={!collapsed}>
      <NavLink component={Link} to={item.path} active={isActive} onClick={onClick} className="nav-link" py={6} px={10}
        aria-label={collapsed ? item.label : undefined} aria-current={isActive ? 'page' : undefined}
        label={collapsed ? null : item.label}
        leftSection={<Indicator disabled={!collapsed || count === 0} size={8} color="red" offset={2}>{item.icon}</Indicator>}
        rightSection={!collapsed && count > 0 ? <Badge size="sm" color="red" variant="filled" radius="xl">{count}</Badge> : null}
        styles={collapsed ? { root: { justifyContent: 'center' }, section: { marginInlineEnd: 0 }, body: { display: 'none' } } : undefined} />
    </Tooltip>
  );
}

// Скільки справ чекає на людину — оновлюємо щохвилини (події додає фонове читання Telegram).
function useCounters(visible: MenuItem[]) {
  const has = (counter: MenuItem['counter']) => visible.some((item) => item.counter === counter);
  const events = useQuery({
    queryKey: ['road-events-count'], queryFn: () => api<number>('/api/road-events/new-count'), enabled: has('events'), refetchInterval: 60_000,
  });
  const attention = useQuery({
    queryKey: ['orders', 'attention'], queryFn: () => api<AttentionOrder[]>('/api/orders/attention'), enabled: has('attention'), refetchInterval: 60_000,
  });
  return { events: events.data ?? 0, attention: attention.data?.length ?? 0 };
}
