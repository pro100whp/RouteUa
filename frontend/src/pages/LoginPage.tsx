import { useState } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router';
import { Alert, Button, Center, Loader, Paper, PasswordInput, Stack, Text, TextInput, Title } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconAlertCircle } from '@tabler/icons-react';
import { useAuth } from '../auth/AuthContext';
import { homePathFor } from '../auth/roles';
import { errorText } from '../api/client';

// Сторінка входу: логін + пароль → токен, далі перехід на головну сторінку ролі.
export function LoginPage() {
  const { user, login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [isWaitingServer, setIsWaitingServer] = useState(false); // сервер ще запускається — повторюємо запит

  const form = useForm({
    initialValues: { login: '', password: '' },
    validate: {
      login: (value) => (value.trim() ? null : 'Введіть логін'),
      password: (value) => (value ? null : 'Введіть пароль'),
    },
  });

  // Уже увійшов — на сторінці входу робити нічого.
  if (user) return <Navigate to={homePathFor(user.role)} replace />;

  const handleSubmit = async (values: typeof form.values) => {
    setError(null);
    setIsSubmitting(true);
    try {
      const loggedUser = await login(values.login.trim(), values.password, () => setIsWaitingServer(true));
      const from = (location.state as { from?: string } | null)?.from;
      navigate(from ?? homePathFor(loggedUser.role), { replace: true });
    } catch (e) {
      setError(errorText(e));
    } finally {
      setIsSubmitting(false);
      setIsWaitingServer(false);
    }
  };

  return (
    <Center mih="100vh" bg="gray.0" p="md">
      <Paper withBorder shadow="sm" p="xl" radius="md" w="100%" maw={380}>
        <form onSubmit={form.onSubmit(handleSubmit)}>
          <Stack>
            <div>
              <Title order={2}>RouteUA</Title>
              <Text c="dimmed" size="sm">Планувальник маршрутів доставки</Text>
            </div>
            {error && (
              <Alert color="red" icon={<IconAlertCircle size={18} />}>
                {error}
              </Alert>
            )}
            {isWaitingServer && (
              <Alert color="blue" icon={<Loader size={16} />}>
                Сервер ще запускається — пробуємо ще раз кожні 3 с…
              </Alert>
            )}
            <TextInput label="Логін" autoComplete="username" autoFocus {...form.getInputProps('login')} />
            <PasswordInput label="Пароль" autoComplete="current-password" {...form.getInputProps('password')} />
            <Button type="submit" loading={isSubmitting} fullWidth>
              Увійти
            </Button>
          </Stack>
        </form>
      </Paper>
    </Center>
  );
}
