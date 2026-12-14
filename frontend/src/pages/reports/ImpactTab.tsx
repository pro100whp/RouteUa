import { BarChart } from '@mantine/charts';
import { Stack, Table } from '@mantine/core';
import type { ImpactReport } from '../../api/types';
import { DataState, DataTable } from '../../components/DataState';
import { Details } from '../../components/Details';
import { StatCard } from '../../components/StatCard';
import { formatDate, plural } from '../../utils/format';
import { ChartCard, Conclusion, StatRow } from './ReportParts';
import { shortDate, type ReportFilter } from './reportUtils';
import { emptyReportHint, useReport } from './useReport';

export function ImpactTab({ filter }: { filter: ReportFilter }) {
  const report = useReport<ImpactReport>('impact', filter);
  const data = report.data;
  return (
    <DataState isLoading={report.isLoading} error={report.error} isEmpty={!data || data.rows.length === 0}
      emptyText="Світло й дороги на маршрути не вплинули" emptyHint={emptyReportHint}>
      {data && <Impact data={data} />}
    </DataState>
  );
}

const orders = (n: number) => `${n} ${plural(n, 'замовлення', 'замовлення', 'замовлень')}`;

function Impact({ data }: { data: ImpactReport }) {
  const { total } = data;
  return (
    <Stack>
      <Conclusion>
        {total.movedByOutage + total.notPlacedByOutage > 0
          ? `Через відключення світла ${orders(total.movedByOutage)} поставлено на інший час, ${orders(total.notPlacedByOutage)} не вмістилися в день.`
          : 'Відключення світла на доставку не вплинули.'}{' '}
        {total.routesChangedByEvents > 0 && `Через події на дорогах змінено ${total.routesChangedByEvents} ${plural(total.routesChangedByEvents, 'маршрут', 'маршрути', 'маршрутів')}.`}
      </Conclusion>
      <StatRow>
        <StatCard label="Інший час через світло" value={total.movedByOutage} color="orange.7" hint="Важкі замовлення на високі поверхи, які поставили на години, коли працює ліфт." />
        <StatCard label="Не вмістилися через світло" value={total.notPlacedByOutage} color="red.7" hint="Світла не було весь час, коли кур'єр міг приїхати, тому запропоновано інший день." />
        <StatCard label="Змінено маршрутів" value={total.routesChangedByEvents} note="об'їзд перекритих мостів і доріг" />
        <StatCard label="Подій на дорогах" value={total.roadEvents} note="підтверджених і врахованих" />
      </StatRow>
      <ChartCard title="Вплив по днях">
        <BarChart
          h={240}
          data={data.rows.map((r) => ({ ...r, day: shortDate(r.date!) }))}
          dataKey="day"
          withLegend
          maxBarWidth={28}
          yAxisProps={{ allowDecimals: false }}
          series={[
            { name: 'movedByOutage', label: 'Інший час (світло)', color: 'orange.5' },
            { name: 'notPlacedByOutage', label: 'Не вмістилися (світло)', color: 'red.6' },
            { name: 'routesChangedByEvents', label: 'Змінено маршрутів (дороги)', color: 'indigo.5' },
          ]}
        />
      </ChartCard>
      <Details>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Дата</Table.Th><Table.Th ta="right">Інший час через світло</Table.Th><Table.Th ta="right">Не вмістилися через світло</Table.Th>
              <Table.Th ta="right">Змінено маршрутів</Table.Th><Table.Th ta="right">Подій на дорогах</Table.Th>
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {[...data.rows, total].map((r) => (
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
      </Details>
    </Stack>
  );
}
