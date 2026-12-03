import { FilePlus, Inbox, LoaderCircle } from 'lucide-react';
import { useLayoutEffect, useRef, useState } from 'react';
import { Link } from 'react-router';
import { tr } from '@/shared/i18n/tr';
import { formatDateTime } from '@/shared/lib/format';
import { Button, buttonVariants } from '@/shared/ui/button';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Skeleton } from '@/shared/ui/skeleton';
import { useMyRequests } from './api';
import { PriorityText, StatusText } from './RequestBadges';

const columns = tr.requests.fields;

/** Spec 0004, R-7 and User experience: Taleplerim. The page number is not kept in the address (G3). */
export function MyRequestsPage() {
  const [page, setPage] = useState(1);
  const requests = useMyRequests(page);
  const tableRef = useRef<HTMLTableElement>(null);
  const retryRef = useRef<HTMLButtonElement>(null);
  const pageChanged = useRef(false);

  // A page button can disappear on the new page; the focus moves to the list instead of falling to the
  // page body, so a keyboard user carries on from the rows (review 0004 round 1, L-3).
  const changePage = (next: number) => {
    pageChanged.current = true;
    setPage(next);
    tableRef.current?.focus();
  };

  // One rule for where the focus goes once the user has changed page (spec 0008): whatever replaces
  // the element that had the focus takes it over — the error's retry button when the page fails
  // (PB-3, CB-3), the list again when the error goes away on a retry (CB-2). A layout effect, so the
  // focus moves before the screen is painted and nobody sees it on the page body. Without a page
  // change (first load, its error and retry) the focus is left alone (PB-4). Only a focus that fell to
  // the page body with the removed element is moved: a page that comes back by itself (reconnect)
  // never pulls the focus from where the user put it (review 0008 round 1, L-1).
  useLayoutEffect(() => {
    if (!pageChanged.current) return;
    if (document.activeElement !== document.body) return;
    if (requests.isError) retryRef.current?.focus();
    else tableRef.current?.focus();
  }, [requests.isError]);

  return (
    <div className="flex flex-col gap-6">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold tracking-tight">{tr.nav.myRequests}</h1>
        <Link to="/talepler/yeni" className={buttonVariants({ variant: 'outline', size: 'sm' })}>
          <FilePlus aria-hidden="true" />
          {tr.requests.mine.newRequest}
        </Link>
      </header>

      {requests.isPending ? (
        <div role="status" aria-label={tr.requests.mine.loading} className="flex flex-col gap-2">
          <Skeleton className="h-9 w-full" />
          <Skeleton className="h-9 w-full" />
          <Skeleton className="h-9 w-full" />
        </div>
      ) : requests.isError ? (
        <ErrorState
          message={tr.requests.mine.error}
          retryLabel={tr.systemStatus.retry}
          onRetry={() => void requests.refetch()}
          retryRef={retryRef}
        />
      ) : requests.data.totalCount === 0 ? (
        <EmptyState
          icon={Inbox}
          title={tr.requests.mine.emptyTitle}
          description={tr.requests.mine.emptyDescription}
          action={
            <Link to="/talepler/yeni" className={buttonVariants({ size: 'sm' })}>
              <FilePlus aria-hidden="true" />
              {tr.requests.mine.newRequest}
            </Link>
          }
        />
      ) : (
        <>
          {/* The scroll box would clip a ring drawn around the focused table, so the box draws it
              (spec 0008, CB-1). */}
          <div className="overflow-x-auto rounded-xl border has-[>table:focus-visible]:ring-2 has-[>table:focus-visible]:ring-ring">
            <table
              ref={tableRef}
              tabIndex={-1}
              aria-busy={requests.isPlaceholderData}
              className="w-full text-left text-sm focus-visible:outline-none"
            >
              <caption className="sr-only">{tr.nav.myRequests}</caption>
              <thead className="bg-muted/50 text-muted-foreground">
                <tr>
                  {[
                    columns.number,
                    columns.title,
                    columns.itUnit,
                    columns.category,
                    columns.priority,
                    columns.status,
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
                    <td className="px-3 py-2 whitespace-nowrap">
                      {tr.requests.itUnits[request.itUnit]}
                    </td>
                    <td className="px-3 py-2">{request.categoryName}</td>
                    <td className="px-3 py-2">
                      <PriorityText priority={request.priority} />
                    </td>
                    <td className="px-3 py-2">
                      <StatusText status={request.status} />
                    </td>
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
            pageCount={Math.ceil(requests.data.totalCount / requests.data.pageSize)}
            onChange={changePage}
            loading={requests.isPlaceholderData}
          />
        </>
      )}
    </div>
  );
}

/**
 * While the next page loads, the previous page stays on screen (keepPreviousData); the loading state is
 * then said here, visibly, and the page buttons wait (spec 0004, AC-14; review 0004 round 2, L-2).
 */
function Pagination({
  page,
  pageCount,
  onChange,
  loading,
}: {
  page: number;
  pageCount: number;
  onChange: (page: number) => void;
  loading: boolean;
}) {
  if (pageCount <= 1) return null;
  return (
    <nav aria-label={tr.requests.mine.pagination} className="flex flex-wrap items-center gap-3">
      {page > 1 && (
        <Button variant="outline" size="sm" disabled={loading} onClick={() => onChange(page - 1)}>
          {tr.requests.mine.previous}
        </Button>
      )}
      <span className="text-sm text-muted-foreground">
        {tr.requests.mine.pageOf(page, pageCount)}
      </span>
      {page < pageCount && (
        <Button variant="outline" size="sm" disabled={loading} onClick={() => onChange(page + 1)}>
          {tr.requests.mine.next}
        </Button>
      )}
      <span role="status" className="flex items-center gap-2 text-sm text-muted-foreground">
        {loading && (
          <>
            <LoaderCircle aria-hidden="true" className="size-4 animate-spin" />
            {tr.requests.mine.loading}
          </>
        )}
      </span>
    </nav>
  );
}
