import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { localStorageColorSchemeManager, MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { DatesProvider } from '@mantine/dates';
import dayjs from 'dayjs';
import 'dayjs/locale/uk';
import '@mantine/core/styles.css';
import '@mantine/notifications/styles.css';
import '@mantine/dates/styles.css';
import '@mantine/charts/styles.css';
import '@mantine/spotlight/styles.css';
import '@fontsource-variable/inter';
import '@fontsource-variable/jetbrains-mono';
import './index.css';
import { isServerUnavailable, SERVER_RETRY_COUNT, SERVER_RETRY_DELAY_MS } from './api/client';
import { AuthProvider } from './auth/AuthContext';
import { area } from './auth/area';
import App from './App.tsx';
import { cssVariables, theme } from './theme';

dayjs.locale('uk');

// Кеш запитів до API (TanStack Query): дані не перезавантажуються при кожному переході між сторінками.
// Якщо сервер ще не запустився — повторюємо запит кожні 3 с (до 30 с), інші помилки показуємо одразу.
const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: (failureCount, error) => isServerUnavailable(error) && failureCount < SERVER_RETRY_COUNT,
      retryDelay: SERVER_RETRY_DELAY_MS,
      refetchOnWindowFocus: false,
    },
  },
});

// Тему кожна частина пам'ятає окремо. Кур'єр за замовчуванням — як у телефоні (вночі темна), офіс — світла.
const colorSchemeManager = localStorageColorSchemeManager({ key: `routeua.${area}.theme` });

// Точка входу: тема Mantine, сповіщення, українська локаль дат, кеш запитів, роутер і стан входу.
createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <MantineProvider theme={theme} cssVariablesResolver={cssVariables} colorSchemeManager={colorSchemeManager} defaultColorScheme={area === 'courier' ? 'auto' : 'light'}>
      <DatesProvider settings={{ locale: 'uk', firstDayOfWeek: 1 }}>
        <QueryClientProvider client={queryClient}>
          <BrowserRouter>
            {/* Усередині роутера — у повідомленнях є посилання */}
            <Notifications position="top-right" autoClose={3000} />
            <AuthProvider>
              <App />
            </AuthProvider>
          </BrowserRouter>
        </QueryClientProvider>
      </DatesProvider>
    </MantineProvider>
  </StrictMode>,
);
