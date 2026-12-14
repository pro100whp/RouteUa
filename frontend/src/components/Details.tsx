import type { ReactNode } from 'react';
import { Button, Collapse } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import { IconChevronDown, IconChevronUp } from '@tabler/icons-react';

// «Показати деталі»: довга таблиця схована, доки не попросять.
export function Details({ label = 'Показати деталі', children }: { label?: string; children: ReactNode }) {
  const [opened, { toggle }] = useDisclosure();
  return (
    <div>
      <Button variant="subtle" size="sm" onClick={toggle} aria-expanded={opened}
        rightSection={opened ? <IconChevronUp size={16} /> : <IconChevronDown size={16} />}>
        {opened ? 'Сховати деталі' : label}
      </Button>
      <Collapse expanded={opened} mt="xs">{opened && children}</Collapse>
    </div>
  );
}
