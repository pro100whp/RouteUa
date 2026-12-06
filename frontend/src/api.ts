// Базова адреса бекенду: з .env (VITE_API_URL) або локальний порт RouteUa.Api за замовчуванням.
export const API_URL = import.meta.env.VITE_API_URL ?? 'http://localhost:5080';

export interface HealthResponse {
  status: string;
}

// Запит до GET /api/health — перевірка, що бекенд запущений.
export async function getHealth(): Promise<HealthResponse> {
  const response = await fetch(`${API_URL}/api/health`);
  if (!response.ok) {
    throw new Error(`Сервер відповів з помилкою ${response.status}`);
  }
  return response.json();
}
