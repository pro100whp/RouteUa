import { BarChart } from '@mantine/charts';
import { Stack, Table } from '@mantine/core';
import type { SavingsReport } from '../../api/types';
import { DataState, DataTable } from '../../components/DataState';
import { Details } from '../../components/Details';
import { StatCard } from '../../components/StatCard';
import { formatDate, formatMoney } from '../../utils/format';
import { ChartCard, Conclusion, StatRow } from './ReportParts';
import { num, shortDate, type ReportFilter } from './reportUtils';
import { emptyReportHint, useReport } from './useReport';

export function SavingsTab({ filter }: { filter: ReportFilter }) {
  const report = useReport<SavingsReport>('savings', filter);
  const data = report.data;
  return (
    <DataState isLoading={report.isLoading} error={report.error} isEmpty={!data || data.rows.length === 0}
      emptyText="За цей період маршрутів немає" emptyHint={emptyReportHint}>
      {data && <Savings data={data} />}
    </DataState>
  );
}

function Savings({ data }: { data: SavingsReport }) {
  const { total } = data;
  const isSaved = total.savedKm >= 0;
  const color = isSaved ? 'teal.7' : 'orange.7';
  return (
    <Stack>
      <Conclusion>
        {isSaved
          ? `Завдяки розумним маршрутам проїхали на ${num(total.savedKm, 0)} км менше (${num(total.savedPercent ?? 0, 0)}%) і зберегли ${formatMoney(total.savedFuelUah)} на пальному.`
          : `Маршрути вийшли на ${num(-total.savedKm, 0)} км довшими, ніж без оптимізації: система дотримувалась вікон клієнтів, графіків світла й рівномірного завантаження.`}
      </Conclusion>
      <StatRow>
        <StatCard label="Менше кілометрів" value={`${num(total.savedKm, 0)} км`} color={color} note={`${num(total.optimizedKm, 0)} км замість ${num(total.naiveKm, 0)} км`}
          hint="Порівнюємо з планом, де замовлення ділять порівну в порядку надходження, не дивлячись на карту." />
        <StatCard label="Менше часу" value={`${num(total.savedHours)} год`} note={`${num(total.optimizedHours)} год замість ${num(total.naiveHours)} год`} />
        <StatCard label="Збережено пального" value={`${num(total.savedFuelLiters)} л`} />
        <StatCard label="Збережено грошей" value={formatMoney(total.savedFuelUah)} color={color} note={`пальне по ${num(data.fuelPricePerLiter, 2)} ₴ за літр`} />
      </StatRow>
      <ChartCard title="Кілометри по днях: без оптимізації і за нашим планом">
        <BarChart
          h={240}
          data={data.rows.map((r) => ({ ...r, day: shortDate(r.date!) }))}
          dataKey="day"
          withLegend
          maxBarWidth={32}
          valueFormatter={(v) => `${num(v)} км`}
          series={[
            { name: 'naiveKm', label: 'Без оптимізації', color: 'gray.5' },
            { name: 'optimizedKm', label: 'За нашим планом', color: 'teal.6' },
          ]}
        />
      </ChartCard>
      <Details>
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Дата</Table.Th><Table.Th ta="right">Км без оптимізації</Table.Th><Table.Th ta="right">Км за планом</Table.Th><Table.Th ta="right">Економія, км</Table.Th>
              <Table.Th ta="right">Год без оптимізації</Table.Th><Table.Th ta="right">Год за планом</Table.Th><Table.Th ta="right">Пальне, л</Table.Th><Table.Th ta="right">Пальне, ₴</Table.Th>
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {[...data.rows, total].map((r) => (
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
      </Details>
    </Stack>
  );
}
