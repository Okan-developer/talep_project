import { CircleAlert, CircleCheck, RefreshCw } from 'lucide-react';
import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import type { RequestDetail } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { Button } from '@/shared/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/ui/card';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Select } from '@/shared/ui/select';
import { Skeleton } from '@/shared/ui/skeleton';
import { useAssignableStaff, useAssignRequest } from './api';

const text = tr.requests.assignment;

/** What the last assignment said, shown under the form. */
type Note =
  | { kind: 'assigned' }
  | { kind: 'refused'; message: string }
  | { kind: 'failed'; assigneeId: string };

/**
 * Spec 0010, R-4 / R-5 / R-7 and User experience: the "Atama" part of the request detail, shown only to the
 * request's unit manager while it can be assigned (`canAssign`). The server decides who may assign and whom;
 * this screen only offers what it lists.
 */
export function AssignmentSection({ request }: { request: RequestDetail }) {
  const staff = useAssignableStaff(request.number);
  const assign = useAssignRequest(request.number);
  const [chosen, setChosen] = useState('');
  const [note, setNote] = useState<Note | null>(null);
  const selectId = useId();
  const noteRef = useRef<HTMLParagraphElement>(null);
  const retryRef = useRef<HTMLButtonElement>(null);

  // The result replaces the button the user pressed: the focus goes to it — the success or the refusal, or
  // the retry button when the server could not be reached (spec 0008 rule; G6).
  useEffect(() => {
    if (note?.kind === 'failed') retryRef.current?.focus();
    else if (note) noteRef.current?.focus();
  }, [note]);

  // The previous note stays until the new result replaces it, so a retry keeps the focus on its button.
  const send = async (assigneeId: string) => {
    const outcome = await assign.mutateAsync({ assigneeId, version: request.version });
    if (outcome.kind === 'assigned') {
      setChosen('');
      setNote({ kind: 'assigned' });
    } else if (outcome.kind === 'failed') {
      setNote({ kind: 'failed', assigneeId });
    } else {
      // refused or changed: the request and the staff list are read again (R-7, G2)
      setChosen('');
      setNote({ kind: 'refused', message: outcome.message });
    }
  };

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (chosen && !assign.isPending) void send(chosen);
  };

  const label = request.assignee ? text.reassign : text.assign;

  return (
    <Card aria-labelledby="request-assignment-title">
      <CardHeader>
        <CardTitle id="request-assignment-title">{text.title}</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-3">
        {staff.isPending ? (
          <div role="status" aria-label={text.staffLoading}>
            <Skeleton className="h-9 w-full max-w-sm" />
          </div>
        ) : staff.isError ? (
          <ErrorState
            message={text.staffError}
            retryLabel={tr.systemStatus.retry}
            onRetry={() => void staff.refetch()}
          />
        ) : staff.data.length === 0 ? (
          <p className="text-sm text-muted-foreground">{text.noStaff}</p>
        ) : (
          <form onSubmit={submit} className="flex flex-wrap items-end gap-3">
            <div className="flex min-w-64 flex-col gap-1.5">
              <label htmlFor={selectId} className="text-sm font-medium">
                {text.staff}
              </label>
              <Select
                id={selectId}
                value={chosen}
                onChange={(event) => {
                  setChosen(event.target.value);
                  setNote(null);
                }}
              >
                <option value="">{text.choose}</option>
                {staff.data.map((person) => (
                  <option
                    key={person.id}
                    value={person.id}
                    disabled={person.id === request.assignee?.id}
                  >
                    {person.fullName} ({person.email})
                    {person.id === request.assignee?.id ? ` — ${text.current}` : ''}
                  </option>
                ))}
              </Select>
            </div>
            <Button type="submit" size="sm" disabled={!chosen} pending={assign.isPending}>
              {assign.isPending ? text.assigning : label}
            </Button>
          </form>
        )}

        {note?.kind === 'assigned' && (
          <p
            ref={noteRef}
            tabIndex={-1}
            role="status"
            className="flex items-center gap-2 text-sm focus-visible:outline-none"
          >
            <CircleCheck aria-hidden="true" className="size-4 text-success" />
            {text.assigned}
          </p>
        )}
        {note?.kind === 'refused' && (
          <p
            ref={noteRef}
            tabIndex={-1}
            role="alert"
            className="flex items-center gap-2 text-sm text-danger focus-visible:outline-none"
          >
            <CircleAlert aria-hidden="true" className="size-4" />
            {note.message}
          </p>
        )}
        {note?.kind === 'failed' && (
          <div role="alert" className="flex flex-col items-start gap-3">
            <p className="flex items-center gap-2 text-sm text-danger">
              <CircleAlert aria-hidden="true" className="size-4" />
              {text.failed}
            </p>
            <Button
              ref={retryRef}
              variant="outline"
              size="sm"
              pending={assign.isPending}
              onClick={() => void send(note.assigneeId)}
            >
              <RefreshCw aria-hidden="true" />
              {tr.systemStatus.retry}
            </Button>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
