import { LogOut, UserRound } from 'lucide-react';
import { Link, useNavigate } from 'react-router';
import { NotificationBell } from '@/features/notifications/NotificationBell';
import { LOGIN_PATH } from '@/shared/auth/returnTo';
import { useAuth } from '@/shared/auth/useAuth';
import { tr } from '@/shared/i18n/tr';
import { Button } from '@/shared/ui/button';
import { PROFILE_PATH } from './navigation';
import { ThemeToggle } from './ThemeToggle';

/**
 * The right side of the top bar: theme, the signed-in user's name — a link to the profile (spec 0007,
 * R-2) — and "Çıkış" (spec 0002, R-7). The notification bell comes first (spec 0015, R-5).
 */
export function TopBar() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();

  const signOut = async () => {
    await logout();
    void navigate(LOGIN_PATH, { replace: true });
  };

  return (
    <div className="ml-auto flex min-w-0 items-center gap-2">
      {user && <NotificationBell />}
      <ThemeToggle />
      {user && (
        // spec 0007, R-2: the name opens the profile
        <Link
          to={PROFILE_PATH}
          title={tr.shell.openProfile}
          className="flex min-w-0 items-center gap-1.5 rounded-md px-1 text-sm hover:underline"
        >
          <UserRound aria-hidden="true" className="size-4 shrink-0 text-muted-foreground" />
          <span className="sr-only">{tr.shell.signedInAs}: </span>
          <span className="truncate font-medium">{user.fullName}</span>
        </Link>
      )}
      <Button variant="ghost" size="sm" onClick={() => void signOut()}>
        <LogOut aria-hidden="true" />
        {tr.shell.logout}
      </Button>
    </div>
  );
}
