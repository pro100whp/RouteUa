import { Anchor } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { Link } from 'react-router';
import { errorText } from '../api/client';

// Короткі спливаючі повідомлення — лише у відповідь на дію користувача (успіх/помилка), зникають за 3 с
// (поки курсор на повідомленні, воно не зникає — встигнете натиснути посилання).
const AutoCloseMs = 3000;

// Повідомлення про успіх може мати посилання на результат: «Створено 1 замовлення… → Переглянути».
export interface SuccessMessage {
  text: string;
  link?: { to: string; label: string };
}

export function notifySuccess(message: string | SuccessMessage) {
  const { text, link } = typeof message === 'string' ? { text: message } : message;
  notifications.show({
    color: 'green',
    autoClose: AutoCloseMs,
    message: link ? <>{text} <Anchor component={Link} to={link.to} size="sm">{link.label} →</Anchor></> : text,
  });
}

export function notifyError(error: unknown) {
  notifications.show({ color: 'red', title: 'Помилка', message: errorText(error), autoClose: AutoCloseMs });
}
