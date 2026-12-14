import { Chip, Group } from '@mantine/core';

export interface ChipOption<T extends string> { value: T; label: string; count?: number }

// Фільтр одним натисканням: ряд «чипів», вибрано рівно один.
export function FilterChips<T extends string>({ value, onChange, options, label }: {
  value: T; onChange: (value: T) => void; options: ChipOption<T>[]; label: string;
}) {
  return (
    <Group gap={6} role="group" aria-label={label}>
      {options.map((option) => (
        <Chip key={option.value} size="xs" variant="light" radius="md" checked={option.value === value} onChange={() => onChange(option.value)}>
          {option.label}{option.count != null && ` ${option.count}`}
        </Chip>
      ))}
    </Group>
  );
}
