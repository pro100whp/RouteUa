import type { KeyboardEvent, MouseEvent } from 'react';

// Рядок таблиці, який відкриває деталі: мишею або клавішею Enter.
export const rowProps = (onOpen: () => void) => ({
  'data-clickable': true,
  tabIndex: 0,
  onClick: (event: MouseEvent<HTMLElement>) => {
    // Виділення тексту (скопіювати телефон) і кліки по меню «⋯» у порталі — не відкриття
    if (window.getSelection()?.toString() || !event.currentTarget.contains(event.target as Node)) return;
    onOpen();
  },
  onKeyDown: (event: KeyboardEvent<HTMLElement>) => {
    if (event.key === 'Enter' && event.target === event.currentTarget) onOpen();
  },
});
