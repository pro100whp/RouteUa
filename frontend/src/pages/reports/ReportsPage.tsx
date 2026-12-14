import { BarChart } from '@mantine/charts';
import { Badge, Card, Group, SimpleGrid, Stack, Table, Tabs, Text, Title } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { api } from '../../api/client';
import type { CouriersReport, DeliveriesReport, ImpactReport, ReportKind, SavingsReport } from '../../api/types';
import { StatusBadge } from '../../components/Badges';
import { DataState, DataTable } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { formatDate, formatMoney, formatWindow } from '../../utils/format';
import { clock } from '../planning/planningUtils';
import { ExportButtons, ReportFilters } from './ReportFilters';
import { num, reportQuery, useReportFilter, type ReportFilter } from './reportUtils';

const shortDate = (value: string) => formatDate(value).slice(0, 5);

// Звіт з API за поточним фільтром.
function useReport<T>(kind: ReportKind, filter: ReportFilter) {
  return useQuery({ queryKey: ['reports', kind, filter], queryFn: () => api<T>(`/api/reports/${kind}?${reportQuery(filter)}`) });
}

// Сторінка «Звіти» (власник і диспетчер): доставки, кур'єри, економія, вплив світла і доріг.
// Кожен звіт — таблиця, один графік і експорт у Excel / PDF.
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

// Плитка з одним числом.
export function Stat({ label, value, color }: { label: string; value: string | number; color?: string }) {
  return (
    <Card withBorder padding="sm">
      <Text size="xs" c="dimmed">{label}</Text>
      <Text fw={700} size="xl" c={color}>{value}</Text>
    </Card>
  );
}

