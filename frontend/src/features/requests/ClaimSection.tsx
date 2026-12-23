import { CircleAlert, CircleCheck, RefreshCw } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import type { RequestDetail } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { Button } from '@/shared/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/ui/card';
import { useClaimRequest } from './api';

const text = tr.requests.claim;

/** What the last claim said, shown in the section. */
type Note = { kind: 'claimed' } | { kind: 'refused'; message: string } | { kind: 'failed' };

/**
 * Spec 0020, R-7 and User experience: the "Üstlenme" part of the request detail — "Üstlen" while the server says the
 * user may claim the request now (`canClaim`), with no confirmation. The server decides who may claim it; the
 * button's absence is no permission check. Once the claim is done, or refused, the section stays for its note, with
 * no button unless the request may still be claimed.
 */
export function ClaimSection({ request }: { request: RequestDetail }) {
  const claim = useClaimRequest(request.number);
  const [note, setNote] = useState<Note | null>(null);
  const noteRef = useRef<HTMLParagraphElement>(null);
  const retryRef = useRef<HTMLButtonElement>(null);
  const sending = useRef(false);

  // The result replaces the button the user pressed: the focus goes to it — the success or the refusal, or the
  // retry button when the server could not be reached (spec 0008 rule).
  useEffect(() => {
    if (note?.kind === 'failed') retryRef.current?.focus();
    else if (note) noteRef.current?.focus();
  }, [note]);

  // The previous note stays until the new result replaces it, so a retry keeps the focus on its button.
  const send = async () => {
    if (sending.current) return; // a second press sends nothing
    sending.current = true;
    try {
      const outcome = await claim.mutateAsync({ version: request.version });
      if (outcome.kind === 'claimed') setNote({ kind: 'claimed' });
      else if (outcome.kind === 'failed') setNote({ kind: 'failed' });
      // refused, or the request changed meanwhile: it is read again (R-3, R-4)
      else setNote({ kind: 'refused', message: outcome.message });
    } finally {
      sending.current = false;
    }
  };

  if (!request.canClaim && !note) return null;

  const busy = claim.isPending;

  return (
    <Card aria-labelledby="request-claim-title">
      <CardHeader>
        <CardTitle id="request-claim-title">{text.title}</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col items-start gap-3">
        {/* Once claimed, no button: the page may still draw the old detail for a moment (canClaim, old version). */}
        {request.canClaim && note?.kind !== 'failed' && note?.kind !== 'claimed' && (
          <Button type="button" size="sm" disabled={busy} onClick={() => void send()}>
            {busy ? text.claiming : text.claim}
          </Button>
        )}

        {note?.kind === 'claimed' && (
          <p
            ref={noteRef}
            tabIndex={-1}
            role="status"
            className="flex items-center gap-2 text-sm focus-visible:outline-none"
          >
            <CircleCheck aria-hidden="true" className="size-4 text-success" />
            {text.claimed}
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
              onClick={() => void send()}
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
