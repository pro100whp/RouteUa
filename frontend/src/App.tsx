import { Route, Routes } from 'react-router';
import { RequireAuth } from './auth/RequireAuth';
import { Roles } from './auth/roles';
import { CourierLayout } from './layouts/CourierLayout';
import { OfficeLayout } from './layouts/OfficeLayout';
import { LoginPage } from './pages/LoginPage';
import { AdminHomePage, CourierHomePage, NotFoundPage } from './pages/StubPages';
import { TodayPage } from './pages/TodayPage';

const office = [Roles.Owner, Roles.Dispatcher];

// Маршрути застосунку. Кожна гілка захищена RequireAuth зі списком ролей, яким вона доступна.
export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />

      {/* Диспетчер і власник: бокове меню */}
      <Route
        element={
          <RequireAuth roles={office}>
            <OfficeLayout />
          </RequireAuth>
        }
      >
        <Route index element={<TodayPage />} />
      </Route>

      {/* Адмін платформи */}
      <Route
        path="/admin"
        element={
          <RequireAuth roles={[Roles.PlatformAdmin]}>
            <CourierLayout />
          </RequireAuth>
        }
      >
        <Route index element={<AdminHomePage />} />
      </Route>

      {/* Кур'єр: мобільний layout */}
      <Route
        path="/courier"
        element={
          <RequireAuth roles={[Roles.Courier]}>
            <CourierLayout />
          </RequireAuth>
        }
      >
        <Route index element={<CourierHomePage />} />
      </Route>

      <Route path="*" element={<NotFoundPage />} />
    </Routes>
  );
}
