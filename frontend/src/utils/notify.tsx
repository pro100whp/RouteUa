import { Anchor } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { Link } from 'react-router';
import { errorText } from '../api/client';

const AutoCloseMs = 3000;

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
