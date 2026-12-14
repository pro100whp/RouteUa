// Базовий HTTP-клієнт для RouteUa.Api: додає JWT-токен і перетворює помилки сервера на ApiError.

import { area } from '../auth/area';

export const API_URL = import.meta.env.VITE_API_URL ?? 'http://localhost:5080';

// В офісу й кур'єра різні ключі — сесії не заважають одна одній в одному браузері.
const TOKEN_KEY = `routeua.${area}.token`;

export const tokenStorage = {
  key: TOKEN_KEY,
  get: () => localStorage.getItem(TOKEN_KEY),
  set: (token: string) => localStorage.setItem(TOKEN_KEY, token),
  clear: () => localStorage.removeItem(TOKEN_KEY),
};

// Власний код для «не дочекалися відповіді» (у HTTP це 408 Request Timeout).
const TIMEOUT_STATUS = 408;

// Помилка від API у форматі { error, details } (див. ErrorHandlingMiddleware на бекенді).
// Відмова бізнес-правила ще має canForce («можна все одно зробити») і alternative (що ще можна зробити).
export class ApiError extends Error {
  status: number;
  details: string[];
  canForce: boolean;
  alternative: string | null;

  constructor(status: number, message: string, details: string[] = [], canForce = false, alternative: string | null = null) {
    super(message);
    this.status = status;
    this.details = details;
    this.canForce = canForce;
    this.alternative = alternative;
  }
}

// Що робити, коли сервер відповів 401 (токен прострочений) — задає AuthProvider (вийти й піти на /login).
let onUnauthorized: () => void = () => {};
export function setUnauthorizedHandler(handler: () => void) {
  onUnauthorized = handler;
}

// Скільки чекати на відповідь: читання — 30 с; дії (план, оновлення графіків, імпорт) можуть тривати довше.
const READ_TIMEOUT_MS = 30_000;
const ACTION_TIMEOUT_MS = 180_000;

// Виконує запит і повертає Response; помилки HTTP перетворює на ApiError.
async function send(path: string, init: RequestInit = {}): Promise<Response> {
  const headers = new Headers(init.headers);
  const token = tokenStorage.get();
  if (token) headers.set('Authorization', `Bearer ${token}`);
  // Для FormData (завантаження файлів) браузер сам ставить Content-Type з boundary.
  if (init.body && !(init.body instanceof FormData)) headers.set('Content-Type', 'application/json');

  let response: Response;
  try {
    const timeout = !init.method || init.method === 'GET' ? READ_TIMEOUT_MS : ACTION_TIMEOUT_MS;
    response = await fetch(`${API_URL}${path}`, { ...init, headers, signal: AbortSignal.timeout(timeout) });
  } catch (error) {
    if (error instanceof DOMException && error.name === 'TimeoutError')
      throw new ApiError(TIMEOUT_STATUS, 'Сервер надто довго не відповідає. Спробуйте ще раз.');
    throw new ApiError(0, "Немає з'єднання з сервером. Перевірте, що бекенд запущено.");
  }

  if (!response.ok) {
    const body = await response.json().catch(() => null);
    if (response.status === 401 && token && token === tokenStorage.get()) onUnauthorized();
    throw new ApiError(response.status, body?.error ?? `Помилка сервера (${response.status})`, body?.details ?? [], body?.canForce, body?.alternative);
  }
  return response;
}

// JSON-запит. body — об'єкт, який буде серіалізовано (або FormData для файлів).
export async function api<T>(path: string, options: { method?: string; body?: unknown } = {}): Promise<T> {
  const { method = 'GET', body } = options;
  const response = await send(path, {
    method,
    body: body instanceof FormData ? body : body !== undefined ? JSON.stringify(body) : undefined,
  });
  if (response.status === 204) return undefined as T;
  return response.json() as Promise<T>;
}

// Завантажити файл з API (наприклад, шаблон Excel) і віддати його браузеру як «зберегти файл».
export async function downloadFile(path: string, fallbackName: string) {
  const response = await send(path);
  const blob = await response.blob();
  const disposition = response.headers.get('Content-Disposition') ?? '';
  const match = /filename\*=UTF-8''([^;]+)|filename="?([^";]+)"?/.exec(disposition);
  const fileName = match ? decodeURIComponent(match[1] ?? match[2]) : fallbackName;

  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  URL.revokeObjectURL(url);
}

// Сервер (0) або база даних (503) ще не відповідає — запускається або перезапускається. Такий запит має сенс повторити.
export const isServerUnavailable = (error: unknown) => error instanceof ApiError && (error.status === 0 || error.status === 503);

// Скільки чекати на сервер: повтор кожні 3 с, але не довше 30 с.
export const SERVER_RETRY_DELAY_MS = 3000;
export const SERVER_RETRY_COUNT = 10;

// Виконує запит; якщо сервер ще не відповідає — повторює (onWaiting — щоб показати «Чекаємо на сервер…»).
export async function waitForServer<T>(request: () => Promise<T>, onWaiting?: () => void): Promise<T> {
  for (let attempt = 0; ; attempt++) {
    try {
      return await request();
    } catch (error) {
      if (!isServerUnavailable(error) || attempt >= SERVER_RETRY_COUNT) throw error;
      onWaiting?.();
      await new Promise((resolve) => setTimeout(resolve, SERVER_RETRY_DELAY_MS));
    }
  }
}

// Текст помилки для показу користувачу (з деталями валідації, якщо є).
export function errorText(error: unknown): string {
  if (error instanceof ApiError) {
    return error.details.length ? `${error.message} ${error.details.join(' ')}` : error.message;
  }
  return 'Сталася неочікувана помилка.';
}
