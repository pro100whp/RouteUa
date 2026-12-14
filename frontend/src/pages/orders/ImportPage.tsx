import { useState } from 'react';
import { useNavigate } from 'react-router';
import { Alert, Badge, Button, FileInput, Group, List, Paper, Stack, Stepper, Table, Text } from '@mantine/core';
import { IconDownload, IconFileSpreadsheet, IconUpload } from '@tabler/icons-react';
import { api, downloadFile } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { ImportPreview, ImportResult, ImportRow } from '../../api/types';
import { DataTable } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';
import { formatDate, formatWindow, plural } from '../../utils/format';
import { notifyError } from '../../utils/notify';

// Майстер імпорту замовлень: 1) файл → 2) перевірка рядків → 3) підсумок.
export function ImportPage() {
  const [step, setStep] = useState(0);
  const [file, setFile] = useState<File | null>(null);
  const [preview, setPreview] = useState<ImportPreview | null>(null);
  const [result, setResult] = useState<ImportResult | null>(null);

  const check = useApiMutation(
    (selected: File) => {
      const data = new FormData();
      data.append('file', selected);
      return api<ImportPreview>('/api/orders/import/preview', { method: 'POST', body: data });
    },
    { invalidate: [], success: (p) => (p.errorCount > 0 ? `Файл перевірено: ${p.validCount} рядків готові, ${p.errorCount} — з помилками.` : `Файл перевірено: усі ${p.validCount} рядків готові.`), onSuccess: (p) => { setPreview(p); setStep(1); } },
  );

  const commit = useApiMutation(
    (rows: ImportRow[]) => api<ImportResult>('/api/orders/import/commit', { method: 'POST', body: { rows } }),
    { invalidate: ['orders', 'customers', 'addresses'], success: (r) => `Завантажено замовлень: ${r.createdOrders}.`, onSuccess: (r) => { setResult(r); setStep(2); } },
  );

  const firstDate = preview?.rows.filter((r) => r.errors.length === 0 && r.deliveryDate).map((r) => r.deliveryDate!).sort()[0] ?? null;
  const restart = () => { setStep(0); setFile(null); setPreview(null); setResult(null); };

  return (
    <>
      <PageHeader title="Імпорт замовлень" />
      <Stepper active={step} allowNextStepsSelect={false}>
        <Stepper.Step label="Файл" description="Excel або CSV">
          <FileStep file={file} onFile={setFile} isLoading={check.isPending} onCheck={() => file && check.mutate(file)} />
        </Stepper.Step>
        <Stepper.Step label="Перевірка" description="Помилки й попередження">
          {preview && (
            <PreviewStep
              preview={preview}
              isLoading={commit.isPending}
              onBack={() => setStep(0)}
              onCommit={() => commit.mutate(preview.rows.filter((r) => r.errors.length === 0))}
            />
          )}
        </Stepper.Step>
        <Stepper.Step label="Готово" description="Підсумок">
          {result && <ResultStep result={result} firstDate={firstDate} onRestart={restart} />}
        </Stepper.Step>
      </Stepper>
    </>
  );
}

function FileStep({ file, onFile, isLoading, onCheck }: {
  file: File | null;
  onFile: (file: File | null) => void;
  isLoading: boolean;
  onCheck: () => void;
}) {
  const downloadTemplate = () => downloadFile('/api/orders/import/template', 'routeua-orders-template.xlsx').catch(notifyError);

  return (
    <Paper withBorder p="lg" mt="md" maw={640}>
      <Stack>
        <Text size="sm">
          Завантажте шаблон, заповніть аркуш «Замовлення» (один рядок — одне замовлення, кількість товарів — у зелених колонках)
          і виберіть файл. Підтримуються .xlsx і .csv.
        </Text>
        <Group>
          <Button variant="light" leftSection={<IconDownload size={16} />} onClick={downloadTemplate}>Завантажити шаблон</Button>
        </Group>
        <FileInput
          label="Файл із замовленнями"
          placeholder="Виберіть файл"
          accept=".xlsx,.csv"
          leftSection={<IconFileSpreadsheet size={16} />}
          clearable
          value={file}
          onChange={onFile}
        />
        <Group justify="flex-end">
          <Button leftSection={<IconUpload size={16} />} disabled={!file} loading={isLoading} onClick={onCheck}>Перевірити</Button>
        </Group>
      </Stack>
    </Paper>
  );
}

