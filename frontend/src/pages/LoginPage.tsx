import { useState } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Alert, Anchor, Button, Center, Divider, Group, Loader, Paper, PasswordInput, Stack, Text, TextInput, Title } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconAlertCircle, IconClockExclamation } from '@tabler/icons-react';
import { useAuth, WrongAreaError } from '../auth/AuthContext';
import { area, isRoleAllowed } from '../auth/area';
import { homePathFor } from '../auth/roles';
import { api, errorText } from '../api/client';
import type { DemoAccount } from '../api/types';

// Тексти сторінки входу: офіс (/login) і кур'єр (/courier/login) — дві окремі частини з різними сесіями.
const texts = area === 'courier'
  ? {
      subtitle: "Застосунок кур'єра: маршрут на день",
      wrongRole: "Це вхід для кур'єрів. Диспетчер, власник і адмін входять на сторінці офісу.",
      otherPath: '/login', otherLabel: 'Для диспетчера і власника — вхід тут',
    }
  : {
      subtitle: 'Планувальник маршрутів доставки',
      wrongRole: "Це вхід для офісу. У кур'єрів своя сторінка входу.",
      otherPath: '/courier/login', otherLabel: "Для кур'єрів — вхід тут",
    };

// Сторінка входу: логін + пароль → токен, далі перехід на головну сторінку ролі.
export function LoginPage() {
  const { user, login, sessionExpired } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [error, setError] = useState<string | null>(null);
  const [isWrongRole, setIsWrongRole] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [isWaitingServer, setIsWaitingServer] = useState(false); // сервер ще запускається — повторюємо запит

  const form = useForm({
    initialValues: { login: '', password: '' },
    validate: {
      login: (value) => (value.trim() ? null : 'Введіть логін'),
      password: (value) => (value ? null : 'Введіть пароль'),
    },
  });

  // Кнопки швидкого входу: сервер віддає їх лише в режимі розробки або з DEMO_MODE=true, інакше список порожній.
  const demo = useQuery({ queryKey: ['demo-accounts'], queryFn: () => api<DemoAccount[]>('/api/auth/demo-accounts') });
  const demoAccounts = (demo.data ?? []).filter((account) => isRoleAllowed(account.role));

  // Уже увійшов — на сторінці входу робити нічого.
  if (user) return <Navigate to={homePathFor(user.role)} replace />;

  const signIn = async (loginName: string, password: string) => {
    setError(null);
    setIsWrongRole(false);
    setIsSubmitting(true);
    try {
      const loggedUser = await login(loginName, password, () => setIsWaitingServer(true));
      const from = (location.state as { from?: string } | null)?.from;
      navigate(from ?? homePathFor(loggedUser.role), { replace: true });
    } catch (e) {
      if (e instanceof WrongAreaError) setIsWrongRole(true);
      else setError(errorText(e));
    } finally {
      setIsSubmitting(false);
      setIsWaitingServer(false);
    }
  };

  return (
    <Center mih="100vh" bg="gray.0" p="md">
      <Paper withBorder shadow="sm" p="xl" radius="md" w="100%" maw={380}>
        <form onSubmit={form.onSubmit((values) => signIn(values.login.trim(), values.password))}>
          <Stack>
            <div>
              <Title order={2}>RouteUA{area === 'courier' ? " · Кур'єр" : ''}</Title>
              <Text c="dimmed" size="sm">{texts.subtitle}</Text>
            </div>
            {sessionExpired && !error && !isWrongRole && (
              <Alert color="orange" icon={<IconClockExclamation size={18} />}>Сесія застаріла, увійдіть знову.</Alert>
            )}
            {error && (
              <Alert color="red" icon={<IconAlertCircle size={18} />}>
                {error}
              </Alert>
            )}
            {isWrongRole && (
              <Alert color="orange" icon={<IconAlertCircle size={18} />}>
                {texts.wrongRole} <Anchor href={texts.otherPath} size="sm" fw={600}>{texts.otherLabel}</Anchor>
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

            {demoAccounts.length > 0 && (
              <>
                <Divider label="Демо: вхід одним натисканням" labelPosition="center" />
                <Group gap="xs" grow preventGrowOverflow={false}>
                  {demoAccounts.map((account) => (
                    <Button key={account.login} variant="default" size="xs" title={account.fullName} disabled={isSubmitting}
                      onClick={() => signIn(account.login, account.password)}>
                      {account.label}
                    </Button>
                  ))}
                </Group>
              </>
            )}
            <Anchor href={texts.otherPath} size="sm" ta="center">{texts.otherLabel}</Anchor>
          </Stack>
        </form>
      </Paper>
    </Center>
  );
}
