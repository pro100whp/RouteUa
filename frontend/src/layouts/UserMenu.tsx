import { useNavigate } from 'react-router';
import { Button, Group, Text } from '@mantine/core';
import { IconLogout } from '@tabler/icons-react';
import { useAuth } from '../auth/AuthContext';
import { loginPath } from '../auth/area';

// Ім'я, роль і кнопка «Вийти» — у шапці всіх layout-ів.
export function UserMenu({ compact = false }: { compact?: boolean }) {
  const { user, logout } = useAuth();
  const navigate = useNavigate();

  const handleLogout = () => {
    logout();
    navigate(loginPath, { replace: true });
  };

  return (
    <Group gap="sm" wrap="nowrap">
      {!compact && user && (
        <div style={{ textAlign: 'right' }}>
          <Text size="sm" fw={500}>{user.fullName}</Text>
          <Text size="xs" c="dimmed">
            {user.roleName}
            {user.businessName ? ` · ${user.businessName}` : ''}
          </Text>
        </div>
      )}
      <Button variant="subtle" color="gray" leftSection={<IconLogout size={16} />} onClick={handleLogout}>
        Вийти
      </Button>
    </Group>
  );
}
