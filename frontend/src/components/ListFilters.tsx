import { Group, TextInput } from '@mantine/core';
import { IconSearch } from '@tabler/icons-react';
import type { ActiveFilter } from '../utils/filters';
import { FilterChips } from './FilterChips';

// Пошук + фільтр «Усі / Активні / Вимкнені» для невеликих довідників (фільтрація у браузері).
export function ListFilters({ search, onSearch, active, onActive, placeholder }: {
  search: string;
  onSearch: (value: string) => void;
  active: ActiveFilter;
  onActive: (value: ActiveFilter) => void;
  placeholder: string;
}) {
  return (
    <Group mb="sm">
      <SearchInput value={search} onChange={onSearch} placeholder={placeholder} />
      <FilterChips label="Стан" value={active} onChange={onActive}
        options={[{ value: 'all', label: 'Усі' }, { value: 'active', label: 'Активні' }, { value: 'inactive', label: 'Вимкнені' }]} />
    </Group>
  );
}

export function SearchInput({ value, onChange, placeholder }: { value: string; onChange: (value: string) => void; placeholder: string }) {
  return (
    <TextInput w={300} leftSection={<IconSearch size={16} />} placeholder={placeholder} aria-label={placeholder}
      value={value} onChange={(event) => onChange(event.currentTarget.value)} />
  );
}