function DeliveriesTab({ filter }: { filter: ReportFilter }) {
  const report = useReport<DeliveriesReport>('deliveries', filter);
  const data = report.data;
  return (
    <DataState isLoading={report.isLoading} error={report.error} isEmpty={!data || data.summary.total === 0} emptyText="За цей період замовлень немає">
      {data && (
        <Stack>
          <SimpleGrid cols={{ base: 2, md: 5 }}>
            <Stat label="Усього" value={data.summary.total} />
            <Stat label="Доставлено" value={data.summary.delivered} color="teal" />
            <Stat label="Не вдалося" value={data.summary.failed} color="red" />
            <Stat label="Вчасно" value={data.summary.onTime} color="teal" />
            <Stat label="Із запізненням" value={data.summary.late} color="orange" />
          </SimpleGrid>

          <Card withBorder>
            <Title order={5} mb="sm">Доставки по днях</Title>
            <BarChart
              h={240}
              data={data.days.map((d) => ({ ...d, day: shortDate(d.date) }))}
              dataKey="day"
              type="stacked"
              withLegend
              series={[
                { name: 'onTime', label: 'Вчасно', color: 'teal.6' },
                { name: 'late', label: 'Із запізненням', color: 'orange.5' },
                { name: 'failed', label: 'Не вдалося', color: 'red.6' },
              ]}
            />
          </Card>

          {data.failReasons.length > 0 && (
            <Card withBorder>
              <Title order={5} mb="xs">Причини невдалих доставок</Title>
              <Group gap="xs">
                {data.failReasons.map((r) => <Badge key={r.reason} color="red" variant="light">{r.reason}: {r.count}</Badge>)}
              </Group>
            </Card>
          )}

          <DataTable>
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Дата</Table.Th><Table.Th>№</Table.Th><Table.Th>Клієнт, адреса</Table.Th><Table.Th>Кур'єр</Table.Th>
                <Table.Th>Вікно</Table.Th><Table.Th>План</Table.Th><Table.Th>Факт</Table.Th><Table.Th>Статус</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {data.rows.map((r) => (
                <Table.Tr key={r.orderId}>
                  <Table.Td>{formatDate(r.date)}</Table.Td>
                  <Table.Td>{r.orderId}</Table.Td>
                  <Table.Td><Text size="sm">{r.customerName}</Text><Text size="xs" c="dimmed">{r.address}</Text></Table.Td>
                  <Table.Td>{r.courierName ?? '—'}</Table.Td>
                  <Table.Td>{formatWindow(r.windowFrom, r.windowTo)}</Table.Td>
                  <Table.Td>{clock(r.plannedArrival)}</Table.Td>
                  <Table.Td>{clock(r.actualArrival)}</Table.Td>
                  <Table.Td>
                    <StatusBadge code={r.statusCode} size="sm" />
                    {r.isLate === true && <Badge size="xs" color="orange">із запізненням</Badge>}
                    {r.failReason && <Text size="xs" c="red">{r.failReason}</Text>}
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </DataTable>
        </Stack>
      )}
    </DataState>
  );
}

function CouriersTab({ filter }: { filter: ReportFilter }) {
  const report = useReport<CouriersReport>('couriers', filter);
  const data = report.data;
  return (
    <DataState isLoading={report.isLoading} error={report.error} isEmpty={!data || data.rows.length === 0} emptyText="За цей період завершених маршрутів немає">
      {data && (
        <Stack>
          <Card withBorder>
            <Title order={5} mb="sm">Доставки і використання зміни</Title>
            <BarChart
              h={240}
              data={data.rows}
              dataKey="courierName"
              withLegend
              series={[
                { name: 'deliveries', label: 'Доставки', color: 'blue.6' },
                { name: 'shiftUsagePercent', label: 'Використання зміни, %', color: 'grape.5' },
              ]}
            />
          </Card>
          <DataTable>
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Кур'єр</Table.Th><Table.Th ta="right">Маршрути</Table.Th><Table.Th ta="right">Км</Table.Th><Table.Th ta="right">Години</Table.Th>
                <Table.Th ta="right">Доставки</Table.Th><Table.Th ta="right">Не вдалося</Table.Th><Table.Th ta="right">Виплата</Table.Th><Table.Th ta="right">Зміна, %</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {[...data.rows, data.total].map((r) => (
                <Table.Tr key={r.courierId ?? 'total'} fw={r.courierId === null ? 700 : undefined}>
                  <Table.Td>{r.courierName}</Table.Td>
                  <Table.Td ta="right">{r.routes}</Table.Td>
                  <Table.Td ta="right">{num(r.km)}</Table.Td>
                  <Table.Td ta="right">{num(r.hours)}</Table.Td>
                  <Table.Td ta="right">{r.deliveries}</Table.Td>
                  <Table.Td ta="right">{r.failed}</Table.Td>
                  <Table.Td ta="right">{formatMoney(r.payout)}</Table.Td>
                  <Table.Td ta="right">{r.shiftUsagePercent}%</Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </DataTable>
        </Stack>
      )}
    </DataState>
  );
}

function SavingsTab({ filter }: { filter: ReportFilter }) {
  const report = useReport<SavingsReport>('savings', filter);
  const data = report.data;
  return (
    <DataState isLoading={report.isLoading} error={report.error} isEmpty={!data || data.rows.length === 0} emptyText="За цей період планів немає">
      {data && (
        <Stack>
          <SimpleGrid cols={{ base: 2, md: 4 }}>
            <Stat label="Зекономлено км" value={`${num(data.total.savedKm)} (${num(data.total.savedPercent ?? 0)}%)`} color="teal" />
            <Stat label="Зекономлено годин" value={num(data.total.savedHours)} />
            <Stat label="Пального, л" value={num(data.total.savedFuelLiters)} />
            <Stat label={`Пального, ₴ (${num(data.fuelPricePerLiter, 2)} ₴/л)`} value={formatMoney(data.total.savedFuelUah)} color="teal" />
          </SimpleGrid>
          <Card withBorder>
            <Title order={5} mb="sm">Кілометри: без оптимізації і з нею</Title>
            <BarChart
              h={240}
              data={data.rows.map((r) => ({ ...r, day: shortDate(r.date!) }))}
              dataKey="day"
              withLegend
              series={[
                { name: 'naiveKm', label: 'Без оптимізації', color: 'gray.5' },
                { name: 'optimizedKm', label: 'Оптимізовано', color: 'teal.6' },
              ]}
            />
          </Card>
          <DataTable>
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Дата</Table.Th><Table.Th ta="right">Км наївно</Table.Th><Table.Th ta="right">Км оптим.</Table.Th><Table.Th ta="right">Економія км</Table.Th>
                <Table.Th ta="right">Год наївно</Table.Th><Table.Th ta="right">Год оптим.</Table.Th><Table.Th ta="right">Пальне, л</Table.Th><Table.Th ta="right">Пальне, ₴</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {[...data.rows, data.total].map((r) => (
                <Table.Tr key={r.date ?? 'total'} fw={r.date === null ? 700 : undefined}>
                  <Table.Td>{r.date ? formatDate(r.date) : 'Разом'}</Table.Td>
                  <Table.Td ta="right">{num(r.naiveKm)}</Table.Td>
                  <Table.Td ta="right">{num(r.optimizedKm)}</Table.Td>
                  <Table.Td ta="right">{num(r.savedKm)}{r.savedPercent !== null && ` (${num(r.savedPercent)}%)`}</Table.Td>
                  <Table.Td ta="right">{num(r.naiveHours)}</Table.Td>
                  <Table.Td ta="right">{num(r.optimizedHours)}</Table.Td>
                  <Table.Td ta="right">{num(r.savedFuelLiters)}</Table.Td>
                  <Table.Td ta="right">{formatMoney(r.savedFuelUah)}</Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </DataTable>
        </Stack>
      )}
    </DataState>
  );
}

function ImpactTab({ filter }: { filter: ReportFilter }) {
  const report = useReport<ImpactReport>('impact', filter);
  const data = report.data;
  return (
    <DataState isLoading={report.isLoading} error={report.error} isEmpty={!data || data.rows.length === 0} emptyText="За цей період планів немає">
      {data && (
        <Stack>
          <SimpleGrid cols={{ base: 2, md: 4 }}>
            <Stat label="Перенесено через світло" value={data.total.movedByOutage} color="orange" />
            <Stat label="Не вмістилися через світло" value={data.total.notPlacedByOutage} color="red" />
            <Stat label="Маршрутів змінено подіями" value={data.total.routesChangedByEvents} color="blue" />
            <Stat label="Врахованих подій" value={data.total.roadEvents} />
          </SimpleGrid>
          <Card withBorder>
            <Title order={5} mb="sm">Вплив по днях</Title>
            <BarChart
              h={240}
              data={data.rows.map((r) => ({ ...r, day: shortDate(r.date!) }))}
              dataKey="day"
              withLegend
              series={[
                { name: 'movedByOutage', label: 'Перенесено (світло)', color: 'orange.5' },
                { name: 'notPlacedByOutage', label: 'Не вмістилися (світло)', color: 'red.6' },
                { name: 'routesChangedByEvents', label: 'Маршрути змінено (події)', color: 'blue.6' },
              ]}
            />
          </Card>
          <DataTable>
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Дата</Table.Th><Table.Th ta="right">Перенесено через світло</Table.Th><Table.Th ta="right">Не вмістилися через світло</Table.Th>
                <Table.Th ta="right">Маршрутів змінено подіями</Table.Th><Table.Th ta="right">Подій враховано</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {[...data.rows, data.total].map((r) => (
                <Table.Tr key={r.date ?? 'total'} fw={r.date === null ? 700 : undefined}>
                  <Table.Td>{r.date ? formatDate(r.date) : 'Разом'}</Table.Td>
                  <Table.Td ta="right">{r.movedByOutage}</Table.Td>
                  <Table.Td ta="right">{r.notPlacedByOutage}</Table.Td>
                  <Table.Td ta="right">{r.routesChangedByEvents}</Table.Td>
                  <Table.Td ta="right">{r.roadEvents}</Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </DataTable>
        </Stack>
      )}
    </DataState>
  );
}
