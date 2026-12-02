import { zodResolver } from '@hookform/resolvers/zod';
import { CircleAlert, CircleCheck, LoaderCircle } from 'lucide-react';
import { useRef, useState } from 'react';
import { useForm } from 'react-hook-form';
import { tr } from '@/shared/i18n/tr';
import { Button } from '@/shared/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/ui/card';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Field } from '@/shared/ui/Field';
import { Input } from '@/shared/ui/input';
import { Skeleton } from '@/shared/ui/skeleton';
import { useChangePassword, useProfile } from './api';
import { changePasswordSchema, type ChangePasswordForm } from './changePasswordSchema';

const fields = ['currentPassword', 'newPassword', 'newPasswordConfirmation'] as const;
const empty: ChangePasswordForm = {
  currentPassword: '',
  newPassword: '',
  newPasswordConfirmation: '',
};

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
  const change = useChangePassword();
  const [serverError, setServerError] = useState(false);
  const [changed, setChanged] = useState(false);
  const sending = useRef(false);
  const {
    register,
    handleSubmit,
    reset,
    resetField,
    setError,
    setFocus,
    formState: { errors, isSubmitting },
  } = useForm<ChangePasswordForm>({
    resolver: zodResolver(changePasswordSchema),
    defaultValues: empty,
  });

  const send = async (form: ChangePasswordForm) => {
    if (sending.current) return; // a second click while sending sends nothing (AC-9)
    sending.current = true;
    setServerError(false);
    setChanged(false);
    try {
      const outcome = await change.mutateAsync(form);
      if (outcome.kind === 'changed') {
        reset(empty); // R-6: every field emptied
        setChanged(true);
        return;
      }
      if (outcome.kind === 'invalid') {
        const currentRefused = outcome.errors.currentPassword?.[0];
        if (currentRefused) {
          // R-5a: a wrong current password or a lock empties only that field and puts focus there
          resetField('currentPassword');
          setError('currentPassword', { message: currentRefused }, { shouldFocus: true });
          return;
        }
        const first = fields.find((field) => outcome.errors[field]?.[0]);
        if (first) {
          for (const field of fields) {
            const message = outcome.errors[field]?.[0];
            if (message) setError(field, { message });
          }
          setFocus(first);
          return;
        }
        // An error on no field of this form: never a silent refusal, the general message shows.
      }
      setServerError(true); // R-5a: the typed values stay
    } finally {
      sending.current = false;
    }
  };

  const busy = isSubmitting || change.isPending;

  return (
    <Card>
      <CardHeader>
        <CardTitle>{tr.profile.passwordTitle}</CardTitle>
      </CardHeader>
      <CardContent>
        <form
          noValidate
          onSubmit={(event) => void handleSubmit(send)(event)}
          className="flex flex-col gap-4"
          aria-busy={busy}
        >
          <div role="status" aria-live="polite">
            {changed && (
              <p className="flex items-start gap-2 rounded-md border border-success p-3 text-sm text-success">
                <CircleCheck aria-hidden="true" className="mt-0.5 size-4 shrink-0" />
                {tr.profile.changed}
              </p>
            )}
          </div>
          {serverError && (
            <p
              role="alert"
              className="flex items-start gap-2 rounded-md border border-danger p-3 text-sm text-danger"
            >
              <CircleAlert aria-hidden="true" className="mt-0.5 size-4 shrink-0" />
              {tr.profile.serverError}
            </p>
          )}

          <Field
            id="profile-current-password"
            label={tr.profile.currentPassword}
            required
            error={errors.currentPassword?.message}
          >
            {(control) => (
              <Input
                {...control}
                type="password"
                autoComplete="current-password"
                {...register('currentPassword')}
              />
            )}
          </Field>

          <Field
            id="profile-new-password"
            label={tr.profile.newPassword}
            required
            error={errors.newPassword?.message}
            hint={
              <p id="profile-new-password-hint" className="text-sm text-muted-foreground">
                {tr.profile.newPasswordHint}
              </p>
            }
          >
            {(control) => (
              <Input
                {...control}
                aria-describedby={
                  [control['aria-describedby'], 'profile-new-password-hint']
                    .filter(Boolean)
                    .join(' ') || undefined
                }
                type="password"
                autoComplete="new-password"
                {...register('newPassword')}
              />
            )}
          </Field>

          <Field
            id="profile-new-password-confirmation"
            label={tr.profile.newPasswordConfirmation}
            required
            error={errors.newPasswordConfirmation?.message}
          >
            {(control) => (
              <Input
                {...control}
                type="password"
                autoComplete="new-password"
                {...register('newPasswordConfirmation')}
              />
            )}
          </Field>

          <div>
            <Button type="submit" disabled={busy}>
              {busy && <LoaderCircle aria-hidden="true" className="animate-spin" />}
              {busy ? tr.profile.submitting : tr.profile.submit}
            </Button>
          </div>
        </form>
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
