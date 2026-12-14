import { useState } from 'react';
import { Button, Group, Paper, Text } from '@mantine/core';
import { IconChevronDown, IconChevronUp } from '@tabler/icons-react';
import { orderStatuses } from '../utils/statuses';
import { glyph, mapColors, pinHtml } from './mapIcons';

const items = [
  { html: pinHtml(mapColors.me, '1'), text: 'Зупинка: колір кур\'єра, номер за порядком' },
  { html: pinHtml(orderStatuses.Delivered.hex, '2'), text: 'Доставлено' },
  { html: pinHtml(orderStatuses.Failed.hex, '3'), text: 'Не вдалося доставити' },
  { html: pinHtml(mapColors.loose), text: 'Замовлення поза маршрутами' },
  { html: pinHtml(mapColors.lift, glyph('lift', 12), 'border-radius:5px'), text: 'Потрібен ліфт' },
  { html: pinHtml(mapColors.unknown, '?', 'border-radius:5px'), text: 'Потрібен ліфт, а графік світла невідомий' },
  { html: pinHtml('#fff', glyph('truck', 12), `color:${mapColors.me};border-color:${mapColors.me}`), text: 'Де кур\'єр зараз' },
  { html: pinHtml(mapColors.depot, glyph('depot', 12), 'border-radius:5px'), text: 'Склад' },
  { html: pinHtml(mapColors.blocked, glyph('ban', 12)), text: 'Проїзду немає' },
  { html: pinHtml(mapColors.slow, glyph('cone', 12)), text: 'Рух ускладнено' },
];

// Умовні позначки карти — ті самі маркери, що й на ній. Кольори статусів — як у бейджах (utils/statuses.ts).
export function MapLegend() {
  const [opened, setOpened] = useState(false);
  return (
    <Paper withBorder p={4} style={{ position: 'absolute', left: 10, bottom: 10, zIndex: 2, maxWidth: 300 }}>
      <Button size="compact-xs" variant="subtle" color="gray" onClick={() => setOpened(!opened)} aria-expanded={opened}
        rightSection={opened ? <IconChevronDown size={14} /> : <IconChevronUp size={14} />}>
        Що означають позначки
      </Button>
      {opened && items.map((item) => (
        <Group key={item.text} gap={8} wrap="nowrap" mt={4} px={4}>
          {/* Розмітка — константи з mapIcons, не дані користувача */}
          <span style={{ width: 22, height: 22, flexShrink: 0 }} dangerouslySetInnerHTML={{ __html: item.html }} />
          <Text size="xs">{item.text}</Text>
        </Group>
      ))}
    </Paper>
  );
}
