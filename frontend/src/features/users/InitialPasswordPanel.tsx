import { CircleAlert, CircleCheck, Copy, TriangleAlert } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router';
import type { CreatedUser } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { Button, buttonVariants } from '@/shared/ui/button';

const LIST_PATH = '/yonetim/kullanicilar';

/**
 * Spec 0006, R-5 and User experience step 3: the result screen — the only place the initial password
 * is shown. It lives in this component's props only (never the query cache, never storage); leaving
 * the screen drops it for good (R-8).
 */
export function InitialPasswordPanel({ user }: { user: CreatedUser }) {
  const headingRef = useRef<HTMLHeadingElement>(null);
  const [copy, setCopy] = useState<'idle' | 'copied' | 'failed'>('idle');

  // AC-11: focus goes to the heading when the screen opens
  useEffect(() => headingRef.current?.focus(), []);

  const copyPassword = async () => {
    setCopy('idle');
    try {
      if (!navigator.clipboard) throw new Error('Clipboard unavailable');
      await navigator.clipboard.writeText(user.initialPassword);
      setCopy('copied');
    } catch {
      setCopy('failed'); // AC-10: the password stays on screen to copy by hand
    }
  };

  return (
    <div className="flex max-w-2xl flex-col gap-6">
      <header className="flex flex-col gap-1">
        <h1
          ref={headingRef}
          tabIndex={-1}
          className="flex items-center gap-2 text-2xl font-semibold tracking-tight outline-none focus-visible:rounded-sm focus-visible:ring-2 focus-visible:ring-ring"
        >
          <CircleCheck aria-hidden="true" className="size-6 text-success" />
          {tr.users.create.createdTitle}
        </h1>
      </header>

      <dl className="grid gap-x-6 gap-y-3 text-sm sm:grid-cols-[max-content_1fr]">
        <dt className="text-muted-foreground">{tr.users.fields.fullName}</dt>
        <dd className="font-medium">{user.fullName}</dd>
        <dt className="text-muted-foreground">{tr.users.fields.email}</dt>
        <dd className="break-all">{user.email}</dd>
      </dl>

      <section className="flex flex-col gap-3">
        <h2 id="initial-password-label" className="text-sm font-medium">
          {tr.users.create.initialPassword}
        </h2>
        <div className="flex flex-wrap items-center gap-3">
          {/* the name goes on a group: ARIA does not allow naming a `code` element (review 0006, I-2) */}
          <div role="group" aria-labelledby="initial-password-label">
            <code className="block rounded-md border bg-muted px-3 py-2 font-mono text-lg tracking-wider select-all">
              {user.initialPassword}
            </code>
          </div>
          <Button type="button" variant="outline" onClick={() => void copyPassword()}>
            <Copy aria-hidden="true" />
            {tr.users.create.copy}
          </Button>
        </div>
        <div role="status" aria-live="polite" className="min-h-5 text-sm">
          {copy === 'copied' && (
            <span className="flex items-center gap-2 text-success">
              <CircleCheck aria-hidden="true" className="size-4" />
              {tr.users.create.copied}
            </span>
          )}
        </div>
        {copy === 'failed' && (
          <p role="alert" className="flex items-start gap-2 text-sm text-danger">
            <CircleAlert aria-hidden="true" className="mt-0.5 size-4 shrink-0" />
            {tr.users.create.copyFailed}
          </p>
        )}
        <p className="flex items-start gap-2 rounded-md border p-3 text-sm font-medium">
          <TriangleAlert aria-hidden="true" className="mt-0.5 size-4 shrink-0 text-danger" />
          {tr.users.create.warning}
        </p>
      </section>

      <div className="flex flex-wrap gap-3">
        <Link to={`${LIST_PATH}/${user.id}`} className={buttonVariants()}>
          {tr.users.create.goToUser}
        </Link>
        <Link to={LIST_PATH} className={buttonVariants({ variant: 'outline' })}>
          {tr.users.create.backToListShort}
        </Link>
      </div>
    </div>
  );
}
