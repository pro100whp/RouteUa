import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { api, isConnectionError, setUnauthorizedHandler, tokenStorage, waitForServer } from '../api/client';
import type { CurrentUser, LoginResponse } from '../api/types';

// Стан входу: хто увійшов, і функції входу/виходу. Доступний будь-якому компоненту через useAuth().
interface AuthState {
  user: CurrentUser | null;
  isLoading: boolean; // перевіряємо збережений токен при старті
  login: (login: string, password: string, onWaiting?: () => void) => Promise<CurrentUser>;
  logout: () => void;
}

const AuthContext = createContext<AuthState | null>(null);

// Дані користувача з останнього входу — щоб застосунок кур'єра (PWA) відкривався без інтернету.
const USER_KEY = 'routeua.user';
// Маршрут кур'єра, збережений для роботи офлайн (див. pages/courier/courierCache.ts) — стираємо при виході.
const COURIER_CACHE_KEY = 'routeua.courier.today';

function readSavedUser(): CurrentUser | null {
  try {
    return JSON.parse(localStorage.getItem(USER_KEY) ?? 'null') as CurrentUser | null;
  } catch {
    return null;
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  // Немає інтернету (телефон кур'єра) — одразу беремо користувача з останнього входу, сервер не питаємо.
  const [offlineUser] = useState(() => (tokenStorage.get() && !navigator.onLine ? readSavedUser() : null));
  const [user, setUser] = useState<CurrentUser | null>(offlineUser);
  const [isLoading, setIsLoading] = useState(() => tokenStorage.get() !== null && offlineUser === null);

  const remember = useCallback((current: CurrentUser) => {
    localStorage.setItem(USER_KEY, JSON.stringify(current));
    setUser(current);
  }, []);

  const logout = useCallback(() => {
    tokenStorage.clear();
    localStorage.removeItem(USER_KEY);
    localStorage.removeItem(COURIER_CACHE_KEY);
    setUser(null);
  }, []);

  // Якщо API відповів 401 (токен прострочений) — виходимо; RequireAuth сам переведе на /login.
  useEffect(() => setUnauthorizedHandler(logout), [logout]);

  // При відкритті сторінки: якщо токен уже збережено — дізнаємось, чий він (GET /api/me).
  // Сервер може ще запускатися — чекаємо до 30 с. Токен стираємо лише тоді, коли сервер його відхилив.
  // Якщо є користувач з останнього входу, не чекаємо: сервер недоступний (телефон без зв'язку з ним) — працюємо з ним.
  useEffect(() => {
    if (!tokenStorage.get() || offlineUser) return;
    const saved = readSavedUser();
    const me = () => api<CurrentUser>('/api/me');
    (saved ? me() : waitForServer(me))
      .then(remember)
      .catch((error) => {
        if (!isConnectionError(error)) tokenStorage.clear();
        else if (saved) setUser(saved);
      })
      .finally(() => setIsLoading(false));
  }, [remember, offlineUser]);

  const login = useCallback(async (loginName: string, password: string, onWaiting?: () => void) => {
    const response = await waitForServer(
      () => api<LoginResponse>('/api/auth/login', { method: 'POST', body: { login: loginName, password } }),
      onWaiting,
    );
    tokenStorage.set(response.token);
    remember(response.user);
    return response.user;
  }, [remember]);

  return <AuthContext.Provider value={{ user, isLoading, login, logout }}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthState {
  const context = useContext(AuthContext);
  if (!context) throw new Error('useAuth потрібно викликати всередині AuthProvider');
  return context;
}
