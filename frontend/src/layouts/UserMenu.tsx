import { useNavigate } from 'react-router';
import { Avatar, Group, Menu, SegmentedControl, Text, Tooltip, UnstyledButton, useMantineColorScheme, type MantineColorScheme } from '@mantine/core';
import { IconChevronDown, IconDeviceDesktop, IconLogout, IconMoon, IconSun } from '@tabler/icons-react';
import { useAuth } from '../auth/AuthContext';
import { loginPath } from '../auth/area';

// Меню користувача в шапці: хто увійшов, світла/темна тема (запам'ятовується в браузері), вихід.
export function UserMenu({ compact = false }: { compact?: boolean }) {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const { colorScheme, setColorScheme } = useMantineColorScheme();
  if (!user) return null;

  const handleLogout = () => {
    logout();
    navigate(loginPath, { replace: true });
  };
  const initials = user.fullName.split(' ').slice(0, 2).map((part) => part[0]).join('');

  return (
    <Menu position="bottom-end" width={260}>
      <Menu.Target>
        <UnstyledButton aria-label={`Меню користувача: ${user.fullName}`} style={{ borderRadius: 8, padding: 4 }}>
          <Group gap={8} wrap="nowrap">
            <Avatar size={30} color="indigo" radius="xl">{initials}</Avatar>
            {!compact && (
              <div>
                <Text size="sm" fw={550} lh={1.2}>{user.fullName}</Text>
                <Text size="xs" c="dimmed" lh={1.2}>{user.roleName}</Text>
              </div>
            )}
            <IconChevronDown size={14} />
          </Group>
        </UnstyledButton>
      </Menu.Target>
      <Menu.Dropdown>
        {compact && <Menu.Label>{user.fullName}</Menu.Label>}
        <Menu.Label>Тема</Menu.Label>
        <SegmentedControl fullWidth size="xs" mx={8} mb={8} value={colorScheme} onChange={(value) => setColorScheme(value as MantineColorScheme)}
          data={[
            { value: 'light', label: <ThemeOption icon={<IconSun size={15} />} text="Світла" /> },
            { value: 'dark', label: <ThemeOption icon={<IconMoon size={15} />} text="Темна" /> },
            { value: 'auto', label: <ThemeOption icon={<IconDeviceDesktop size={15} />} text="Як у системі" /> },
          ]} />
        <Menu.Divider />
        <Menu.Item leftSection={<IconLogout size={16} />} onClick={handleLogout}>Вийти</Menu.Item>
      </Menu.Dropdown>
    </Menu>
  );
}

const ThemeOption = ({ icon, text }: { icon: React.ReactNode; text: string }) => (
  <Tooltip label={text}>
    <span style={{ display: 'flex', justifyContent: 'center', padding: 3 }} role="img" aria-label={text}>{icon}</span>
  </Tooltip>
);
