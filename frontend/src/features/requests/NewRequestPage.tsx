import { zodResolver } from '@hookform/resolvers/zod';
import { CircleAlert, LoaderCircle } from 'lucide-react';
import { useRef, useState } from 'react';
import { useForm, useWatch } from 'react-hook-form';
import { useNavigate } from 'react-router';
import type { CreateRequestInput, ItUnit, Priority } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { Button } from '@/shared/ui/button';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Field } from '@/shared/ui/Field';
import { Input } from '@/shared/ui/input';
import { Select } from '@/shared/ui/select';
import { Textarea } from '@/shared/ui/textarea';
import { useCategories, useCreateRequest } from './api';
import { newRequestSchema, type NewRequestForm } from './newRequestSchema';

const units = Object.entries(tr.requests.itUnits) as [ItUnit, string][];
const priorities = Object.entries(tr.requests.priorities) as [Priority, string][];
const fields = ['itUnit', 'categoryId', 'priority', 'title', 'description'] as const;

/** State handed to the detail page so it can say "created" once (spec 0004, AC-4). */
export interface CreatedState {
  created: string;
}

/** Spec 0004, R-2 / R-3 and User experience: Yeni Talep. */
export function NewRequestPage() {
  const navigate = useNavigate();
  const categories = useCategories();
  const create = useCreateRequest();
  const [serverError, setServerError] = useState(false);
  const sending = useRef(false);
  const {
    register,
    handleSubmit,
    control,
    setValue,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<NewRequestForm>({
    resolver: zodResolver(newRequestSchema),
    defaultValues: { itUnit: '', categoryId: '', priority: 'medium', title: '', description: '' },
  });

  const unit = useWatch({ control, name: 'itUnit' });
  const unitCategories = (categories.data ?? []).filter((c) => c.itUnit === unit);

  const send = async (form: NewRequestForm) => {
    if (sending.current) return; // a second click while sending creates nothing (AC-14)
    sending.current = true;
    setServerError(false);
    try {
      const outcome = await create.mutateAsync(form as CreateRequestInput);
      if (outcome.kind === 'created') {
        const state: CreatedState = { created: outcome.request.number };
        void navigate(`/talepler/${outcome.request.number}`, { state });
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
        // An error on no field of the form must still be seen (review 0004 round 1, I-2).
        if (!shown) setServerError(true);
        return;
      }
      setServerError(true);
    } finally {
      sending.current = false;
    }
  };

  const busy = isSubmitting || create.isPending;
  const categoryHint = categories.isPending ? (
    <p role="status" className="text-sm text-muted-foreground">
      {tr.requests.new.categoriesLoading}
    </p>
  ) : null;

  return (
    <div className="flex max-w-2xl flex-col gap-6">
      <header className="flex flex-col gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">{tr.nav.newRequest}</h1>
        <p className="text-sm text-muted-foreground">{tr.requests.new.description}</p>
      </header>

      {categories.isError ? (
        <ErrorState
          message={tr.requests.new.categoriesError}
          retryLabel={tr.systemStatus.retry}
          onRetry={() => void categories.refetch()}
        />
      ) : null}

      <form
        noValidate
        onSubmit={(event) => void handleSubmit(send)(event)}
        className="flex flex-col gap-4"
        aria-busy={busy}
      >
        {serverError && (
          <p
            role="alert"
            className="flex items-start gap-2 rounded-md border border-danger p-3 text-sm text-danger"
          >
            <CircleAlert aria-hidden="true" className="mt-0.5 size-4 shrink-0" />
            {tr.requests.new.serverError}
          </p>
        )}

        <Field
          id="request-it-unit"
          label={tr.requests.fields.itUnit}
          required
          error={errors.itUnit?.message}
        >
          {(control) => (
            <Select
              {...control}
              {...register('itUnit', {
                onChange: () => setValue('categoryId', ''), // a category belongs to one unit
              })}
            >
              <option value="">{tr.form.choose}</option>
              {units.map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </Select>
          )}
        </Field>

        <Field
          id="request-category"
          label={tr.requests.fields.category}
          required
          error={errors.categoryId?.message}
          hint={categoryHint}
        >
          {(control) => (
            <Select
              {...control}
              disabled={!unit || !categories.isSuccess}
              {...register('categoryId')}
            >
              <option value="">{unit ? tr.form.choose : tr.requests.new.chooseUnitFirst}</option>
              {unitCategories.map((category) => (
                <option key={category.id} value={category.id}>
                  {category.name}
                </option>
              ))}
            </Select>
          )}
        </Field>

        <Field
          id="request-priority"
          label={tr.requests.fields.priority}
          required
          error={errors.priority?.message}
        >
          {(control) => (
            <Select {...control} {...register('priority')}>
              {priorities.map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </Select>
          )}
        </Field>

        <Field
          id="request-title"
          label={tr.requests.fields.title}
          required
          error={errors.title?.message}
        >
          {(control) => <Input {...control} type="text" {...register('title')} />}
        </Field>

        <Field
          id="request-description"
          label={tr.requests.fields.description}
          required
          error={errors.description?.message}
        >
          {(control) => <Textarea {...control} {...register('description')} />}
        </Field>

        <div>
          <Button type="submit" disabled={busy}>
            {busy && <LoaderCircle aria-hidden="true" className="animate-spin" />}
            {busy ? tr.requests.new.submitting : tr.requests.new.submit}
          </Button>
        </div>
      </form>
    </div>
  );
}
