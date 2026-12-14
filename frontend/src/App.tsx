import { Outlet, Route, Routes } from 'react-router';
import { RequireAuth } from './auth/RequireAuth';
import { Roles } from './auth/roles';
import { ErrorBoundary } from './components/ErrorBoundary';
import { CourierLayout } from './layouts/CourierLayout';
import { OfficeLayout } from './layouts/OfficeLayout';
import { AddressesPage } from './pages/customers/AddressesPage';
import { CustomersPage } from './pages/customers/CustomersPage';
import { CouriersPage } from './pages/directories/CouriersPage';
import { ProductsPage } from './pages/directories/ProductsPage';
import { VehiclesPage } from './pages/directories/VehiclesPage';
import { LoginPage } from './pages/LoginPage';
import { ImportPage } from './pages/orders/ImportPage';
import { OrdersPage } from './pages/orders/OrdersPage';
import { PlanningPage } from './pages/planning/PlanningPage';
import { SettingsPage } from './pages/settings/SettingsPage';
import { CourierHomePage } from './pages/courier/CourierHomePage';
import { NotFoundPage } from './pages/StubPages';
import { TelegramChannelsPage } from './pages/admin/TelegramChannelsPage';
import { RoadEventsPage } from './pages/roadEvents/RoadEventsPage';
import { OutagesPage } from './pages/outages/OutagesPage';
import { TodayPage } from './pages/today/TodayPage';
import { ReportsPage } from './pages/reports/ReportsPage';
import { PayoutsPage } from './pages/reports/PayoutsPage';
import { RecurringOrdersPage } from './pages/recurring/RecurringOrdersPage';
import { NotificationsPage } from './pages/notifications/NotificationsPage';
import { HelpPage } from './pages/help/HelpPage';
import { TrackingPage } from './pages/tracking/TrackingPage';

const office = [Roles.Owner, Roles.Dispatcher];

// Маршрути застосунку. Кожна гілка захищена RequireAuth зі списком ролей, яким вона доступна.
export default function App() {
  return (
    <ErrorBoundary>
    <Routes>
      {/* Два входи з окремими сесіями (auth/area.ts): офіс і кур'єр */}
      <Route path="/login" element={<LoginPage />} />
      <Route path="/courier/login" element={<LoginPage />} />
      {/* Публічна сторінка замовлення для клієнта — без входу */}
      <Route path="/t/:token" element={<TrackingPage />} />

      {/* Диспетчер, власник і адмін платформи: бокове меню (пункти залежать від ролі) */}
      <Route
        element={
          <RequireAuth roles={[...office, Roles.PlatformAdmin]}>
            <OfficeLayout />
          </RequireAuth>
        }
      >
        {/* Дорожні події — спільні для платформи */}
        <Route path="help" element={<HelpPage />} />
        <Route path="road-events" element={<RoadEventsPage />} />
        {/* Адмін платформи: Telegram-канали */}
        <Route path="admin" element={<RequireAuth roles={[Roles.PlatformAdmin]}><TelegramChannelsPage /></RequireAuth>} />

        {/* Дані бізнесу — диспетчер і власник */}
        <Route element={<RequireAuth roles={office}><Outlet /></RequireAuth>}>
          <Route index element={<TodayPage />} />
          <Route path="orders" element={<OrdersPage />} />
          <Route path="orders/import" element={<ImportPage />} />
          <Route path="planning" element={<PlanningPage />} />
          <Route path="recurring-orders" element={<RecurringOrdersPage />} />
          <Route path="notifications" element={<NotificationsPage />} />
          <Route path="outages" element={<OutagesPage />} />
          <Route path="customers" element={<CustomersPage />} />
          <Route path="addresses" element={<AddressesPage />} />
          <Route path="reports" element={<ReportsPage />} />
          <Route path="payouts" element={<PayoutsPage />} />
          {/* Довідники бізнесу — лише власник */}
          <Route element={<RequireAuth roles={[Roles.Owner]}><Outlet /></RequireAuth>}>
            <Route path="couriers" element={<CouriersPage />} />
            <Route path="vehicles" element={<VehiclesPage />} />
            <Route path="products" element={<ProductsPage />} />
            <Route path="settings" element={<SettingsPage />} />
          </Route>
        </Route>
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
    </ErrorBoundary>
  );
}
