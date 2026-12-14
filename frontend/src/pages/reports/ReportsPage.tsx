import { Tabs } from '@mantine/core';
import { useState } from 'react';
import type { ReportKind } from '../../api/types';
import { PageHeader } from '../../components/PageHeader';
import { CouriersTab } from './CouriersTab';
import { DeliveriesTab } from './DeliveriesTab';
import { ImpactTab } from './ImpactTab';
import { ExportButtons, ReportFilters } from './ReportFilters';
import { useReportFilter } from './reportUtils';
import { SavingsTab } from './SavingsTab';

// Сторінка «Звіти» (власник і диспетчер). Кожна вкладка побудована однаково:
// висновок одним реченням → 3–4 числа → один графік → таблиця у «Показати деталі». Експорт — угорі.
export function ReportsPage() {
  const { preset, setPreset, filter, setFilter } = useReportFilter();
  const [tab, setTab] = useState<ReportKind>('deliveries');
  // Кур'єр і статус стосуються лише доставок (кур'єр — ще й звіту «Кур'єри»).
  const showCourier = tab === 'deliveries' || tab === 'couriers';
  const showStatus = tab === 'deliveries';

  return (
    <>
      <PageHeader title="Звіти">
        <ExportButtons kind={tab} filter={filter} />
      </PageHeader>
      <ReportFilters preset={preset} setPreset={setPreset} filter={filter} setFilter={setFilter} showCourier={showCourier} showStatus={showStatus} />
      <Tabs value={tab} onChange={(v) => v && setTab(v as ReportKind)} keepMounted={false}>
        <Tabs.List mb="md">
          <Tabs.Tab value="deliveries">Доставки</Tabs.Tab>
          <Tabs.Tab value="couriers">Кур'єри</Tabs.Tab>
          <Tabs.Tab value="savings">Економія</Tabs.Tab>
          <Tabs.Tab value="impact">Вплив світла і доріг</Tabs.Tab>
        </Tabs.List>
        <Tabs.Panel value="deliveries"><DeliveriesTab filter={filter} /></Tabs.Panel>
        <Tabs.Panel value="couriers"><CouriersTab filter={filter} /></Tabs.Panel>
        <Tabs.Panel value="savings"><SavingsTab filter={filter} /></Tabs.Panel>
        <Tabs.Panel value="impact"><ImpactTab filter={filter} /></Tabs.Panel>
      </Tabs>
    </>
  );
}
