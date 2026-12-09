import { CircleCheck, SearchX } from 'lucide-react';
import { useEffect, useState } from 'react';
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
import type { CreatedState } from './NewRequestPage';
import { PriorityText, StatusText } from './RequestBadges';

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

/** Spec 0004, R-8 and User experience: Talep detayı; spec 0010: the assignee and the "Atama" part. */
export function RequestDetailPage() {
  const { requestNumber = '' } = useParams();
  const created = useCreatedNote(requestNumber);
  const request = useRequest(requestNumber);
  const fields = tr.requests.fields;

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

  if (request.data === null) {
    return (
      <div className="flex flex-col gap-6">
        <h1 className="text-2xl font-semibold tracking-tight">
          {tr.requests.detail.notFoundTitle}
        </h1>
        <EmptyState
          icon={SearchX}
          title={tr.requests.detail.notFoundTitle}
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

      <Card aria-labelledby="request-history-title">
        <CardHeader>
          <CardTitle id="request-history-title">{tr.requests.detail.history}</CardTitle>
        </CardHeader>
        <CardContent>
          <ol className="flex flex-col gap-2 text-sm">
            {detail.history.map((line) => (
              <li key={`${line.occurredAt}-${line.kind}`} className="flex flex-wrap gap-x-2">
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
