import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { api, ApiError, isServerUnavailable, setUnauthorizedHandler, tokenStorage, waitForServer } from '../api/client';
import type { CurrentUser, LoginResponse } from '../api/types';
import { area, isRoleAllowed } from './area';

// Стан входу: хто увійшов, і функції входу/виходу. Доступний будь-якому компоненту через useAuth().
interface AuthState {
  user: CurrentUser | null;
  isLoading: boolean; // перевіряємо збережений токен при старті
  sessionExpired: boolean; // сервер відхилив токен — на сторінці входу пояснюємо чому
  // Вхід у поточну частину (офіс / кур'єр). Роль не для цієї частини — WrongAreaError, токен не зберігається.
  login: (login: string, password: string, onWaiting?: () => void) => Promise<CurrentUser>;
  logout: () => void;
}

// Логін правильний, але роль працює в іншій частині застосунку.
export class WrongAreaError extends Error {}

const AuthContext = createContext<AuthState | null>(null);

// Дані користувача з останнього входу — щоб застосунок кур'єра (PWA) відкривався без інтернету.
const USER_KEY = `routeua.${area}.user`;
// Маршрут кур'єра, збережений для роботи офлайн (див. pages/courier/courierCache.ts) — стираємо при виході кур'єра.
const COURIER_CACHE_KEY = 'routeua.courier.today';

// Спільні ключі з часів однієї сесії на весь браузер — більше не потрібні.
localStorage.removeItem('routeua.token');
localStorage.removeItem('routeua.user');

function readSavedUser(): CurrentUser | null {
  try {
    return JSON.parse(localStorage.getItem(USER_KEY) ?? 'null') as CurrentUser | null;
  } catch {
    return null;
  }
}

// Сервер каже, що токен чи користувач недійсні (наприклад, базу даних створено заново).
const isRejected = (error: unknown) => error instanceof ApiError && [401, 403, 404].includes(error.status);

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  // Немає інтернету (телефон кур'єра) — одразу беремо користувача з останнього входу, сервер не питаємо.
  const [offlineUser] = useState(() => (tokenStorage.get() && !navigator.onLine ? readSavedUser() : null));
  const [user, setUser] = useState<CurrentUser | null>(offlineUser);
  const [isLoading, setIsLoading] = useState(() => tokenStorage.get() !== null && offlineUser === null);
  const [sessionExpired, setSessionExpired] = useState(false);

  const remember = useCallback((current: CurrentUser) => {
    localStorage.setItem(USER_KEY, JSON.stringify(current));
    setUser(current);
  }, []);

  const logout = useCallback(() => {
    tokenStorage.clear();
    localStorage.removeItem(USER_KEY);
    if (area === 'courier') localStorage.removeItem(COURIER_CACHE_KEY);
    setUser(null);
    queryClient.clear(); // наступний користувач не має бачити чужих даних
  }, [queryClient]);

  const expire = useCallback(() => {
    logout();
    setSessionExpired(true);
  }, [logout]);

  // Якщо API відповів 401 (токен прострочений) — виходимо; RequireAuth сам переведе на сторінку входу.
  useEffect(() => setUnauthorizedHandler(expire), [expire]);

  // При відкритті сторінки: якщо токен уже збережено — дізнаємось, чий він (GET /api/me).
  // Сервер може ще запускатися — чекаємо до 30 с. Токен стираємо лише тоді, коли сервер його відхилив.
  // Якщо є користувач з останнього входу, не чекаємо: сервер недоступний (телефон без зв'язку з ним) — працюємо з ним.
  useEffect(() => {
    if (!tokenStorage.get() || offlineUser) return;
    const saved = readSavedUser();
    const me = () => api<CurrentUser>('/api/me');
    (saved ? me() : waitForServer(me))
      .then((current) => (isRoleAllowed(current.role) ? remember(current) : logout()))
      .catch((error) => {
        if (isRejected(error)) expire();
        else if (saved && isServerUnavailable(error)) setUser(saved);
      })
      .finally(() => setIsLoading(false));
  }, [remember, logout, expire, offlineUser]);

  // Інша вкладка цієї ж частини вийшла або увійшла іншим користувачем — робимо те саме тут.
  // Вкладки другої частини пишуть в інші ключі, тож на них це не впливає.
  useEffect(() => {
    const onStorage = (event: StorageEvent) => {
      if (event.key !== tokenStorage.key) return;
      if (event.newValue) window.location.reload();
      else setUser(null);
    };
    window.addEventListener('storage', onStorage);
    return () => window.removeEventListener('storage', onStorage);
  }, []);

  const login = useCallback(async (loginName: string, password: string, onWaiting?: () => void) => {
    const response = await waitForServer(
      () => api<LoginResponse>('/api/auth/login', { method: 'POST', body: { login: loginName, password } }),
      onWaiting,
    );
    if (!isRoleAllowed(response.user.role)) throw new WrongAreaError();
    queryClient.clear();
    tokenStorage.set(response.token);
    setSessionExpired(false);
    remember(response.user);
    return response.user;
  }, [remember, queryClient]);

  return <AuthContext.Provider value={{ user, isLoading, sessionExpired, login, logout }}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthState {
  const context = useContext(AuthContext);
  if (!context) throw new Error('useAuth потрібно викликати всередині AuthProvider');
  return context;
}
