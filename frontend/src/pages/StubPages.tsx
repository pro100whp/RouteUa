import { Link } from 'react-router';
import { Alert, Button, Center, Stack, Text, Title } from '@mantine/core';
import { useAuth } from '../auth/AuthContext';
import { homePathFor } from '../auth/roles';

// Заглушки для розділів, які з'являться на наступних етапах.

// Кур'єр: «Мій маршрут» (етап 7 — PWA).
export function CourierHomePage() {
  const { user } = useAuth();
  return (
    <Stack>
      <Title order={3}>Мій маршрут</Title>
      <Alert color="blue">
        {user?.fullName}, тут з'явиться ваш маршрут на сьогодні: список точок, картка поточної доставки й карта.
      </Alert>
    </Stack>
  );
}

// Адмін платформи (бізнеси, Telegram-канали, ключові об'єкти).
export function AdminHomePage() {
  return (
    <Stack>
      <Title order={2}>Адміністрування платформи</Title>
      <Alert color="blue">Керування бізнесами, Telegram-каналами та ключовими об'єктами з'явиться на наступних етапах.</Alert>
    </Stack>
  );
}

// Невідома адреса.
export function NotFoundPage() {
  const { user } = useAuth();
  return (
    <Center h="60vh">
      <Stack align="center">
        <Title order={2}>Сторінку не знайдено</Title>
        <Text c="dimmed">Перевірте адресу або поверніться на головну.</Text>
        <Button component={Link} to={user ? homePathFor(user.role) : '/login'}>
          На головну
        </Button>
      </Stack>
    </Center>
  );
}
