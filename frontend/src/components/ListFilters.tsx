import { Group, SegmentedControl, TextInput } from '@mantine/core';
import { IconSearch } from '@tabler/icons-react';

import type { ActiveFilter } from '../utils/filters';

// Пошук + фільтр «Усі / Активні / Вимкнені» для невеликих довідників (фільтрація у браузері).
export function ListFilters({ search, onSearch, active, onActive, placeholder }: {
  search: string;
  onSearch: (value: string) => void;
  active: ActiveFilter;
  onActive: (value: ActiveFilter) => void;
  placeholder: string;
}) {
  return (
    <Group mb="md">
      <TextInput
        leftSection={<IconSearch size={16} />}
        placeholder={placeholder}
        value={search}
        onChange={(event) => onSearch(event.currentTarget.value)}
        w={300}
      />
      <SegmentedControl
        value={active}
        onChange={(value) => onActive(value as ActiveFilter)}
        data={[
          { value: 'all', label: 'Усі' },
          { value: 'active', label: 'Активні' },
          { value: 'inactive', label: 'Вимкнені' },
        ]}
      />
    </Group>
  );
}
