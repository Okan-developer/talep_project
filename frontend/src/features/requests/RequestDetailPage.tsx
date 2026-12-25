import { CircleCheck, SearchX } from 'lucide-react';
import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router';
import { tr } from '@/shared/i18n/tr';
import { formatDateTime } from '@/shared/lib/format';
import { buttonVariants } from '@/shared/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/ui/card';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Skeleton } from '@/shared/ui/skeleton';
import type { RequestDetail } from '@/shared/api/client';
import { useRequest } from './api';
import { AssignmentSection } from './AssignmentSection';
import { ClaimSection } from './ClaimSection';
import { CommentsSection } from './CommentsSection';
import type { CreatedState } from './NewRequestPage';
import { PriorityText, StatusText } from './RequestBadges';
import { WorkSection } from './WorkSection';

function isCreatedState(state: unknown): state is CreatedState {
  return typeof state === 'object' && state !== null && 'created' in state;
}

/**
 * Takes the one-off "created" note out of the navigation state, so a reload or a direct visit does
 * not show it again (spec 0004, AC-4; plan 0004, risk 5).
 */
function useCreatedNote(number: string) {
  const location = useLocation();
  const navigate = useNavigate();
  const [created] = useState(
    () => isCreatedState(location.state) && location.state.created === number,
  );
  useEffect(() => {
    if (isCreatedState(location.state)) {
      void navigate(location.pathname, { replace: true, state: null });
    }
  }, [location.pathname, location.state, navigate]);
  return created;
}

/** A history line's text: an assignment names the person, a reassignment both (spec 0010, R-6). */
function historyText(line: RequestDetail['history'][number]) {
  if (line.kind === 'assigned') return tr.requests.assignedTo(line.assigneeName ?? '');
  if (line.kind === 'reassigned')
    return tr.requests.reassignedTo(line.previousAssigneeName ?? '', line.assigneeName ?? '');
  return tr.requests.historyKinds[line.kind];
}

/**
 * Spec 0004, R-8 and User experience: Talep detayı; spec 0010: the assignee and the "Atama" part; spec 0011:
 * the assignee's "İşlem" part; spec 0012: the "Yorumlar" part; spec 0020: the "Üstlenme" part; spec 0023: "Bırak" in
 * the "İşlem" part.
 */
