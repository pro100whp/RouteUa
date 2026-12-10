import { BarChart } from '@mantine/charts';
import { Badge, Card, Checkbox, SimpleGrid, Stack, Table, Text, Title } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { PayoutsReport } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { Roles } from '../../auth/roles';
import { DataState, DataTable } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { formatDate, formatDateTime, formatMoney } from '../../utils/format';
import { ExportButtons, ReportFilters } from './ReportFilters';
import { num, reportQuery, useReportFilter } from './reportUtils';
import { Stat } from './ReportsPage';

// «Виплати кур'єрам»: нарахування за завершені маршрути за період, разом по кур'єру.
// Позначку «виплачено» ставить лише власник; диспетчер бачить список без змін.
export function PayoutsPage() {
  const { user } = useAuth();
  const isOwner = user?.role === Roles.Owner;
  const { preset, setPreset, filter, setFilter } = useReportFilter();
  const report = useQuery({
    queryKey: ['reports', 'payouts', filter],
    queryFn: () => api<PayoutsReport>(`/api/reports/payouts?${reportQuery(filter)}`),
  });

  const setPaid = useApiMutation(
    ({ id, isPaid }: { id: number; isPaid: boolean }) => api(`/api/reports/payouts/${id}/paid`, { method: 'PUT', body: { isPaid } }),
    { invalidate: ['reports'], success: 'Позначку збережено' },
  );

  const data = report.data;
  return (
    <>
      <PageHeader title="Виплати кур'єрам">
        <ExportButtons kind="payouts" filter={filter} />
      </PageHeader>
      <ReportFilters preset={preset} setPreset={setPreset} filter={filter} setFilter={setFilter} showStatus={false} />

      <DataState isLoading={report.isLoading} error={report.error} isEmpty={!data || data.rows.length === 0} emptyText="За цей період виплат немає">
        {data && (
          <Stack>
            <SimpleGrid cols={{ base: 2, md: 3 }}>
              <Stat label="Нараховано" value={formatMoney(data.totalAmount)} />
              <Stat label="Виплачено" value={formatMoney(data.totalAmount - data.unpaidAmount)} color="teal" />
              <Stat label="До виплати" value={formatMoney(data.unpaidAmount)} color={data.unpaidAmount > 0 ? 'orange' : undefined} />
            </SimpleGrid>

            <Card withBorder>
              <Title order={5} mb="sm">Разом по кур'єрах</Title>
              <BarChart
                h={220}
                data={data.totals}
                dataKey="courierName"
                type="stacked"
                withLegend
                valueFormatter={(v) => `${num(v, 0)} ₴`}
                series={[
                  { name: 'paid', label: 'Виплачено', color: 'teal.6' },
                  { name: 'unpaid', label: 'До виплати', color: 'orange.5' },
                ]}
              />
              <DataTable>
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Кур'єр</Table.Th><Table.Th ta="right">Маршрути</Table.Th><Table.Th ta="right">Нараховано</Table.Th>
                    <Table.Th ta="right">Виплачено</Table.Th><Table.Th ta="right">До виплати</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.totals.map((t) => (
                    <Table.Tr key={t.courierId}>
                      <Table.Td>{t.courierName}</Table.Td>
                      <Table.Td ta="right">{t.routes}</Table.Td>
                      <Table.Td ta="right">{formatMoney(t.amount)}</Table.Td>
                      <Table.Td ta="right">{formatMoney(t.paid)}</Table.Td>
                      <Table.Td ta="right" fw={t.unpaid > 0 ? 700 : undefined}>{formatMoney(t.unpaid)}</Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </DataTable>
            </Card>

            <Title order={5}>Усі нарахування</Title>
            <DataTable>
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Дата</Table.Th><Table.Th>Кур'єр</Table.Th><Table.Th ta="right">Км</Table.Th><Table.Th ta="right">Доставки</Table.Th>
                  <Table.Th ta="right">Години</Table.Th><Table.Th ta="right">Сума</Table.Th><Table.Th>Виплачено</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {data.rows.map((p) => (
                  <Table.Tr key={p.id}>
                    <Table.Td>{formatDate(p.date)}</Table.Td>
                    <Table.Td>{p.courierName}</Table.Td>
                    <Table.Td ta="right">{num(p.km)}</Table.Td>
                    <Table.Td ta="right">{p.deliveries}</Table.Td>
                    <Table.Td ta="right">{num(p.hours)}</Table.Td>
                    <Table.Td ta="right">{formatMoney(p.amount)}</Table.Td>
                    <Table.Td>
                      {isOwner ? (
                        <Checkbox
                          checked={p.isPaid}
                          disabled={setPaid.isPending}
                          label={p.paidAt ? formatDateTime(p.paidAt) : 'ні'}
                          onChange={(e) => setPaid.mutate({ id: p.id, isPaid: e.currentTarget.checked })}
                        />
                      ) : p.isPaid ? (
                        <Badge color="teal" variant="light">{p.paidAt ? formatDateTime(p.paidAt) : 'так'}</Badge>
                      ) : (
                        <Text size="sm" c="dimmed">ні</Text>
                      )}
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </DataTable>
          </Stack>
        )}
      </DataState>
    </>
  );
}
