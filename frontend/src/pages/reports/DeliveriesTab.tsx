import { useState } from 'react';
import { BarChart } from '@mantine/charts';
import { Badge, Group, Pagination, Stack, Table, Text } from '@mantine/core';
import type { DeliveriesReport, DeliveryRow } from '../../api/types';
import { StatusBadge } from '../../components/Badges';
import { DataState, DataTable } from '../../components/DataState';
import { Details } from '../../components/Details';
import { StatCard } from '../../components/StatCard';
import { formatDate, formatWindow } from '../../utils/format';
import { clock } from '../planning/planningUtils';
import { ChartCard, Conclusion, StatRow } from './ReportParts';
import { num, shortDate, type ReportFilter } from './reportUtils';
import { useReport } from './useReport';

export function DeliveriesTab({ filter }: { filter: ReportFilter }) {
  const report = useReport<DeliveriesReport>('deliveries', filter);
  const data = report.data;
  return (
    <DataState isLoading={report.isLoading} error={report.error} isEmpty={!data || data.summary.total === 0}
      emptyText="За цей період замовлень немає" emptyHint="Виберіть довший період або приберіть фільтри.">
      {data && <Deliveries data={data} />}
    </DataState>
  );
}

function Deliveries({ data }: { data: DeliveriesReport }) {
  const { total, delivered, failed, onTime, late } = data.summary;
  const onTimePercent = delivered > 0 ? Math.round((onTime / delivered) * 100) : null;
  const worst = mostLate(data.rows);
  const topReason = data.failReasons[0];
  return (
    <Stack>
      <Conclusion>
        {onTimePercent == null
          ? 'За цей період ще нічого не доставлено.'
          : `${onTimePercent}% доставок — вчасно.${worst ? ` Найбільше запізнень: ${worst.name} (${worst.count}).` : ' Запізнень немає.'}`}
        {topReason && ` Найчастіше не вдається, бо ${failText[topReason.reason] ?? topReason.reason} (${topReason.count}).`}
      </Conclusion>
      <StatRow>
        <StatCard label="Вчасно" value={onTimePercent == null ? '—' : `${onTimePercent}%`} color="teal.7" note={`${onTime} з ${delivered} доставлених`}
          hint="Вчасно — кур'єр приїхав до кінця вікна клієнта. Якщо вікна немає — не пізніше ніж на 30 хвилин від плану." />
        <StatCard label="Доставлено" value={delivered} note={`з ${total} замовлень періоду`} />
        <StatCard label="Із запізненням" value={late} color={late > 0 ? 'orange.7' : undefined} />
        <StatCard label="Не вдалося" value={failed} color={failed > 0 ? 'red.7' : undefined}
          note={data.failReasons.map((r) => `${r.reason} — ${r.count}`).join(', ') || 'невдалих немає'} />
      </StatRow>
      <ChartCard title="Доставки по днях">
        <BarChart
          h={240}
          data={data.days.map((d) => ({ ...d, day: shortDate(d.date) }))}
          dataKey="day"
          type="stacked"
          withLegend
          maxBarWidth={48}
          yAxisProps={{ allowDecimals: false }}
          series={[
            { name: 'onTime', label: 'Вчасно', color: 'teal.6' },
            { name: 'late', label: 'Із запізненням', color: 'orange.5' },
            { name: 'failed', label: 'Не вдалося', color: 'red.6' },
          ]}
        />
      </ChartCard>
      <Details label={`Показати деталі: усі ${data.rows.length} замовлень`}><DeliveryTable rows={data.rows} /></Details>
    </Stack>
  );
}

const failText: Record<string, string> = { відмова: 'клієнт відмовився', 'немає вдома': 'клієнта немає вдома', 'немає доступу': 'немає доступу до будинку' };

// Хто запізнювався найчастіше.
function mostLate(rows: DeliveryRow[]) {
  const counts = new Map<string, number>();
  rows.filter((r) => r.isLate && r.courierName).forEach((r) => counts.set(r.courierName!, (counts.get(r.courierName!) ?? 0) + 1));
  const [first] = [...counts].sort((a, b) => b[1] - a[1]);
  return first ? { name: first[0], count: first[1] } : null;
}

const PAGE_SIZE = 25;

// Замовлення групами «дата · кур'єр» (їх не повторюємо в кожному рядку), по 25 на сторінці.
function DeliveryTable({ rows }: { rows: DeliveryRow[] }) {
  const [page, setPage] = useState(1);
  const pages = Math.ceil(rows.length / PAGE_SIZE);
  const visible = rows.slice((Math.min(page, pages) - 1) * PAGE_SIZE, Math.min(page, pages) * PAGE_SIZE);
  const groupOf = (r: DeliveryRow) => `${formatDate(r.date)} · ${r.courierName ?? 'без кур\'єра'}`;
  return (
    <Stack gap="sm">
      <DataTable>
        <Table.Thead>
          <Table.Tr>
            <Table.Th>№</Table.Th><Table.Th>Клієнт, адреса</Table.Th><Table.Th>Вікно</Table.Th>
            <Table.Th>За планом</Table.Th><Table.Th>Насправді</Table.Th><Table.Th>Результат</Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {visible.map((r, index) => [
            (index === 0 || groupOf(r) !== groupOf(visible[index - 1])) && (
              <Table.Tr key={`group-${r.orderId}`} bg="var(--mantine-color-default-hover)">
                <Table.Td colSpan={6}><Text size="sm" fw={600}>{groupOf(r)}</Text></Table.Td>
              </Table.Tr>
            ),
            <Table.Tr key={r.orderId}>
              <Table.Td>{r.orderId}</Table.Td>
              <Table.Td><Text size="sm">{r.customerName}</Text><Text size="xs" c="dimmed">{r.address}</Text></Table.Td>
              <Table.Td>{formatWindow(r.windowFrom, r.windowTo) || 'будь-коли'}</Table.Td>
              <Table.Td>{clock(r.plannedArrival)}</Table.Td>
              <Table.Td>{clock(r.actualArrival)}</Table.Td>
              <Table.Td>
                <Group gap={4}>
                  <StatusBadge code={r.statusCode} size="sm" />
                  {r.isLate === true && <Badge size="sm" variant="light" color="orange">із запізненням</Badge>}
                  {r.failReason && <Text size="xs" c="dimmed">{r.failReason}</Text>}
                </Group>
              </Table.Td>
            </Table.Tr>,
          ])}
        </Table.Tbody>
      </DataTable>
      {pages > 1 && (
        <Group justify="space-between">
          <Text size="sm" c="dimmed">Сторінка {num(Math.min(page, pages))} з {pages}</Text>
          <Pagination total={pages} value={Math.min(page, pages)} onChange={setPage} size="sm" />
        </Group>
      )}
    </Stack>
  );
}