export function RequestDetailPage() {
  const { requestNumber = '' } = useParams();
  const created = useCreatedNote(requestNumber);
  const request = useRequest(requestNumber);
  const fields = tr.requests.fields;
  // Whether the request was on screen: a "not found" that then replaces it takes the focus (review 2 L-1).
  const [shown, setShown] = useState(false);
  if (request.data && !shown) setShown(true);
  // Once the assignee could act, the "İşlem" part stays to show the result of the last step (spec 0011, G2),
  // but only while that person is still the assignee: reassigned to someone else, it goes (review 1 M-1).
  const canWork =
    !!request.data &&
    (request.data.canStartWork || request.data.canComplete || request.data.canRelease);
  const assigneeId = request.data?.assignee?.id ?? null;
  // Spec 0024 (B-44): only on the request the step was taken on. The route is not remounted on another request, and
  // coming back the part would start afresh without its note, so moving to another request ends it (spec 0024, S1).
  const [workedFor, setWorkedFor] = useState<{ number: string; assigneeId: string | null } | null>(
    null,
  );
  if (workedFor !== null && request.data && request.data.number !== workedFor.number)
    setWorkedFor(null);
  if (
    canWork &&
    request.data &&
    (workedFor?.number !== request.data.number || workedFor.assigneeId !== assigneeId)
  )
    setWorkedFor({ number: request.data.number, assigneeId });
  // Spec 0023: a release leaves no assignee; the part stays for its note on the request it was released from.
  const [releasedFrom, setReleasedFrom] = useState<string | null>(null);
  // review r1 L-2: the route is not remounted on another request; coming back, the part starts afresh
  if (releasedFrom !== null && request.data && request.data.number !== releasedFrom)
    setReleasedFrom(null);
  // review r3: once anyone holds it again — the user or someone else — the release is over for this page. The
  // release sets the detail it answered (no assignee) before `onReleased` runs (useReleaseRequest, onSuccess).
  const heldAgain = assigneeId !== null;
  if (releasedFrom !== null && heldAgain) setReleasedFrom(null);
  const showWork =
    canWork ||
    (!!request.data &&
      workedFor?.number === request.data.number &&
      workedFor.assigneeId === assigneeId) ||
    // review r2: only while nobody holds it — taken by someone else meanwhile, the part goes (review 1 M-1 rule)
    (!!request.data && releasedFrom === request.data.number && !heldAgain);
  // Spec 0020: once the claim was offered, its part stays to show the result of the claim (R-7, AC-8), but only on
  // that request: the route is not remounted when moving to another one (review 1 L-1).
  const [claimOfferedFor, setClaimOfferedFor] = useState<string | null>(null);
  const claimNumber = request.data?.number ?? null;
  if (request.data?.canClaim && claimOfferedFor !== claimNumber) setClaimOfferedFor(claimNumber);
  const showClaim =
    !!request.data && (request.data.canClaim || claimOfferedFor === request.data.number);

  if (request.isPending) {
    return (
      <div role="status" aria-label={tr.requests.detail.loading} className="flex flex-col gap-3">
        <Skeleton className="h-8 w-64" />
        <Skeleton className="h-40 w-full" />
      </div>
    );
  }

  if (request.isError) {
    return (
      <ErrorState
        message={tr.requests.detail.error}
        retryLabel={tr.systemStatus.retry}
        onRetry={() => void request.refetch()}
      />
    );
  }

  if (request.data === null) return <NotFound replacesRequest={shown} />;

  const detail = request.data;
  return (
    <div className="flex max-w-3xl flex-col gap-6">
      {created && (
        <p
          role="status"
          className="flex items-start gap-2 rounded-md border border-success p-3 text-sm"
        >
          <CircleCheck aria-hidden="true" className="mt-0.5 size-4 shrink-0 text-success" />
          {tr.requests.detail.created(detail.number)}
        </p>
      )}

      <header className="flex flex-col gap-1">
        <p className="text-sm font-medium text-muted-foreground">{detail.number}</p>
        <h1 className="text-2xl font-semibold tracking-tight break-words">{detail.title}</h1>
      </header>

      <Card>
        <CardContent className="pt-5">
          <dl className="grid gap-x-6 gap-y-3 text-sm sm:grid-cols-2">
            <Item label={fields.number} value={detail.number} />
            <Item label={fields.status} value={<StatusText status={detail.status} />} />
            <Item label={fields.itUnit} value={tr.requests.itUnits[detail.itUnit]} />
            <Item label={fields.category} value={detail.categoryName} />
            <Item label={fields.priority} value={<PriorityText priority={detail.priority} />} />
            <Item label={fields.createdAt} value={formatDateTime(detail.createdAt)} />
            <Item label={fields.assignee} value={detail.assignee?.name ?? tr.requests.unassigned} />
          </dl>
          <div className="mt-5 flex flex-col gap-1">
            <h2 className="text-sm font-medium text-muted-foreground">{fields.description}</h2>
            {/* plain text: React escapes it, line breaks are kept (docs/security.md, Input & output) */}
            <p className="text-sm break-words whitespace-pre-wrap">{detail.description}</p>
          </div>
        </CardContent>
      </Card>

      {detail.canAssign && <AssignmentSection request={detail} />}
      {showClaim && <ClaimSection key={detail.number} request={detail} />}
      {showWork && (
        <WorkSection
          key={detail.number}
          request={detail}
          onReleased={() => setReleasedFrom(detail.number)}
        />
      )}
      <CommentsSection request={detail} />

      <Card aria-labelledby="request-history-title">
        <CardHeader>
          <CardTitle id="request-history-title">{tr.requests.detail.history}</CardTitle>
        </CardHeader>
        <CardContent>
          <ol className="flex flex-col gap-2 text-sm">
            {detail.history.map((line, index) => (
              <li
                key={`${index}-${line.occurredAt}-${line.kind}`}
                className="flex flex-wrap gap-x-2"
              >
                <span className="font-medium">{historyText(line)}</span>
                <span className="text-muted-foreground">
                  {line.actorName} · {formatDateTime(line.occurredAt)} ·{' '}
                  <StatusText status={line.status} />
                </span>
              </li>
            ))}
          </ol>
        </CardContent>
      </Card>
    </div>
  );
}

function Item({ label, value }: { label: string; value: React.ReactNode }) {
  return (
    <div className="flex flex-col gap-0.5">
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="font-medium">{value}</dd>
    </div>
  );
}

/**
 * "Talep bulunamadı". When it replaces a request that was on screen (the user lost access to it meanwhile,
 * spec 0010, R-1), the element that had the focus is gone: the heading takes it, so the focus does not fall
 * to the page body (spec 0008 rule; review 2 L-1). A focus the user put somewhere else is left alone.
 */
function NotFound({ replacesRequest }: { replacesRequest: boolean }) {
  const heading = useRef<HTMLHeadingElement>(null);
  useLayoutEffect(() => {
    if (replacesRequest && document.activeElement === document.body) heading.current?.focus();
  }, [replacesRequest]);
  return (
    <div className="flex flex-col gap-6">
      <h1
        ref={heading}
        tabIndex={-1}
        className="text-2xl font-semibold tracking-tight focus-visible:outline-none"
      >
        {tr.requests.detail.notFoundTitle}
      </h1>
      <EmptyState
        icon={SearchX}
        description={tr.requests.detail.notFoundDescription}
        action={
          <Link to="/taleplerim" className={buttonVariants({ variant: 'outline', size: 'sm' })}>
            {tr.requests.detail.backToList}
          </Link>
        }
      />
    </div>
  );
}
