import { FilePlus, Inbox } from 'lucide-react';
import { useRef, useState } from 'react';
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

  // A page button can disappear on the new page; the focus moves to the list instead of falling to the
  // page body, so a keyboard user carries on from the rows (review 0004 round 1, L-3).
  const changePage = (next: number) => {
    setPage(next);
    tableRef.current?.focus();
  };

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
          <div className="overflow-x-auto rounded-xl border">
            <table
              ref={tableRef}
              tabIndex={-1}
              aria-busy={requests.isPlaceholderData}
              className="w-full text-left text-sm focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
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
          />
        </>
      )}
    </div>
  );
}

function Pagination({
  page,
  pageCount,
  onChange,
}: {
  page: number;
  pageCount: number;
  onChange: (page: number) => void;
}) {
  if (pageCount <= 1) return null;
  return (
    <nav aria-label={tr.requests.mine.pagination} className="flex items-center gap-3">
      {page > 1 && (
        <Button variant="outline" size="sm" onClick={() => onChange(page - 1)}>
          {tr.requests.mine.previous}
        </Button>
      )}
      <span className="text-sm text-muted-foreground">
        {tr.requests.mine.pageOf(page, pageCount)}
      </span>
      {page < pageCount && (
        <Button variant="outline" size="sm" onClick={() => onChange(page + 1)}>
          {tr.requests.mine.next}
        </Button>
      )}
    </nav>
  );
}
