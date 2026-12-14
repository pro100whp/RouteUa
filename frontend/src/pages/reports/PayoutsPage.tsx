import { useQuery } from '@tanstack/react-query';
import { Alert, SimpleGrid, Stack } from '@mantine/core';
import { api } from '../../api/client';
import type { BusinessSettings, PayoutsReport } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { Roles } from '../../auth/roles';
import { DataState } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { StatCard } from '../../components/StatCard';
import { formatMoney } from '../../utils/format';
import { PayoutCourierCard } from './PayoutCourierCard';
import { ExportButtons, ReportFilters } from './ReportFilters';
import { reportQuery, useReportFilter } from './reportUtils';

// «Виплати кур'єрам»: три числа → список кур'єрів → нарахування по днях (у розгортанні).
// Виплачує лише власник; диспетчер бачить те саме без кнопок.
export function PayoutsPage() {
  const { user } = useAuth();
  const isOwner = user?.role === Roles.Owner;
  const { preset, setPreset, filter, setFilter } = useReportFilter('month');
  const report = useQuery({
    queryKey: ['reports', 'payouts', filter],
    queryFn: () => api<PayoutsReport>(`/api/reports/payouts?${reportQuery(filter)}`),
  });
  const settings = useQuery({ queryKey: ['business-settings'], queryFn: () => api<BusinessSettings>('/api/business/settings') });

  const data = report.data;
  const couriers = data?.totals ?? [];   // за іменем: картки не стрибають, коли ставлять галочки
  const waiting = couriers.filter((c) => c.unpaid > 0).length;
  return (
    <>
      <PageHeader title="Виплати кур'єрам">
        <ExportButtons kind="payouts" filter={filter} />
      </PageHeader>
      <ReportFilters preset={preset} setPreset={setPreset} filter={filter} setFilter={setFilter} showStatus={false} />

      <DataState isLoading={report.isLoading} error={report.error} isEmpty={couriers.length === 0}
        emptyText="За цей період виплат немає" emptyHint="Виплата нараховується сама, коли кур'єр закінчує маршрут. Виберіть довший період або іншого кур'єра.">
        {data && (
          <Stack>
            <SimpleGrid cols={{ base: 1, sm: 3 }}>
              <StatCard label="До виплати" value={formatMoney(data.unpaidAmount)} color={data.unpaidAmount > 0 ? 'orange.7' : undefined}
                note={waiting > 0 ? `кур'єрів чекають на гроші: ${waiting}` : 'усім усе виплачено'} />
              <StatCard label="Виплачено" value={formatMoney(data.totalAmount - data.unpaidAmount)} color="teal.7" />
              <StatCard label="Нараховано" value={formatMoney(data.totalAmount)} note="разом за вибраний період" />
            </SimpleGrid>
            {!isOwner && data.unpaidAmount > 0 && (
              <Alert color="blue" p="xs">Позначити виплату може лише власник бізнесу. Ви бачите ті самі суми без кнопок.</Alert>
            )}
            {couriers.map((courier) => (
              <PayoutCourierCard key={courier.courierId} total={courier} isOwner={isOwner} rates={settings.data}
                rows={data.rows.filter((r) => r.courierId === courier.courierId)} />
            ))}
          </Stack>
        )}
      </DataState>
    </>
  );
}
