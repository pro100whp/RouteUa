import type { ReactNode } from 'react';
import { Group, Title } from '@mantine/core';
import { useLocation } from 'react-router';
import { menuItems } from '../layouts/menu';
import { Hint } from './Hint';

// Заголовок сторінки з поясненням (?) і кнопками дій праворуч.
// Пояснення — те саме, що в «Довідці»: поле about пункту меню з цією адресою.
export function PageHeader({ title, children }: { title: string; children?: ReactNode }) {
  const { pathname } = useLocation();
  const about = menuItems.find((item) => item.path === pathname)?.about;
  return (
    <Group justify="space-between" mb="sm" mih={36}>
      <Group gap={6}>
        <Title order={2}>{title}</Title>
        {about && <Hint text={about} label={title} />}
      </Group>
      <Group gap="xs">{children}</Group>
    </Group>
  );
}
