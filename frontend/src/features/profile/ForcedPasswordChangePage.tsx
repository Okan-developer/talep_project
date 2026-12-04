import { LogOut } from 'lucide-react';
import { useNavigate } from 'react-router';
import { LOGIN_PATH } from '@/shared/auth/returnTo';
import { expireSession, refreshSession } from '@/shared/auth/session';
import { useAuth } from '@/shared/auth/useAuth';
import { tr } from '@/shared/i18n/tr';
import { Button } from '@/shared/ui/button';
import { ChangePasswordForm } from './ChangePasswordForm';

/**
 * Spec 0006, R-6: "Parolanızı değiştirin". A user signed in with the initial password sees only this
 * screen until the password is changed (the server refuses everything else too). The change uses the
 * spec 0007 form and rules; afterwards the session is refreshed — the new access token no longer
 * carries the gate (plan 0006, Risk 2) — and the user goes to the home page.
 */
export function ForcedPasswordChangePage() {
  const { logout } = useAuth();
  const navigate = useNavigate();

  const finish = async () => {
    const session = await refreshSession();
    if (!session) {
      expireSession(); // the login screen says the session ended
      return;
    }
    void navigate('/', { replace: true });
  };

  const signOut = async () => {
    await logout();
    void navigate(LOGIN_PATH, { replace: true });
  };

  return (
    <main className="flex min-h-svh items-center justify-center bg-background p-4 text-foreground">
      <section
        aria-labelledby="forced-password-title"
        className="flex w-full max-w-md flex-col gap-5 rounded-xl border bg-card p-6 text-card-foreground shadow-sm"
      >
        <header className="flex flex-col gap-1">
          <p className="text-sm font-semibold text-muted-foreground">{tr.app.name}</p>
          <h1 id="forced-password-title" className="text-2xl font-semibold tracking-tight">
            {tr.forcedPassword.title}
          </h1>
          <p className="text-sm text-muted-foreground">{tr.forcedPassword.description}</p>
        </header>
        <ChangePasswordForm idPrefix="forced" onChanged={finish} autoFocus />
        <div className="border-t pt-4">
          <Button variant="ghost" size="sm" onClick={() => void signOut()}>
            <LogOut aria-hidden="true" />
            {tr.forcedPassword.logout}
          </Button>
        </div>
      </section>
    </main>
  );
}