function PreviewStep({ preview, isLoading, onBack, onCommit }: {
  preview: ImportPreview;
  isLoading: boolean;
  onBack: () => void;
  onCommit: () => void;
}) {
  return (
    <Stack mt="md">
      {preview.fileErrors.length > 0 && (
        <Alert color="red" title="Цей файл завантажити не можна">
          <List size="sm">{preview.fileErrors.map((e) => <List.Item key={e}>{e}</List.Item>)}</List>
        </Alert>
      )}
      {preview.errorCount > 0 && (
        <Alert color="orange" title="Рядки з помилками не завантажаться">
          Причина — в останній колонці. Виправте файл і перевірте ще раз або завантажте лише готові рядки, а решту додайте вручну.
        </Alert>
      )}
      <Group>
        <Badge color="green" size="lg" variant="light">Готові до завантаження: {preview.validCount}</Badge>
        <Badge color="red" size="lg" variant="light">З помилками: {preview.errorCount}</Badge>
      </Group>
      {preview.rows.length > 0 && (
        <DataTable>
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Рядок</Table.Th>
              <Table.Th>Дата</Table.Th>
              <Table.Th>Клієнт</Table.Th>
              <Table.Th>Адреса</Table.Th>
              <Table.Th>Вікно</Table.Th>
              <Table.Th>Товари</Table.Th>
              <Table.Th>Зауваження</Table.Th>
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {preview.rows.map((row) => <PreviewRow key={row.rowNumber} row={row} />)}
          </Table.Tbody>
        </DataTable>
      )}
      <Group justify="space-between">
        <Button variant="default" onClick={onBack}>Назад</Button>
        <Button disabled={preview.validCount === 0} loading={isLoading} onClick={onCommit}>
          Завантажити {preview.validCount} {plural(preview.validCount, 'замовлення', 'замовлення', 'замовлень')}
        </Button>
      </Group>
    </Stack>
  );
}

// Рядок попереднього перегляду: червоний — буде пропущено, жовтий — імпортується з попередженням.
function PreviewRow({ row }: { row: ImportRow }) {
  const background = row.errors.length ? 'var(--mantine-color-red-light)' : row.warnings.length ? 'var(--mantine-color-yellow-light)' : undefined;
  return (
    <Table.Tr style={{ background }}>
      <Table.Td>{row.rowNumber}</Table.Td>
      <Table.Td>{row.deliveryDate ? formatDate(row.deliveryDate) : '—'}</Table.Td>
      <Table.Td>
        <Text size="sm">{row.customerName ?? '—'}</Text>
        <Text size="xs" c="dimmed">{row.phone}</Text>
      </Table.Td>
      <Table.Td>
        {row.street}, {row.house}
        {row.apartment ? `, кв. ${row.apartment}` : ''}
      </Table.Td>
      <Table.Td>{formatWindow(row.windowFrom, row.windowTo) || '—'}</Table.Td>
      <Table.Td>{row.items.map((i) => `${i.productName} × ${i.quantity}`).join(', ')}</Table.Td>
      <Table.Td>
        {row.errors.map((e) => <Text key={e} size="xs" c="red">{e}</Text>)}
        {row.warnings.map((w) => <Text key={w} size="xs" c="yellow">{w}</Text>)}
      </Table.Td>
    </Table.Tr>
  );
}

// firstDate — найближча дата із завантаженого файлу: на неї й відкриваємо список замовлень.
function ResultStep({ result, firstDate, onRestart }: { result: ImportResult; firstDate: string | null; onRestart: () => void }) {
  const navigate = useNavigate();
  return (
    <Paper withBorder p="lg" mt="md" maw={640}>
      <Stack>
        <List>
          <List.Item>Створено замовлень: <b>{result.createdOrders}</b></List.Item>
          <List.Item>Нових клієнтів: <b>{result.createdCustomers}</b></List.Item>
          <List.Item>Нових будинків: <b>{result.createdAddresses}</b></List.Item>
        </List>
        {result.failed.length > 0 && (
          <Alert color="red" title={`Не завантажено рядків: ${result.failed.length}`}>
            <List size="sm">{result.failed.map((f) => <List.Item key={f.rowNumber}>Рядок {f.rowNumber}: {f.error}</List.Item>)}</List>
          </Alert>
        )}
        <Group>
          <Button onClick={() => navigate(`/orders${firstDate ? `?date=${firstDate}` : ''}`)}>Переглянути замовлення</Button>
          <Button variant="default" onClick={onRestart}>Завантажити ще файл</Button>
        </Group>
      </Stack>
    </Paper>
  );
}
