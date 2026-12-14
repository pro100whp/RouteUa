import { Link } from 'react-router';
import { Button, Center, Stack, Text, Title } from '@mantine/core';
import { useAuth } from '../auth/AuthContext';
import { loginPath } from '../auth/area';
import { homePathFor } from '../auth/roles';

// Невідома адреса.
export function NotFoundPage() {
  const { user } = useAuth();
  return (
    <Center h="60vh">
      <Stack align="center">
        <Title order={2}>Сторінку не знайдено</Title>
        <Text c="dimmed">Перевірте адресу або поверніться на головну.</Text>
        <Button component={Link} to={user ? homePathFor(user.role) : loginPath}>
          На головну
        </Button>
      </Stack>
    </Center>
  );
}
