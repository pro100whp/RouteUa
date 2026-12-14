import type { ReactNode } from 'react';
import { ActionIcon, Menu } from '@mantine/core';
import { IconDots } from '@tabler/icons-react';

export interface RowAction { label: string; icon: ReactNode; onClick: () => void; isDanger?: boolean }

// Меню «⋯» в останній колонці таблиці. Небезпечні дії — червоні, внизу, за лінією.
export function RowMenu({ label, actions }: { label: string; actions: (RowAction | false)[] }) {
  const visible = actions.filter((action) => action !== false);
  const item = (action: RowAction) => (
    <Menu.Item key={action.label} leftSection={action.icon} color={action.isDanger ? 'red' : undefined} onClick={action.onClick}>{action.label}</Menu.Item>
  );
  const danger = visible.filter((action) => action.isDanger);
  const safe = visible.filter((action) => !action.isDanger);
  return (
    // Клік у меню не має відкривати рядок таблиці
    <span onClick={(event) => event.stopPropagation()}>
      <Menu position="bottom-end">
        <Menu.Target>
          <ActionIcon variant="subtle" color="gray" aria-label={`Дії: ${label}`}><IconDots size={18} /></ActionIcon>
        </Menu.Target>
        <Menu.Dropdown>
          {safe.map(item)}
          {safe.length > 0 && danger.length > 0 && <Menu.Divider />}
          {danger.map(item)}
        </Menu.Dropdown>
      </Menu>
    </span>
  );
}
