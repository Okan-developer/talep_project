import { zodResolver } from '@hookform/resolvers/zod';
import { CircleAlert, CircleCheck, LoaderCircle, SearchX } from 'lucide-react';
import { useRef, useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { Link, useLocation, useParams } from 'react-router';
import type { UserDetail } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { Button, buttonVariants } from '@/shared/ui/button';
import { Checkbox } from '@/shared/ui/checkbox';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Field } from '@/shared/ui/Field';
import { Input } from '@/shared/ui/input';
import { Select } from '@/shared/ui/select';
import { Skeleton } from '@/shared/ui/skeleton';
import { useDepartments, useUpdateUser, useUser } from './api';
import { DeactivateDialog } from './DeactivateDialog';
import { roleOptions, userSchema, type UserForm } from './userSchema';

const fields = ['fullName', 'departmentId', 'roles'] as const;

/** Spec 0005, R-4 / R-5 and User experience: the edit page of one user. */
export function UserEditPage() {
  const { userId = '' } = useParams();
  const { search } = useLocation();
  const user = useUser(userId);
  const listLink = { pathname: '/yonetim/kullanicilar', search };

  if (user.isPending) {
    return (
      <div role="status" aria-label={tr.users.edit.loading} className="flex flex-col gap-3">
        <Skeleton className="h-8 w-64" />
        <Skeleton className="h-64 w-full max-w-2xl" />
      </div>
    );
  }

  if (user.isError) {
    return (
      <ErrorState
        message={tr.users.edit.error}
        retryLabel={tr.systemStatus.retry}
        onRetry={() => void user.refetch()}
      />
    );
  }

  if (user.data === null) {
    return (
      <div className="flex flex-col gap-6">
        <h1 className="text-2xl font-semibold tracking-tight">{tr.users.edit.notFoundTitle}</h1>
        <EmptyState
          icon={SearchX}
          title={tr.users.edit.notFoundTitle}
          description={tr.users.edit.notFoundDescription}
          action={
            <Link to={listLink} className={buttonVariants({ variant: 'outline', size: 'sm' })}>
              {tr.users.edit.backToList}
            </Link>
          }
        />
      </div>
    );
  }

  // keyed by id: another user's page starts with a fresh form and version
  return <UserEditForm key={user.data.id} user={user.data} listLink={listLink} />;
}

