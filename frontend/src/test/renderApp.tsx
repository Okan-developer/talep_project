import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { routes } from '@/app/router';
import { ThemeProvider } from '@/app/ThemeProvider';
import type { CurrentUser } from '@/shared/api/client';
import { AuthProvider } from '@/shared/auth/AuthProvider';
import { scopeCacheToUser } from '@/shared/auth/scopeCacheToUser';
import { setSession } from '@/shared/auth/session';
import { sessionFor, userWith } from './server';

/** Sees all 12 menu items: no single role does (spec 0002, R-11), so two roles. */
export const allMenuUser = userWith(['Admin', 'SoftwareStaff'], 'Ayşe Yılmaz');

/**
 * Renders the whole application at a path, as main.tsx does, with an in-memory router.
 * By default a user who sees all 12 menu items is already signed in; pass `user: null` to
 * start signed out — the app then restores the session from the (stubbed) refresh endpoint.
 */
export function renderApp(
  path = '/',
  options: { userEvent?: Parameters<typeof userEvent.setup>[0]; user?: CurrentUser | null } = {},
) {
  const signedIn = options.user === undefined ? allMenuUser : options.user;
  if (signedIn) setSession(sessionFor(signedIn));
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false, refetchOnWindowFocus: false } },
  });
  scopeCacheToUser(queryClient);
  const router = createMemoryRouter(routes, { initialEntries: [path] });
  const user = userEvent.setup(options.userEvent);
  const view = render(
    <QueryClientProvider client={queryClient}>
      <ThemeProvider>
        <AuthProvider>
          <RouterProvider router={router} />
        </AuthProvider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
  // queryClient: a test can make the app read its data again, as a window focus would (spec 0010, R-9)
  return { ...view, user, router, queryClient };
}
