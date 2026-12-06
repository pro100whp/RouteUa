// Базовий HTTP-клієнт для RouteUa.Api: додає JWT-токен і перетворює помилки сервера на ApiError.

export const API_URL = import.meta.env.VITE_API_URL ?? 'http://localhost:5080';

const TOKEN_KEY = 'routeua.token';

export const tokenStorage = {
  get: () => localStorage.getItem(TOKEN_KEY),
  set: (token: string) => localStorage.setItem(TOKEN_KEY, token),
  clear: () => localStorage.removeItem(TOKEN_KEY),
};

// Помилка від API у форматі { error, details } (див. ErrorHandlingMiddleware на бекенді).
export class ApiError extends Error {
  status: number;
  details: string[];

  constructor(status: number, message: string, details: string[] = []) {
    super(message);
    this.status = status;
    this.details = details;
  }
}

// Що робити, коли сервер відповів 401 (токен прострочений) — задає AuthProvider (вийти й піти на /login).
let onUnauthorized: () => void = () => {};
export function setUnauthorizedHandler(handler: () => void) {
  onUnauthorized = handler;
}

// Виконує запит і повертає Response; помилки HTTP перетворює на ApiError.
async function send(path: string, init: RequestInit = {}): Promise<Response> {
  const headers = new Headers(init.headers);
  const token = tokenStorage.get();
  if (token) headers.set('Authorization', `Bearer ${token}`);
  // Для FormData (завантаження файлів) браузер сам ставить Content-Type з boundary.
  if (init.body && !(init.body instanceof FormData)) headers.set('Content-Type', 'application/json');

  let response: Response;
  try {
    response = await fetch(`${API_URL}${path}`, { ...init, headers });
  } catch {
    throw new ApiError(0, "Немає з'єднання з сервером. Перевірте, що бекенд запущено.");
  }

  if (!response.ok) {
    const body = await response.json().catch(() => null);
    if (response.status === 401 && token) onUnauthorized();
    throw new ApiError(response.status, body?.error ?? `Помилка сервера (${response.status})`, body?.details ?? []);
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

// Текст помилки для показу користувачу (з деталями валідації, якщо є).
export function errorText(error: unknown): string {
  if (error instanceof ApiError) {
    return error.details.length ? `${error.message} ${error.details.join(' ')}` : error.message;
  }
  return 'Сталася неочікувана помилка.';
}
