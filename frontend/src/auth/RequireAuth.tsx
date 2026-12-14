import type { ReactNode } from 'react';
import { Navigate, useLocation } from 'react-router';
import { Center, Loader } from '@mantine/core';
import { useAuth } from './AuthContext';
import { loginPath } from './area';
import { homePathFor } from './roles';

// Захищений маршрут: пускає лише користувачів, що увійшли, і (якщо задано) лише з потрібними ролями.
export function RequireAuth({ roles, children }: { roles?: string[]; children: ReactNode }) {
  const { user, isLoading } = useAuth();
  const location = useLocation();

  if (isLoading) {
    return (
      <Center h="100vh">
        <Loader />
      </Center>
    );
  }
  if (!user) {
    // Запам'ятовуємо, куди хотів потрапити користувач, щоб повернути його туди після входу.
    return <Navigate to={loginPath} replace state={{ from: location.pathname }} />;
  }
  if (roles && !roles.includes(user.role)) {
    return <Navigate to={homePathFor(user.role)} replace />;
  }
  return <>{children}</>;
}
