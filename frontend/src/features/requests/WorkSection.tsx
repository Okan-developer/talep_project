import { CircleAlert, CircleCheck, RefreshCw } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import type { RequestDetail } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { AlertDialog, AlertDialogCancel } from '@/shared/ui/alert-dialog';
import { Button } from '@/shared/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/ui/card';
import { Field } from '@/shared/ui/Field';
import { Textarea } from '@/shared/ui/textarea';
import { useChangeStatus, type WorkTarget } from './api';
import { CharacterCount } from './CharacterCount';
import { commentProblem } from './commentText';

const text = tr.requests.work;

/** What the last step said, shown in the section. */
type Note =
  | { kind: 'done'; target: WorkTarget }
  | { kind: 'refused'; message: string }
  | { kind: 'failed'; target: WorkTarget; resolutionNote?: string };

const noteId = 'request-resolution-note';
const noteCountId = `${noteId}-count`;

/**
 * Spec 0011, R-2…R-4 / R-6 and User experience: the assignee's part of the request detail — "İşleme al" while the
 * request is "Atandı", "Tamamla" (after a confirmation) while it is "İşlemde". The server decides who may move it
 * and where to (`canStartWork`, `canComplete`); once the last step is done the section stays for its note, with
 * no button (G2). Spec 0012, R-7: the dialog takes an optional resolution note; one over 2000 characters keeps the
 * dialog open with its error, and nothing is sent (G2 of spec 0012).
 */
export function WorkSection({ request }: { request: RequestDetail }) {
  const change = useChangeStatus(request.number);
  const [note, setNote] = useState<Note | null>(null);
  const [confirming, setConfirming] = useState(false);
  const noteRef = useRef<HTMLParagraphElement>(null);
  const retryRef = useRef<HTMLButtonElement>(null);
  const sending = useRef(false);
  // Set when the dialog closes by confirming: its result, not the "Tamamla" button, then takes the focus.
  const confirmed = useRef(false);
  const [resolutionNote, setResolutionNote] = useState('');
  const [resolutionError, setResolutionError] = useState<string | undefined>();
  const resolutionRef = useRef<HTMLTextAreaElement>(null);

  // The result replaces the button the user pressed: the focus goes to it — the success or the refusal, or the
  // retry button when the server could not be reached (spec 0008 rule).
  useEffect(() => {
    if (note?.kind === 'failed') retryRef.current?.focus();
    else if (note) noteRef.current?.focus();
  }, [note]);

  // The previous note stays until the new result replaces it, so a retry keeps the focus on its button.
  const send = async (target: WorkTarget, note?: string) => {
    if (sending.current) return; // a second press sends nothing
    sending.current = true;
    try {
      const outcome = await change.mutateAsync({
        status: target,
        version: request.version,
        ...(note ? { resolutionNote: note } : {}),
      });
      if (outcome.kind === 'moved') {
        setNote({ kind: 'done', target });
        setResolutionNote('');
      } else if (outcome.kind === 'failed')
        setNote({ kind: 'failed', target, resolutionNote: note });
      // refused, or the request changed meanwhile: it is read again (R-6)
      else setNote({ kind: 'refused', message: outcome.message });
    } finally {
      sending.current = false;
    }
  };

  // G2: the dialog closes at once; the sending state and the result are shown here
  const confirm = () => {
    if (commentProblem(resolutionNote) === 'tooLong') {
      // spec 0012, G2: the dialog stays open with the error, nothing is sent
      setResolutionError(tr.requests.work.noteTooLong);
      resolutionRef.current?.focus();
      return;
    }

    confirmed.current = true;
    setConfirming(false);
    // blank is no note (spec 0012, G3)
    void send('completed', commentProblem(resolutionNote) === 'empty' ? undefined : resolutionNote);
  };

  const busy = change.isPending;
  // Once a step is done, its button goes: the page may still draw the old detail for a moment (old version; B-43).
  const doneStep = note?.kind === 'done' ? note.target : null;

  return (
    <Card aria-labelledby="request-work-title">
      <CardHeader>
        <CardTitle id="request-work-title">{text.title}</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col items-start gap-3">
        {request.canStartWork && doneStep !== 'inProgress' && (
          <Button type="button" size="sm" disabled={busy} onClick={() => void send('inProgress')}>
            {busy ? text.starting : text.start}
          </Button>
        )}
        {request.canComplete && doneStep !== 'completed' && (
          <AlertDialog
            open={confirming}
            onOpenChange={setConfirming}
            title={text.confirmTitle}
            description={text.confirmDescription}
            onCloseAutoFocus={(event) => {
              if (!confirmed.current) return; // cancel, Esc: back to "Tamamla" (AC-4)
              confirmed.current = false;
              event.preventDefault();
            }}
            trigger={
              <Button type="button" size="sm" disabled={busy}>
                {busy ? text.completing : text.complete}
              </Button>
            }
          >
            <div className="mb-4">
              <Field
                id={noteId}
                label={text.noteLabel}
                error={resolutionError}
                hint={<CharacterCount id={noteCountId} text={resolutionNote} />}
              >
                {(control) => (
                  <Textarea
                    {...control}
                    ref={resolutionRef}
                    aria-describedby={[control['aria-describedby'], noteCountId]
                      .filter(Boolean)
                      .join(' ')}
                    className="min-h-24"
                    value={resolutionNote}
                    onChange={(event) => {
                      setResolutionNote(event.target.value);
                      if (resolutionError) setResolutionError(undefined);
                    }}
                  />
                )}
              </Field>
            </div>
            <div className="flex flex-wrap justify-end gap-2">
              <AlertDialogCancel asChild>
                <Button type="button" variant="outline">
                  {text.cancel}
                </Button>
              </AlertDialogCancel>
              <Button type="button" onClick={confirm}>
                {text.complete}
              </Button>
            </div>
          </AlertDialog>
        )}

        {note?.kind === 'done' && (
          <p
            ref={noteRef}
            tabIndex={-1}
            role="status"
            className="flex items-center gap-2 text-sm focus-visible:outline-none"
          >
            <CircleCheck aria-hidden="true" className="size-4 text-success" />
            {note.target === 'inProgress' ? text.started : text.completed}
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
              disabled={busy}
              onClick={() => void send(note.target, note.resolutionNote)}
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
