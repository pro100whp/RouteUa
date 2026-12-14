import type { RoadEventStatus, Severity } from '../../api/types';

// Підписи й кольори статусів, серйозності та результатів обробки постів.

export const statusLabels: Record<RoadEventStatus, string> = {
  New: 'Нова',
  Confirmed: 'Підтверджена',
  Rejected: 'Відхилена',
  Finished: 'Завершена',
};

export const statusColors: Record<RoadEventStatus, string> = {
  New: 'blue',
  Confirmed: 'green',
  Rejected: 'gray',
  Finished: 'dark',
};

export const severityLabels: Record<Severity, string> = {
  High: 'висока — проїзду немає',
  Medium: 'середня — рух ускладнено',
  Low: 'низька — невеликі затримки',
};

export const severityColors: Record<Severity, string> = { High: 'red', Medium: 'orange', Low: 'yellow' };

// TelegramPosts.Status
export const postStatusLabels: Record<string, string> = {
  New: 'Чекає обробки',
  Skipped: 'Пропущено: немає слів про дороги',
  Relevant: 'Подія',
  Irrelevant: 'Не про рух',
  Failed: 'Не вдалося розібрати',
};

export const postStatusColors: Record<string, string> = {
  New: 'blue',
  Skipped: 'gray',
  Relevant: 'green',
  Irrelevant: 'yellow',
  Failed: 'red',
};

// Посилання на пост: справжнє (https://t.me/…) чи позначка «тестовий пост».
export const isLink = (url: string | null) => !!url && url.startsWith('http');
