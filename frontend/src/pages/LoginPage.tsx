import { useState } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Alert, Anchor, Box, Button, Center, Divider, Flex, Loader, PasswordInput, SimpleGrid, Stack, Text, TextInput, Title } from '@mantine/core';
import { useForm } from '@mantine/form';
import { IconAlertCircle, IconClockExclamation } from '@tabler/icons-react';
import { useAuth, WrongAreaError } from '../auth/AuthContext';
import { area, isRoleAllowed } from '../auth/area';
import { homePathFor } from '../auth/roles';
import { api, errorText } from '../api/client';
import type { DemoAccount } from '../api/types';
import { Logo } from '../components/Logo';
import { RouteIllustration } from '../components/RouteIllustration';

// Тексти сторінки входу: офіс (/login) і кур'єр (/courier/login) — дві окремі частини з різними сесіями.
const texts = area === 'courier'
  ? {
      title: 'Вхід для кур\'єра',
      subtitle: 'Ваш маршрут на день: адреси, навігація, відмітки про доставку.',
      wrongRole: "Це вхід для кур'єрів. Диспетчер, власник і адмін входять на сторінці офісу.",
      otherPath: '/login', otherLabel: 'Для диспетчера і власника — вхід тут',
    }
  : {
      title: 'Вхід в офіс',
      subtitle: 'Для диспетчера і власника служби доставки.',
      wrongRole: "Це вхід для офісу. У кур'єрів своя сторінка входу.",
      otherPath: '/courier/login', otherLabel: "Для кур'єрів — вхід тут",
    };

// Що дає система — три тези поруч із формою.
const points = [
  ['Маршрути з урахуванням світла', 'Важкі замовлення на високі поверхи — лише тоді, коли працює ліфт.'],
  ['Справедливий день для кожного', 'Замовлення діляться так, щоб кур\'єри були завантажені порівну.'],
  ['Менше кілометрів і пального', 'Перекриті мости й затори враховано ще до виїзду.'],
];

// Кур'єр входить з телефона — поля й кнопка більші.
const size = area === 'courier' ? 'md' : 'sm';

// Сторінка входу: логін + пароль → токен, далі перехід на головну сторінку ролі. Праворуч — про продукт (на телефоні сховано).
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
    <Flex mih="100dvh">
      <Center flex={1} p="lg">
        <Box w="100%" maw={360}>
        <form onSubmit={form.onSubmit((values) => signIn(values.login.trim(), values.password))}>
          <Stack>
            <div>
              <Logo />
              <Title order={2} mt="xl">{texts.title}</Title>
              <Text c="dimmed" size="sm" mt={4}>{texts.subtitle}</Text>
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
            <TextInput size={size} label="Логін" autoComplete="username" autoFocus {...form.getInputProps('login')} />
            <PasswordInput size={size} label="Пароль" autoComplete="current-password" {...form.getInputProps('password')} />
            <Button size={size} type="submit" loading={isSubmitting} fullWidth>
              Увійти
            </Button>

            {demoAccounts.length > 0 && (
              <>
                <Divider label="Демо: вхід одним натисканням" labelPosition="center" />
                <SimpleGrid cols={demoAccounts.length === 3 ? 3 : 2} spacing="xs">
                  {demoAccounts.map((account) => (
                    <Button key={account.login} variant="default" size="xs" title={account.fullName} disabled={isSubmitting}
                      onClick={() => signIn(account.login, account.password)}>
                      {account.label}
                    </Button>
                  ))}
                </SimpleGrid>
              </>
            )}
            <Anchor href={texts.otherPath} size="sm" ta="center">{texts.otherLabel}</Anchor>
          </Stack>
        </form>
        </Box>
      </Center>
      <ProductSide />
    </Flex>
  );
}

function ProductSide() {
  return (
    <Center flex={1.15} visibleFrom="md" p={48} style={{ background: '#202a63', color: '#fff' }}>
      <Stack maw={520} gap="xl">
        <RouteIllustration />
        <Stack gap="md">
          {points.map(([title, text]) => (
            <div key={title}>
              <Text fw={650} size="lg">{title}</Text>
              <Text size="sm" style={{ color: 'rgba(255,255,255,0.78)' }}>{text}</Text>
            </div>
          ))}
        </Stack>
      </Stack>
    </Center>
  );
}
