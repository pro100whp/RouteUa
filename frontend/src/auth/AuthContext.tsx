import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { api, setUnauthorizedHandler, tokenStorage } from '../api/client';
import type { CurrentUser, LoginResponse } from '../api/types';

// Стан входу: хто увійшов, і функції входу/виходу. Доступний будь-якому компоненту через useAuth().
interface AuthState {
  user: CurrentUser | null;
  isLoading: boolean; // перевіряємо збережений токен при старті
  login: (login: string, password: string) => Promise<CurrentUser>;
  logout: () => void;
}

const AuthContext = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<CurrentUser | null>(null);
  const [isLoading, setIsLoading] = useState(() => tokenStorage.get() !== null);

  const logout = useCallback(() => {
    tokenStorage.clear();
    setUser(null);
  }, []);

  // Якщо API відповів 401 (токен прострочений) — виходимо; RequireAuth сам переведе на /login.
  useEffect(() => setUnauthorizedHandler(logout), [logout]);

  // При відкритті сторінки: якщо токен уже збережено — дізнаємось, чий він (GET /api/me).
  useEffect(() => {
    if (!tokenStorage.get()) return;
    api<CurrentUser>('/api/me')
      .then(setUser)
      .catch(() => tokenStorage.clear())
      .finally(() => setIsLoading(false));
  }, []);

  const login = useCallback(async (loginName: string, password: string) => {
    const response = await api<LoginResponse>('/api/auth/login', {
      method: 'POST',
      body: { login: loginName, password },
    });
    tokenStorage.set(response.token);
    setUser(response.user);
    return response.user;
  }, []);

  return <AuthContext.Provider value={{ user, isLoading, login, logout }}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthState {
  const context = useContext(AuthContext);
  if (!context) throw new Error('useAuth потрібно викликати всередині AuthProvider');
  return context;
}
