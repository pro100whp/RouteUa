import { useState } from 'react';
import { Button, Group, Paper, Text } from '@mantine/core';
import { IconChevronDown, IconChevronUp } from '@tabler/icons-react';
import { orderStatuses } from '../utils/statuses';

const Dot = ({ color, text }: { color: string; text?: string }) => (
  <span style={{
    width: 18, height: 18, borderRadius: '50%', background: color, color: '#fff', flexShrink: 0,
    display: 'inline-flex', alignItems: 'center', justifyContent: 'center', fontSize: 10, fontWeight: 600,
  }}>{text}</span>
);

// Умовні позначки карти. Кольори статусів — ті самі, що в бейджах (utils/statuses.ts).
export function MapLegend() {
  const [opened, setOpened] = useState(false);
  const items = [
    { icon: <Dot color="#1c7ed6" text="1" />, text: 'Зупинка: колір кур\'єра, номер за порядком' },
    { icon: <Dot color={orderStatuses.Delivered.hex} text="2" />, text: 'Доставлено' },
    { icon: <Dot color={orderStatuses.Failed.hex} text="3" />, text: 'Не вдалося доставити' },
    { icon: <Dot color="#adb5bd" />, text: 'Замовлення поза маршрутами' },
    { icon: <span>🛗</span>, text: 'Потрібен ліфт («?» — графік світла невідомий)' },
    { icon: <span>🚚</span>, text: 'Де кур\'єр зараз' },
    { icon: <span>🏭</span>, text: 'Склад' },
    { icon: <span>⛔</span>, text: 'Проїзду немає' },
    { icon: <span>🚧</span>, text: 'Рух ускладнено' },
  ];
  return (
    <Paper withBorder p={6} style={{ position: 'absolute', left: 10, bottom: 22, zIndex: 2, maxWidth: 300 }}>
      <Button size="compact-xs" variant="subtle" color="gray" onClick={() => setOpened(!opened)} aria-expanded={opened}
        rightSection={opened ? <IconChevronDown size={14} /> : <IconChevronUp size={14} />}>
        Що означають позначки
      </Button>
      {opened && items.map((item) => (
        <Group key={item.text} gap={8} wrap="nowrap" mt={4} px={4}>
          <span style={{ width: 18, textAlign: 'center', flexShrink: 0, display: 'inline-flex', justifyContent: 'center' }}>{item.icon}</span>
          <Text size="xs">{item.text}</Text>
        </Group>
      ))}
    </Paper>
  );
}
