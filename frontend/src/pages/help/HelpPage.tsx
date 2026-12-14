import { Link } from 'react-router';
import { Anchor, Button, Card, Group, List, SimpleGrid, Stack, Text, Title } from '@mantine/core';
import { IconPlayerPlay } from '@tabler/icons-react';
import { useAuth } from '../../auth/AuthContext';
import { Roles } from '../../auth/roles';
import { guideSteps, useOnboarding } from '../../components/onboarding';
import { PageHeader } from '../../components/PageHeader';
import { menuItems } from '../../layouts/menu';

// Слова, які зустрічаються на сторінках і можуть бути незрозумілими.
const terms: [string, string][] = [
  ['Вікно клієнта', 'Проміжок часу, коли клієнт чекає доставку, наприклад 09:00–12:00. Кур\'єр не приїде раніше й намагається не запізнитись.'],
  ['Потрібен ліфт', 'Важке замовлення на високий поверх. Система ставить його на час, коли в будинку є світло. Пороги ваги й поверху власник задає в «Налаштуваннях».'],
  ['Графік світла', 'Години, коли в будинку планово вимикають електрику. Графіки оновлюються самі кілька разів на день; можна додати й вручну.'],
  ['Не розміщено', 'Замовлення, яке не потрапило в жоден маршрут. Поруч завжди є причина і дії, що з ним зробити.'],
  ['Рівномірність', 'Наскільки однаково завантажені кур\'єри відносно своїх змін. Заради цього план може бути трохи довшим.'],
  ['Без оптимізації', 'Скільки кілометрів вийшло б, якби замовлення ділили порівну в порядку надходження. З цим порівнюємо наш план.'],
  ['Повторна спроба', 'Доставити не вдалося — система сама створює нове замовлення на наступний день, щонайбільше двічі. Далі вирішує диспетчер.'],
  ['Впевненість ШІ', 'Наскільки штучний інтелект певен, що правильно зрозумів допис у Telegram про подію на дорозі. Що менше число, то уважніше перевірте подію.'],
  ['Перепланувати залишок дня', 'Заново розподілити лише недоставлені замовлення, якщо кур\'єр вибув або перекрили дорогу. Виконане не змінюється.'],
];

// «Довідка»: типовий день диспетчера, що робить кожен розділ і словничок.
export function HelpPage() {
  const { user } = useAuth();
  const { start } = useOnboarding();
  const sections = menuItems.filter((item) => user && item.roles.includes(user.role) && item.path !== '/help');
  const isOffice = user?.role !== Roles.PlatformAdmin;   // адмін платформи маршрути не планує
  return (
    <Stack maw={1100}>
      <PageHeader title="Довідка">
        {isOffice && <Button variant="light" leftSection={<IconPlayerPlay size={16} />} onClick={start}>Показати підказки ще раз</Button>}
      </PageHeader>

      {isOffice && (
        <Card withBorder>
          <Title order={4} mb="sm">Типовий день диспетчера</Title>
          <List type="ordered" spacing="xs" size="sm">
            {guideSteps.map((step) => (
              <List.Item key={step.title}>
                <b>{step.title}.</b> {step.text} <Anchor component={Link} to={step.path} size="sm">Відкрити «{step.pathLabel}» →</Anchor>
              </List.Item>
            ))}
          </List>
        </Card>
      )}

      <Card withBorder>
        <Title order={4} mb="sm">Що де знаходиться</Title>
        <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
          {sections.map((item) => (
            <Group key={item.path} gap="sm" wrap="nowrap" align="flex-start">
              <span style={{ marginTop: 2, flexShrink: 0 }}>{item.icon}</span>
              <div>
                <Anchor component={Link} to={item.path} size="sm" fw={600}>{item.label}</Anchor>
                <Text size="sm" c="dimmed">{item.about}</Text>
              </div>
            </Group>
          ))}
        </SimpleGrid>
      </Card>

      {isOffice && (
        <Card withBorder>
          <Title order={4} mb="sm">Словничок</Title>
          <SimpleGrid cols={{ base: 1, md: 2 }} spacing="md">
            {terms.map(([term, text]) => (
              <div key={term}>
                <Text size="sm" fw={600}>{term}</Text>
                <Text size="sm" c="dimmed">{text}</Text>
              </div>
            ))}
          </SimpleGrid>
        </Card>
      )}
    </Stack>
  );
}
