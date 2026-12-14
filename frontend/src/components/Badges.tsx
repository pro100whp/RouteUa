import { Badge, Tooltip } from '@mantine/core';
import { statusView } from '../utils/statuses';

// Кольорові позначки для таблиць: статус замовлення, берег Дніпра, активність запису.

export function StatusBadge({ code, size }: { code: string | null; size?: string }) {
  if (!code) return null;
  const { label, color } = statusView(code);
  return <Badge color={color} size={size} variant={code === 'Cancelled' ? 'outline' : 'light'}>{label}</Badge>;
}

export function BankBadge({ bank }: { bank: string | null }) {
  if (bank === 'Left') return <Badge color="gray" variant="outline">Лівий</Badge>;
  if (bank === 'Right') return <Badge color="gray" variant="light">Правий</Badge>;
  return null;
}

export function ActiveBadge({ isActive }: { isActive: boolean }) {
  return isActive ? <Badge color="green" variant="light">Увімкнено</Badge> : <Badge color="gray" variant="light">Вимкнено</Badge>;
}

// Звідки замовлення: регулярне чи повторна спроба невдалої доставки (звичайні — без позначки).
export function SourceBadge({ source, retryNumber }: { source: string; retryNumber: number }) {
  if (retryNumber > 0) {
    return (
      <Tooltip multiline w={260} label="Минулого разу доставити не вдалося, тому замовлення везуть ще раз. Після 2 повторних спроб система питає диспетчера, що робити далі.">
        <Badge color="orange" variant="light" size="sm">Повторна спроба {retryNumber}</Badge>
      </Tooltip>
    );
  }
  if (source === 'Recurring') {
    return (
      <Tooltip multiline w={260} label="Створено автоматично з шаблону на сторінці «Регулярні замовлення».">
        <Badge color="gray" variant="light" size="sm">Регулярне</Badge>
      </Tooltip>
    );
  }
  return null;
}
