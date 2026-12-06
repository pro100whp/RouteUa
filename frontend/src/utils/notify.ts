import { notifications } from '@mantine/notifications';
import { errorText } from '../api/client';

// Короткі спливаючі повідомлення про результат дії.

export function notifySuccess(message: string) {
  notifications.show({ color: 'green', message });
}

export function notifyError(error: unknown) {
  notifications.show({ color: 'red', title: 'Помилка', message: errorText(error), autoClose: 8000 });
}
