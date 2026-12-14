import type { ReactNode } from 'react';
import type { RouteObject } from 'react-router';
import { LoginPage } from '@/features/auth/LoginPage';
import { NOTIFICATIONS_PATH } from '@/features/notifications/api';
import { NotificationsPage } from '@/features/notifications/NotificationsPage';
import { OverviewPage } from '@/features/overview/OverviewPage';
import { ForcedPasswordChangePage } from '@/features/profile/ForcedPasswordChangePage';
import { ProfilePage } from '@/features/profile/ProfilePage';
import { AssignedToMePage } from '@/features/requests/AssignedToMePage';
import { MyRequestsPage } from '@/features/requests/MyRequestsPage';
import { NewRequestPage } from '@/features/requests/NewRequestPage';
import { RequestDetailPage } from '@/features/requests/RequestDetailPage';
import { UnitRequestsPage } from '@/features/requests/UnitRequestsPage';
import { UserCreatePage } from '@/features/users/UserCreatePage';
import { UserEditPage } from '@/features/users/UserEditPage';
import { UsersPage } from '@/features/users/UsersPage';
import { LOGIN_PATH } from '@/shared/auth/returnTo';
import { AppShell } from './AppShell';
import { FORCED_PASSWORD_PATH, navItems, PROFILE_PATH } from './navigation';
import { ComingSoonPage } from './pages/ComingSoonPage';
import { NotFoundPage } from './pages/NotFoundPage';
import { GuestOnly, RequireAuth } from './RequireAuth';
import { RequirePermission } from './RequirePermission';

/** Menu items whose screen exists; the others still show "Bu ekran hazırlanıyor". */
export const screens: Record<string, ReactNode> = {
  '/taleplerim': <MyRequestsPage />, // spec 0004
  '/talepler/yeni': <NewRequestPage />, // spec 0004
  '/birim-talepleri': <UnitRequestsPage />, // spec 0010
  '/bana-atananlar': <AssignedToMePage />, // spec 0011
  '/yonetim/kullanicilar': <UsersPage />, // spec 0005
  [PROFILE_PATH]: <ProfilePage />, // spec 0007
};

export const routes: RouteObject[] = [
  {
    path: LOGIN_PATH,
    element: (
      <GuestOnly>
        <LoginPage />
      </GuestOnly>
    ),
  },
  {
    path: '/',
    element: <RequireAuth />,
    children: [
      // spec 0006, R-6: outside the shell — no menu until the initial password is changed
      { path: FORCED_PASSWORD_PATH, element: <ForcedPasswordChangePage /> },
      {
        element: <AppShell />,
        children: [
          { index: true, element: <OverviewPage /> },
          ...navItems
            .filter((item) => item.path !== '/')
            .map((item) => ({
              path: item.path,
              element: (
                <RequirePermission permission={item.permission}>
                  {screens[item.path] ?? <ComingSoonPage title={item.label} />}
                </RequirePermission>
              ),
            })),
          // spec 0004: the detail of one's own request; the server decides what is visible (R-8)
          { path: '/talepler/:requestNumber', element: <RequestDetailPage /> },
          // spec 0015, R-7: every signed-in user's own notifications; reached from the bell, not the menu
          { path: NOTIFICATIONS_PATH, element: <NotificationsPage /> },
          // spec 0006: creating a user, under the same permission as the list (R-1)
          {
            path: '/yonetim/kullanicilar/yeni',
            element: (
              <RequirePermission permission="admin.users">
                <UserCreatePage />
              </RequirePermission>
            ),
          },
          // spec 0005: one user's edit page, under the same permission as the list (R-1)
          {
            path: '/yonetim/kullanicilar/:userId',
            element: (
              <RequirePermission permission="admin.users">
                <UserEditPage />
              </RequirePermission>
            ),
          },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
];
