import { tr } from '@/shared/i18n/tr';
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/ui/card';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Skeleton } from '@/shared/ui/skeleton';
import { useProfile } from './api';
import { ChangePasswordForm } from './ChangePasswordForm';

/** Spec 0007, R-3: the account, read only. */
function AccountCard() {
  const profile = useProfile();

  return (
    <Card>
      <CardHeader>
        <CardTitle>{tr.profile.accountTitle}</CardTitle>
      </CardHeader>
      <CardContent>
        {profile.isPending ? (
          <div role="status" aria-label={tr.profile.loading} className="flex flex-col gap-2">
            <Skeleton className="h-5 w-48" />
            <Skeleton className="h-5 w-64" />
            <Skeleton className="h-5 w-40" />
          </div>
        ) : profile.isError ? (
          <ErrorState
            message={tr.profile.loadError}
            retryLabel={tr.systemStatus.retry}
            onRetry={() => void profile.refetch()}
          />
        ) : (
          <dl className="grid gap-x-6 gap-y-3 text-sm sm:grid-cols-[max-content_1fr]">
            <dt className="text-muted-foreground">{tr.profile.fullName}</dt>
            <dd className="font-medium">{profile.data.fullName}</dd>
            <dt className="text-muted-foreground">{tr.profile.email}</dt>
            <dd className="break-all">{profile.data.email}</dd>
            <dt className="text-muted-foreground">{tr.profile.department}</dt>
            <dd>{profile.data.department}</dd>
            <dt className="text-muted-foreground">{tr.profile.roles}</dt>
            <dd>
              <ul className="flex flex-col gap-1">
                {profile.data.roles.map((role) => (
                  <li key={role}>{tr.profile.roleNames[role] ?? role}</li>
                ))}
              </ul>
            </dd>
          </dl>
        )}
      </CardContent>
    </Card>
  );
}

/** Spec 0007, R-4…R-6 and R-5a: change one's own password. */
function PasswordCard() {
  return (
    <Card>
      <CardHeader>
        <CardTitle>{tr.profile.passwordTitle}</CardTitle>
      </CardHeader>
      <CardContent>
        <ChangePasswordForm />
      </CardContent>
    </Card>
  );
}

/** Spec 0007: the signed-in user's profile — account information and password change. */
export function ProfilePage() {
  return (
    <div className="flex max-w-2xl flex-col gap-6">
      <header className="flex flex-col gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">{tr.nav.profile}</h1>
        <p className="text-sm text-muted-foreground">{tr.profile.description}</p>
      </header>
      <AccountCard />
      <PasswordCard />
    </div>
  );
}
