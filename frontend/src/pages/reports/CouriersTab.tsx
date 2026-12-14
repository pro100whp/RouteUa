import { BarChart } from '@mantine/charts';
import { Group, Stack, Table } from '@mantine/core';
import type { CouriersReport } from '../../api/types';
import { CourierAvatar } from '../../components/CourierAvatar';
import { DataState, DataTable } from '../../components/DataState';
import { Details } from '../../components/Details';
import { StatCard } from '../../components/StatCard';
import { formatMoney } from '../../utils/format';
import { ChartCard, Conclusion, StatRow } from './ReportParts';
import { num, type ReportFilter } from './reportUtils';
import { emptyReportHint, useReport } from './useReport';

export function CouriersTab({ filter }: { filter: ReportFilter }) {
  const report = useReport<CouriersReport>('couriers', filter);
  const data = report.data;
  return (
    <DataState isLoading={report.isLoading} error={report.error} isEmpty={!data || data.rows.length === 0}
      emptyText="За цей період завершених маршрутів немає" emptyHint={emptyReportHint}>
      {data && <Couriers data={data} />}
    </DataState>
  );
}

function Couriers({ data }: { data: CouriersReport }) {
  const { rows, total } = data;
  const best = [...rows].sort((a, b) => b.deliveries - a.deliveries)[0];
  const usage = rows.map((r) => r.shiftUsagePercent);
  const spread = Math.max(...usage) - Math.min(...usage);
  return (
    <Stack>
      <Conclusion>
        Найбільше доставок: {best.courierName} ({best.deliveries}).{' '}
        {rows.length > 1 && (spread <= 15
          ? `День ділиться справедливо: завантаження кур'єрів відрізняється лише на ${spread}%.`
          : `Завантаження нерівне: різниця між кур'єрами — ${spread}%.`)}
      </Conclusion>
      <StatRow>
        <StatCard label="Доставок" value={total.deliveries} note={total.failed > 0 ? `ще ${total.failed} не вдалося` : 'невдалих немає'} />
        <StatCard label="Проїхали" value={`${num(total.km, 0)} км`} note={`маршрутів: ${total.routes}`} />
        <StatCard label="У роботі" value={`${num(total.hours, 0)} год`} note={`${total.shiftUsagePercent}% часу змін`}
          hint="Скільки часу кур'єри справді їздили й обслуговували клієнтів. Відсоток — від тривалості їхніх змін." />
        <StatCard label="Нараховано" value={formatMoney(total.payout)} />
      </StatRow>
      <ChartCard title="Доставки кожного кур'єра">
        <BarChart
          h={Math.max(140, rows.length * 46 + 60)}
          data={rows}
          dataKey="courierName"
          orientation="vertical"
          yAxisProps={{ width: 130 }}
          type="stacked"
          withLegend
          maxBarWidth={24}
          series={[
            { name: 'deliveries', label: 'Доставлено', color: 'teal.6' },
            { name: 'failed', label: 'Не вдалося', color: 'red.6' },
          ]}
        />
      </ChartCard>
      <Details>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Кур'єр</Table.Th><Table.Th ta="right">Маршрути</Table.Th><Table.Th ta="right">Км</Table.Th><Table.Th ta="right">Години</Table.Th>
              <Table.Th ta="right">Доставки</Table.Th><Table.Th ta="right">Не вдалося</Table.Th><Table.Th ta="right">Нараховано</Table.Th><Table.Th ta="right">Завантаження зміни</Table.Th>
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {[...rows, total].map((r) => (
              <Table.Tr key={r.courierId ?? 'total'} fw={r.courierId === null ? 700 : undefined}>
                <Table.Td>
                  <Group gap="xs" wrap="nowrap">
                    {r.courierId !== null && <CourierAvatar courierId={r.courierId} name={r.courierName} size={24} />}
                    {r.courierName}
                  </Group>
                </Table.Td>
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
      </Details>
    </Stack>
  );
}
