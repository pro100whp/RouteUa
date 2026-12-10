import { Badge } from '@mantine/core';

// Кольорові позначки для таблиць: статус замовлення, берег Дніпра, активність запису.

const statusColors: Record<string, string> = {
  New: 'blue',
  Planned: 'violet',
  InDelivery: 'orange',
  Arrived: 'blue',
  Delivered: 'green',
  Failed: 'red',
  Cancelled: 'gray',
};

export function StatusBadge({ code, name }: { code: string | null; name: string | null }) {
  if (!code) return null;
  return <Badge color={statusColors[code] ?? 'gray'} variant="light">{name ?? code}</Badge>;
}

export function BankBadge({ bank }: { bank: string | null }) {
  if (bank === 'Left') return <Badge color="teal" variant="outline">Лівий</Badge>;
  if (bank === 'Right') return <Badge color="indigo" variant="outline">Правий</Badge>;
  return null;
}

export function ActiveBadge({ isActive }: { isActive: boolean }) {
  return isActive ? <Badge color="green" variant="light">Активний</Badge> : <Badge color="gray" variant="light">Вимкнено</Badge>;
}
