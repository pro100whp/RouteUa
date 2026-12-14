import { ActionIcon, Tooltip } from '@mantine/core';
import { IconHelpCircle } from '@tabler/icons-react';

// Значок (?) біля незрозумілого слова чи кнопки: пояснення в 1–2 речення.
// Відкривається наведенням, клавішею Tab і дотиком (на телефоні).
export function Hint({ text, label = 'Пояснення' }: { text: string; label?: string }) {
  return (
    <Tooltip label={text} multiline w={300} withArrow events={{ hover: true, focus: true, touch: true }}>
      <ActionIcon variant="transparent" color="gray" size={15} aria-label={`${label}: ${text}`} component="span" role="img" tabIndex={0} style={{ cursor: 'help', verticalAlign: '-2px', display: 'inline-flex' }}>
        <IconHelpCircle size={15} stroke={1.75} />
      </ActionIcon>
    </Tooltip>
  );
}
