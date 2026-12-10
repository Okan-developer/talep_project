import { CircleAlert, CircleCheck, RefreshCw } from 'lucide-react';
import { useEffect, useRef, useState, type FormEvent } from 'react';
import type { RequestDetail } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { formatDateTime } from '@/shared/lib/format';
import { Button } from '@/shared/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/ui/card';
import { Checkbox } from '@/shared/ui/checkbox';
import { Field } from '@/shared/ui/Field';
import { Textarea } from '@/shared/ui/textarea';
import { useAddComment } from './api';
import { CharacterCount } from './CharacterCount';
import { commentProblem } from './commentText';

const text = tr.requests.comments;
const fieldId = 'request-comment';
const countId = `${fieldId}-count`;

/** What the last sending said, shown under the form. */
type Note = { kind: 'done' } | { kind: 'refused'; message: string } | { kind: 'failed' };

/**
 * Spec 0012, R-1…R-6 and User experience: the "Yorumlar" part of the request detail — the comments, oldest first,
 * then the form. The server decides who may write and what (`canComment`, `canWriteInternalNote`) and leaves internal
 * notes out for a viewer without an IT role; this part shows what it is given.
 */
export function CommentsSection({ request }: { request: RequestDetail }) {
  const add = useAddComment(request.number);
  const [body, setBody] = useState('');
  const [internal, setInternal] = useState(false);
  const [error, setError] = useState<string | undefined>();
  const [note, setNote] = useState<Note | null>(null);
  const fieldRef = useRef<HTMLTextAreaElement>(null);
  const noteRef = useRef<HTMLParagraphElement>(null);
  const retryRef = useRef<HTMLButtonElement>(null);
  const sending = useRef(false);

  // The result takes the focus: the success or the refusal, or the retry button when the server could not be
  // reached (spec 0008 rule). A field error sends the focus back to the field.
  useEffect(() => {
    if (note?.kind === 'failed') retryRef.current?.focus();
    else if (note) noteRef.current?.focus();
  }, [note]);

  const send = async () => {
    if (sending.current) return; // a second press sends nothing
    const problem = commentProblem(body);
    if (problem) {
      // G4: checked here first, so nothing is sent
      setError(problem === 'empty' ? text.required : text.tooLong);
      fieldRef.current?.focus();
      return;
    }

    sending.current = true;
    try {
      const outcome = await add.mutateAsync({
        body,
        internal: internal && request.canWriteInternalNote,
      });
      if (outcome.kind === 'added') {
        setBody('');
        setInternal(false);
        setError(undefined);
        setNote({ kind: 'done' });
      } else if (outcome.kind === 'invalid') {
        setNote(null);
        setError(outcome.message);
        fieldRef.current?.focus();
      } else if (outcome.kind === 'failed') {
        setNote({ kind: 'failed' }); // the text stays, to be sent again
      } else {
        setNote({ kind: 'refused', message: outcome.message });
      }
    } finally {
      sending.current = false;
    }
  };

  const onSubmit = (event: FormEvent) => {
    event.preventDefault();
    void send();
  };

  const busy = add.isPending;

  return (
    <Card aria-labelledby="request-comments-title">
      <CardHeader>
        <CardTitle id="request-comments-title">{text.title}</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {request.comments.length === 0 ? (
          <p className="text-sm text-muted-foreground">{text.empty}</p>
        ) : (
          <ol className="flex flex-col gap-3">
            {request.comments.map((comment, index) => (
              <li
                key={`${index}-${comment.createdAt}`}
                className="flex flex-col gap-1 rounded-md border p-3 text-sm"
              >
                <p className="flex flex-wrap items-center gap-x-2 text-muted-foreground">
                  <span className="font-medium text-foreground">{comment.authorName}</span>
                  <span>· {formatDateTime(comment.createdAt)}</span>
                  {comment.kind !== 'comment' && (
                    <span className="rounded-sm border px-1.5 text-xs font-medium">
                      {text.kinds[comment.kind]}
                    </span>
                  )}
                </p>
                {/* plain text: React escapes it, line breaks are kept (docs/security.md, Input & output) */}
                <p className="break-words whitespace-pre-wrap">{comment.body}</p>
              </li>
            ))}
          </ol>
        )}

        {request.canComment && (
          <form noValidate onSubmit={onSubmit} className="flex flex-col items-start gap-3">
            <div className="w-full">
              <Field
                id={fieldId}
                label={text.label}
                error={error}
                hint={<CharacterCount id={countId} text={body} />}
              >
                {(control) => (
                  <Textarea
                    {...control}
                    ref={fieldRef}
                    aria-describedby={[control['aria-describedby'], countId]
                      .filter(Boolean)
                      .join(' ')}
                    className="min-h-24"
                    value={body}
                    onChange={(event) => {
                      setBody(event.target.value);
                      if (error) setError(undefined);
                    }}
                  />
                )}
              </Field>
            </div>
            {request.canWriteInternalNote && (
              <Checkbox
                id={`${fieldId}-internal`}
                label={text.internal}
                checked={internal}
                onChange={(event) => setInternal(event.target.checked)}
              />
            )}
            <Button type="submit" size="sm" disabled={busy}>
              {busy ? text.sending : text.send}
            </Button>
          </form>
        )}

        {note?.kind === 'done' && (
          <p
            ref={noteRef}
            tabIndex={-1}
            role="status"
            className="flex items-center gap-2 text-sm focus-visible:outline-none"
          >
            <CircleCheck aria-hidden="true" className="size-4 text-success" />
            {text.added}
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
              type="button"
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
