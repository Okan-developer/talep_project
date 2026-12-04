import { zodResolver } from '@hookform/resolvers/zod';
import { CircleAlert, CircleCheck, LoaderCircle } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { useForm } from 'react-hook-form';
import { tr } from '@/shared/i18n/tr';
import { Button } from '@/shared/ui/button';
import { Field } from '@/shared/ui/Field';
import { Input } from '@/shared/ui/input';
import { useChangePassword } from './api';
import {
  changePasswordSchema,
  type ChangePasswordForm as ChangePasswordValues,
} from './changePasswordSchema';

const fields = ['currentPassword', 'newPassword', 'newPasswordConfirmation'] as const;
const empty: ChangePasswordValues = {
  currentPassword: '',
  newPassword: '',
  newPasswordConfirmation: '',
};

interface ChangePasswordFormProps {
  /** Prefix of the field ids, so two forms never share one. */
  idPrefix?: string;
  /**
   * Called after the server accepted the change, while the form still shows it is working. Without it
   * the form empties its fields and says "Parolanız değiştirildi." (spec 0007, R-6).
   */
  onChanged?: () => Promise<void>;
  /** Puts focus on the first field when the form appears (spec 0006, R-6 accessibility). */
  autoFocus?: boolean;
}

/**
 * Spec 0007, R-4…R-6 and R-5a: change one's own password — used on the profile page and on the
 * spec 0006 "Parolanızı değiştirin" screen (R-6), with the same rules, errors, clearing and focus.
 */
export function ChangePasswordForm({
  idPrefix = 'profile',
  onChanged,
  autoFocus = false,
}: ChangePasswordFormProps) {
  const change = useChangePassword();
  const [serverError, setServerError] = useState(false);
  const [changed, setChanged] = useState(false);
  const [finishing, setFinishing] = useState(false);
  const sending = useRef(false);
  const {
    register,
    handleSubmit,
    reset,
    resetField,
    setError,
    setFocus,
    formState: { errors, isSubmitting },
  } = useForm<ChangePasswordValues>({
    resolver: zodResolver(changePasswordSchema),
    defaultValues: empty,
  });

  useEffect(() => {
    if (autoFocus) setFocus('currentPassword');
  }, [autoFocus, setFocus]);

  const send = async (form: ChangePasswordValues) => {
    if (sending.current) return; // a second click while sending sends nothing (AC-9)
    sending.current = true;
    setServerError(false);
    setChanged(false);
    try {
      const outcome = await change.mutateAsync(form);
      if (outcome.kind === 'changed') {
        if (onChanged) {
          setFinishing(true);
          await onChanged();
          return;
        }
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

  const busy = isSubmitting || change.isPending || finishing;

  return (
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
        id={`${idPrefix}-current-password`}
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
        id={`${idPrefix}-new-password`}
        label={tr.profile.newPassword}
        required
        error={errors.newPassword?.message}
        hint={
          <p id={`${idPrefix}-new-password-hint`} className="text-sm text-muted-foreground">
            {tr.profile.newPasswordHint}
          </p>
        }
      >
        {(control) => (
          <Input
            {...control}
            aria-describedby={
              [control['aria-describedby'], `${idPrefix}-new-password-hint`]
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
        id={`${idPrefix}-new-password-confirmation`}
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
  );
}
