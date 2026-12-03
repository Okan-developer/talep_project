import { zodResolver } from '@hookform/resolvers/zod';
import { CircleAlert, LoaderCircle } from 'lucide-react';
import { useRef, useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { Link } from 'react-router';
import type { CreatedUser } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { Button } from '@/shared/ui/button';
import { Checkbox } from '@/shared/ui/checkbox';
import { Field } from '@/shared/ui/Field';
import { Input } from '@/shared/ui/input';
import { Select } from '@/shared/ui/select';
import { useCreateUser, useDepartments } from './api';
import { createUserSchema, type CreateUserForm } from './createUserSchema';
import { InitialPasswordPanel } from './InitialPasswordPanel';
import { roleOptions } from './userSchema';

const fields = ['fullName', 'email', 'departmentId', 'roles'] as const;
const empty: CreateUserForm = { fullName: '', email: '', departmentId: '', roles: [] };

/**
 * Spec 0006, R-1…R-5 and User experience: "Yeni Kullanıcı". After a create the page shows the result
 * screen with the initial password; the password is held only in this component's state (R-8).
 */
export function UserCreatePage() {
  const [created, setCreated] = useState<CreatedUser | null>(null);

  if (created) return <InitialPasswordPanel user={created} />;
  return <UserCreateForm onCreated={setCreated} />;
}

function UserCreateForm({ onCreated }: { onCreated: (user: CreatedUser) => void }) {
  const departments = useDepartments();
  const create = useCreateUser();
  const [problem, setProblem] = useState<string | null>(null);
  const sending = useRef(false);
  const {
    register,
    handleSubmit,
    control,
    setError,
    setFocus,
    formState: { errors, isSubmitting },
  } = useForm<CreateUserForm>({
    resolver: zodResolver(createUserSchema),
    defaultValues: empty,
  });

  const save = async (form: CreateUserForm) => {
    if (sending.current) return; // a second click creates nothing (AC-9)
    sending.current = true;
    setProblem(null);
    try {
      const outcome = await create.mutateAsync({
        fullName: form.fullName,
        email: form.email,
        departmentId: form.departmentId,
        roles: form.roles,
      });
      if (outcome.kind === 'created') {
        create.reset(); // the mutation forgets the answer; only the result screen holds the password
        onCreated(outcome.user);
        return;
      }
      if (outcome.kind === 'invalid') {
        const first = fields.find((field) => outcome.errors[field]?.[0]);
        if (first) {
          for (const field of fields) {
            const message = outcome.errors[field]?.[0];
            if (message) setError(field, { message });
          }
          if (first !== 'roles') setFocus(first);
          return;
        }
        // an error on no field of this form: never a silent refusal
      }
      setProblem(outcome.kind === 'refused' ? outcome.message : tr.users.create.serverError);
    } finally {
      sending.current = false;
    }
  };

  const busy = isSubmitting || create.isPending;
  const rolesError = errors.roles?.message;

  return (
    <div className="flex max-w-2xl flex-col gap-6">
      <header className="flex flex-col gap-2">
        <Link
          to="/yonetim/kullanicilar"
          className="text-sm text-muted-foreground underline-offset-4 hover:underline focus-visible:rounded-sm focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
        >
          {tr.users.create.backToList}
        </Link>
        <h1 className="text-2xl font-semibold tracking-tight">{tr.users.create.title}</h1>
        <p className="text-sm text-muted-foreground">{tr.users.create.description}</p>
      </header>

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
        <Field
          id="new-user-full-name"
          label={tr.users.fields.fullName}
          required
          error={errors.fullName?.message}
        >
          {(control) => (
            <Input {...control} type="text" autoComplete="off" {...register('fullName')} />
          )}
        </Field>

        <Field
          id="new-user-email"
          label={tr.users.fields.email}
          required
          error={errors.email?.message}
        >
          {(control) => (
            <Input {...control} type="email" autoComplete="off" {...register('email')} />
          )}
        </Field>

        <Field
          id="new-user-department"
          label={tr.users.fields.department}
          required
          error={errors.departmentId?.message}
        >
          {(control) => (
            <Select {...control} {...register('departmentId')}>
              <option value="">{tr.form.choose}</option>
              {(departments.data ?? []).map((department) => (
                <option key={department.id} value={department.id}>
                  {department.name}
                </option>
              ))}
            </Select>
          )}
        </Field>

        <fieldset
          className="flex flex-col gap-2"
          aria-invalid={rolesError ? true : undefined}
          aria-describedby={rolesError ? 'new-user-roles-error' : undefined}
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
                    id={`new-user-role-${code}`}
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
            <p id="new-user-roles-error" role="alert" className="text-sm text-danger">
              {rolesError}
            </p>
          )}
        </fieldset>

        <div>
          <Button type="submit" disabled={busy}>
            {busy && <LoaderCircle aria-hidden="true" className="animate-spin" />}
            {busy ? tr.users.create.submitting : tr.users.create.submit}
          </Button>
        </div>
      </form>
    </div>
  );
}
