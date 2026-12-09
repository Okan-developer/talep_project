import { CircleAlert, CircleCheck, RefreshCw } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import type { RequestDetail } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { AlertDialog, AlertDialogCancel } from '@/shared/ui/alert-dialog';
import { Button } from '@/shared/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/ui/card';
import { useChangeStatus, type WorkTarget } from './api';

const text = tr.requests.work;

/** What the last step said, shown in the section. */
type Note =
  | { kind: 'done'; target: WorkTarget }
  | { kind: 'refused'; message: string }
  | { kind: 'failed'; target: WorkTarget };

/**
 * Spec 0011, R-2…R-4 / R-6 and User experience: the assignee's part of the request detail — "İşleme al" while the
 * request is "Atandı", "Tamamla" (after a confirmation) while it is "İşlemde". The server decides who may move it
 * and where to (`canStartWork`, `canComplete`); once the last step is done the section stays for its note, with
 * no button (G2).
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

  // The result replaces the button the user pressed: the focus goes to it — the success or the refusal, or the
  // retry button when the server could not be reached (spec 0008 rule).
  useEffect(() => {
    if (note?.kind === 'failed') retryRef.current?.focus();
    else if (note) noteRef.current?.focus();
  }, [note]);

  // The previous note stays until the new result replaces it, so a retry keeps the focus on its button.
  const send = async (target: WorkTarget) => {
    if (sending.current) return; // a second press sends nothing
    sending.current = true;
    try {
      const outcome = await change.mutateAsync({ status: target, version: request.version });
      if (outcome.kind === 'moved') setNote({ kind: 'done', target });
      else if (outcome.kind === 'failed') setNote({ kind: 'failed', target });
      // refused, or the request changed meanwhile: it is read again (R-6)
      else setNote({ kind: 'refused', message: outcome.message });
    } finally {
      sending.current = false;
    }
  };

  // G2: the dialog closes at once; the sending state and the result are shown here
  const confirm = () => {
    confirmed.current = true;
    setConfirming(false);
    void send('completed');
  };

  const busy = change.isPending;

  return (
    <Card aria-labelledby="request-work-title">
      <CardHeader>
        <CardTitle id="request-work-title">{text.title}</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col items-start gap-3">
        {request.canStartWork && (
          <Button type="button" size="sm" disabled={busy} onClick={() => void send('inProgress')}>
            {busy ? text.starting : text.start}
          </Button>
        )}
        {request.canComplete && (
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
              onClick={() => void send(note.target)}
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
