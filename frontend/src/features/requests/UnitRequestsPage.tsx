import { Building2, Inbox } from 'lucide-react';
import { useLayoutEffect, useRef, useState } from 'react';
import { Link } from 'react-router';
import { tr } from '@/shared/i18n/tr';
import { formatDateTime } from '@/shared/lib/format';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Skeleton } from '@/shared/ui/skeleton';
import { useUnitRequests } from './api';
import { Pagination } from './Pagination';
import { PriorityText, StatusText } from './RequestBadges';
import { lastPageOf, usePageClamp } from './usePageClamp';

const columns = tr.requests.fields;

/**
 * Spec 0010, R-3 and User experience: Birim Talepleri — every request of the unit the user manages, newest
 * first, 20 a page. The page number is not in the address, as on Taleplerim (spec 0004, G3).
 */
export function UnitRequestsPage() {
  const [page, setPage] = useState(1);
  const requests = useUnitRequests(page);
  const tableRef = useRef<HTMLTableElement>(null);
  const retryRef = useRef<HTMLButtonElement>(null);
  // Set when the user changes page or the list moves back from a page past its end (R-9): whatever then
  // replaces the element that had the focus takes it over (spec 0008 rule).
  const pageChanged = useRef(false);

  const changePage = (next: number) => {
    pageChanged.current = true;
    setPage(next);
    tableRef.current?.focus();
  };

  const pastTheEnd = usePageClamp(requests.data, (last) => {
    pageChanged.current = true;
    setPage(last);
  });

  // Only a focus that fell to the page body with the removed element is moved (spec 0008; review 0008
  // round 1, L-1). A layout effect, so nobody sees the focus on the page body.
  useLayoutEffect(() => {
    if (!pageChanged.current || requests.isPlaceholderData || pastTheEnd) return;
    if (document.activeElement !== document.body) return;
    if (requests.isError) retryRef.current?.focus();
    else tableRef.current?.focus();
  }, [requests.isError, requests.isPlaceholderData, requests.data, pastTheEnd]);

  const loading = requests.isPlaceholderData;

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-2xl font-semibold tracking-tight">{tr.nav.unitRequests}</h1>

      {requests.isPending || pastTheEnd ? (
        <div role="status" aria-label={tr.requests.unit.loading} className="flex flex-col gap-2">
          <Skeleton className="h-9 w-full" />
          <Skeleton className="h-9 w-full" />
          <Skeleton className="h-9 w-full" />
        </div>
      ) : requests.isError ? (
        <ErrorState
          message={tr.requests.unit.error}
          retryLabel={tr.systemStatus.retry}
          onRetry={() => void requests.refetch()}
          retryRef={retryRef}
        />
      ) : requests.data.unit === null ? (
        <EmptyState
          icon={Building2}
          title={tr.requests.unit.noUnitTitle}
          description={tr.requests.unit.noUnitDescription}
        />
      ) : requests.data.totalCount === 0 ? (
        <EmptyState
          icon={Inbox}
          title={tr.requests.unit.emptyTitle}
          description={tr.requests.unit.emptyDescription}
        />
      ) : (
        <>
          <p className="text-sm text-muted-foreground">
            {tr.requests.itUnits[requests.data.unit]} ·{' '}
            {tr.requests.unit.found(requests.data.totalCount)}
          </p>
          {/* The scroll box would clip a ring drawn around the focused table, so the box draws it
              (spec 0008, CB-1). */}
          <div className="overflow-x-auto rounded-xl border has-[>table:focus-visible]:ring-2 has-[>table:focus-visible]:ring-ring">
            <table
              ref={tableRef}
              tabIndex={-1}
              aria-busy={loading}
              className="w-full text-left text-sm focus-visible:outline-none"
            >
              <caption className="sr-only">{tr.nav.unitRequests}</caption>
              <thead className="bg-muted/50 text-muted-foreground">
                <tr>
                  {[
                    columns.number,
                    columns.title,
                    columns.category,
                    columns.requester,
                    columns.priority,
                    columns.status,
                    columns.assignee,
                    columns.createdAt,
                  ].map((column) => (
                    <th
                      key={column}
                      scope="col"
                      className="px-3 py-2 font-medium whitespace-nowrap"
                    >
                      {column}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {requests.data.items.map((request) => (
                  <tr key={request.number} className="border-t">
                    <td className="px-3 py-2 whitespace-nowrap">
                      <Link
                        to={`/talepler/${request.number}`}
                        className="font-medium underline-offset-4 hover:underline focus-visible:rounded-sm focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
                      >
                        {request.number}
                      </Link>
                    </td>
                    <td className="px-3 py-2">{request.title}</td>
                    <td className="px-3 py-2">{request.categoryName}</td>
                    <td className="px-3 py-2">{request.requesterName}</td>
                    <td className="px-3 py-2">
                      <PriorityText priority={request.priority} />
                    </td>
                    <td className="px-3 py-2">
                      <StatusText status={request.status} />
                    </td>
                    <td className="px-3 py-2">{request.assigneeName ?? tr.requests.unassigned}</td>
                    <td className="px-3 py-2 whitespace-nowrap">
                      {formatDateTime(request.createdAt)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pagination
            page={requests.data.page}
            pageCount={lastPageOf(requests.data)}
            onChange={changePage}
            busy={loading}
            loading={loading}
          />
        </>
      )}
    </div>
  );
}
