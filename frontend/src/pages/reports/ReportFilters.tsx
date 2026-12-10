import { Button, Group, SegmentedControl, Select } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useQuery } from '@tanstack/react-query';
import { IconFileSpreadsheet, IconFileTypePdf } from '@tabler/icons-react';
import { api, downloadFile } from '../../api/client';
import { useOrderStatuses } from '../../api/hooks';
import type { Courier, ReportKind } from '../../api/types';
import { presetRange, reportQuery, type Preset, type ReportFilter } from './reportUtils';
import { notifyError } from '../../utils/notify';

// Панель фільтрів. showCourier / showStatus — чи має фільтр сенс для поточного звіту.
export function ReportFilters({ preset, setPreset, filter, setFilter, showCourier = true, showStatus = true }: {
  preset: Preset;
  setPreset: (p: Preset) => void;
  filter: ReportFilter;
  setFilter: (f: ReportFilter) => void;
  showCourier?: boolean;
  showStatus?: boolean;
}) {
  const couriers = useQuery({ queryKey: ['couriers'], queryFn: () => api<Courier[]>('/api/couriers') });
  const statuses = useOrderStatuses();

  const choosePreset = (value: string) => {
    const p = value as Preset;
    setPreset(p);
    if (p !== 'custom') setFilter({ ...filter, ...presetRange(p) });
  };

  return (
    <Group mb="md" align="flex-end">
      <SegmentedControl
        value={preset}
        onChange={choosePreset}
        data={[
          { value: 'today', label: 'Сьогодні' },
          { value: 'week', label: 'Тиждень' },
          { value: 'month', label: 'Місяць' },
          { value: 'custom', label: 'Свій' },
        ]}
      />
      <DatePickerInput
        type="range"
        label="Період"
        valueFormat="DD.MM.YYYY"
        w={240}
        value={[filter.from, filter.to]}
        onChange={([from, to]) => {
          setPreset('custom');
          // Поки вибрано лише першу дату — чекаємо другу.
          if (from && to) setFilter({ ...filter, from, to });
        }}
      />
      {showCourier && (
        <Select
          label="Кур'єр"
          placeholder="Усі"
          clearable
          w={200}
          data={(couriers.data ?? []).map((c) => ({ value: String(c.id), label: c.fullName }))}
          value={filter.courierId}
          onChange={(courierId) => setFilter({ ...filter, courierId })}
        />
      )}
      {showStatus && (
        <Select
          label="Статус"
          placeholder="Усі"
          clearable
          w={180}
          data={(statuses.data ?? []).map((s) => ({ value: s.code, label: s.name }))}
          value={filter.status}
          onChange={(status) => setFilter({ ...filter, status })}
        />
      )}
    </Group>
  );
}

// Кнопки «Excel» і «PDF» для звіту з поточним фільтром.
export function ExportButtons({ kind, filter }: { kind: ReportKind; filter: ReportFilter }) {
  const download = (format: 'xlsx' | 'pdf') =>
    downloadFile(`/api/reports/${kind}/export?format=${format}&${reportQuery(filter)}`, `${kind}.${format}`).catch(notifyError);
  return (
    <Group gap="xs">
      <Button size="xs" variant="light" color="green" leftSection={<IconFileSpreadsheet size={16} />} onClick={() => download('xlsx')}>Excel</Button>
      <Button size="xs" variant="light" color="red" leftSection={<IconFileTypePdf size={16} />} onClick={() => download('pdf')}>PDF</Button>
    </Group>
  );
}
