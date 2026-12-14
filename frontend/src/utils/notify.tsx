import { Anchor } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { Link } from 'react-router';
import { errorText } from '../api/client';

// Короткі спливаючі повідомлення про результат дії.

// Повідомлення про успіх може мати посилання на результат: «Створено 1 замовлення… → Переглянути».
export interface SuccessMessage {
  text: string;
  link?: { to: string; label: string };
}

export function notifySuccess(message: string | SuccessMessage) {
  const { text, link } = typeof message === 'string' ? { text: message } : message;
  notifications.show({
    color: 'green',
    autoClose: link ? 10_000 : undefined,
    message: link ? <>{text} <Anchor component={Link} to={link.to} size="sm">{link.label} →</Anchor></> : text,
  });
}

export function notifyError(error: unknown) {
  notifications.show({ color: 'red', title: 'Помилка', message: errorText(error), autoClose: 8000 });
}
