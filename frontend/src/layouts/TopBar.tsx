import { useLocation } from 'react-router';
import { ActionIcon, Burger, Button, Group, Kbd, Text, Tooltip } from '@mantine/core';
import { DateInput } from '@mantine/dates';
import { IconCalendar, IconChevronLeft, IconChevronRight, IconSearch } from '@tabler/icons-react';
import dayjs from 'dayjs';
import { useAuth } from '../auth/AuthContext';
import { Roles } from '../auth/roles';
import { todayIso } from '../utils/format';
import { openCommandPalette } from './paletteStore';
import { menuItems } from './menu';
import { UserMenu } from './UserMenu';
import { useWorkDate } from './workDate';

// Верхня панель: бізнес, робоча дата (лише на сторінках, які показують день), швидкий пошук, користувач.
export function TopBar({ isMenuOpen, onMenu }: { isMenuOpen: boolean; onMenu: () => void }) {
  const { user } = useAuth();
  const { pathname } = useLocation();
  const hasDate = menuItems.find((item) => item.path === pathname)?.hasDate;
  return (
    <Group h="100%" px="md" justify="space-between" wrap="nowrap">
      <Group gap="lg" wrap="nowrap" style={{ minWidth: 0 }}>
        <Burger opened={isMenuOpen} onClick={onMenu} hiddenFrom="sm" size="sm" aria-label="Меню" />
        <Text fw={600} truncate>{user?.businessName ?? user?.roleName}</Text>
        {hasDate && <WorkDatePicker />}
      </Group>
      <Group gap="sm" wrap="nowrap">
        {user?.role !== Roles.PlatformAdmin && (
          <Button variant="default" size="xs" c="dimmed" fw={400} leftSection={<IconSearch size={15} />} rightSection={<Kbd size="xs">Ctrl K</Kbd>}
            onClick={openCommandPalette} visibleFrom="sm" aria-label="Швидкий пошук (Ctrl+K)">
            Знайти…
          </Button>
        )}
        <UserMenu />
      </Group>
    </Group>
  );
}

function WorkDatePicker() {
  const { date, setDate } = useWorkDate();
  const move = (days: number) => setDate(dayjs(date).add(days, 'day').format('YYYY-MM-DD'));
  const today = todayIso();
  return (
    <Group gap={4} wrap="nowrap">
      <Tooltip label="Попередній день">
        <ActionIcon variant="subtle" color="gray" onClick={() => move(-1)} aria-label="Попередній день"><IconChevronLeft size={16} /></ActionIcon>
      </Tooltip>
      <DateInput size="xs" w={168} value={date} onChange={(value) => value && setDate(value)} valueFormat="dd, D MMMM" aria-label="Робоча дата"
        leftSection={<IconCalendar size={15} />} />
      <Tooltip label="Наступний день">
        <ActionIcon variant="subtle" color="gray" onClick={() => move(1)} aria-label="Наступний день"><IconChevronRight size={16} /></ActionIcon>
      </Tooltip>
      {date !== today && <Button variant="subtle" size="compact-xs" onClick={() => setDate(today)}>Сьогодні</Button>}
    </Group>
  );
}