function UserEditForm({
  user: opened,
  listLink,
}: {
  user: UserDetail;
  listLink: { pathname: string; search: string };
}) {
  const departments = useDepartments();
  const update = useUpdateUser(opened.id);
  // What this page shows and the version it writes with: the values it was opened with, then the
  // answers to its own writes. A background refetch does not move them, so another administrator's
  // change in between is caught by the server (R-4, AC-12).
  const [current, setCurrent] = useState(opened);
  const [notice, setNotice] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const sending = useRef(false);
  const {
    register,
    handleSubmit,
    control,
    reset,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<UserForm>({
    resolver: zodResolver(userSchema),
    defaultValues: {
      fullName: opened.fullName,
      departmentId: opened.departmentId,
      roles: opened.roles,
    },
  });

  const save = async (form: UserForm) => {
    if (sending.current) return; // a second click saves nothing (AC-10)
    sending.current = true;
    setNotice(null);
    setProblem(null);
    try {
      const outcome = await update.mutateAsync({ ...form, version: current.version });
      if (outcome.kind === 'saved') {
        setCurrent(outcome.user);
        reset({
          fullName: outcome.user.fullName,
          departmentId: outcome.user.departmentId,
          roles: outcome.user.roles,
        });
        setNotice(tr.users.edit.saved);
        return;
      }
      if (outcome.kind === 'invalid') {
        let shown = false;
        for (const field of fields) {
          const message = outcome.errors[field]?.[0];
          if (message) {
            setError(field, { message });
            shown = true;
          }
        }
        if (!shown) setProblem(tr.users.edit.serverError);
        return;
      }
      setProblem(outcome.kind === 'refused' ? outcome.message : tr.users.edit.serverError);
    } finally {
      sending.current = false;
    }
  };

  const activationDone = (user: UserDetail) => {
    setCurrent(user);
    setProblem(null);
    setNotice(user.isActive ? tr.users.edit.activated : tr.users.edit.deactivated);
  };

  const busy = isSubmitting || update.isPending;
  const rolesError = errors.roles?.message;

  return (
    <div className="flex max-w-2xl flex-col gap-6">
      <header className="flex flex-col gap-2">
        <Link
          to={listLink}
          className="text-sm text-muted-foreground underline-offset-4 hover:underline focus-visible:rounded-sm focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
        >
          {tr.users.edit.backToList}
        </Link>
        <h1 className="text-2xl font-semibold tracking-tight">{current.fullName}</h1>
      </header>

      <p role="status" className="min-h-5 text-sm">
        {notice && (
          <span className="flex items-center gap-2 text-success">
            <CircleCheck aria-hidden="true" className="size-4" />
            {notice}
          </span>
        )}
      </p>

      {problem && (
        <p
          role="alert"
          className="flex items-start gap-2 rounded-md border border-danger p-3 text-sm text-danger"
        >
          <CircleAlert aria-hidden="true" className="mt-0.5 size-4 shrink-0" />
          {problem}
        </p>
      )}

      <form
        noValidate
        onSubmit={(event) => void handleSubmit(save)(event)}
        className="flex flex-col gap-4"
        aria-busy={busy}
      >
        <Field id="user-email" label={tr.users.fields.email} hint={<Hint />}>
          {(control) => (
            <Input
              {...control}
              aria-describedby="user-email-hint"
              type="email"
              value={current.email}
              readOnly
            />
          )}
        </Field>

        <Field
          id="user-full-name"
          label={tr.users.fields.fullName}
          required
          error={errors.fullName?.message}
        >
          {(control) => <Input {...control} type="text" {...register('fullName')} />}
        </Field>

        <Field
          id="user-department"
          label={tr.users.fields.department}
          required
          error={errors.departmentId?.message}
        >
          {(control) => (
            <Select {...control} {...register('departmentId')}>
              {/* until the list arrives, the user's own department is the only choice */}
              {(departments.data ?? [{ id: opened.departmentId, name: opened.departmentName }]).map(
                (department) => (
                  <option key={department.id} value={department.id}>
                    {department.name}
                  </option>
                ),
              )}
            </Select>
          )}
        </Field>

        <fieldset
          className="flex flex-col gap-2"
          aria-invalid={rolesError ? true : undefined}
          aria-describedby={rolesError ? 'user-roles-error' : undefined}
        >
          <legend className="mb-1 text-sm font-medium">
            {tr.users.fields.roles}
            <span aria-hidden="true" className="text-danger">
              {' '}
              *
            </span>
            <span className="sr-only"> ({tr.form.requiredMark})</span>
          </legend>
          <Controller
            control={control}
            name="roles"
            render={({ field }) => (
              <div className="grid gap-2 sm:grid-cols-2">
                {roleOptions.map(([code, label]) => (
                  <Checkbox
                    key={code}
                    id={`user-role-${code}`}
                    label={label}
                    checked={field.value.includes(code)}
                    onBlur={field.onBlur}
                    onChange={(event) =>
                      field.onChange(
                        event.target.checked
                          ? [...field.value, code]
                          : field.value.filter((role) => role !== code),
                      )
                    }
                  />
                ))}
              </div>
            )}
          />
          {rolesError && (
            <p id="user-roles-error" role="alert" className="text-sm text-danger">
              {rolesError}
            </p>
          )}
        </fieldset>

        <div>
          <Button type="submit" disabled={busy}>
            {busy && <LoaderCircle aria-hidden="true" className="animate-spin" />}
            {busy ? tr.users.edit.saving : tr.users.edit.save}
          </Button>
        </div>
      </form>

      <section aria-labelledby="user-status-title" className="flex flex-col gap-3 border-t pt-6">
        <h2 id="user-status-title" className="text-sm font-medium">
          {tr.users.fields.status}:{' '}
          <span className="font-normal">
            {current.isActive ? tr.users.statuses.active : tr.users.statuses.inactive}
          </span>
        </h2>
        <div>
          <DeactivateDialog user={current} version={current.version} onDone={activationDone} />
        </div>
      </section>
    </div>
  );
}

function Hint() {
  return (
    <p id="user-email-hint" className="text-sm text-muted-foreground">
      {tr.users.edit.emailHint}
    </p>
  );
}
