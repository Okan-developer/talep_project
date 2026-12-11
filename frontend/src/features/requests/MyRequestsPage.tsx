import { FilePlus, Inbox } from 'lucide-react';
import { Link } from 'react-router';
import { tr } from '@/shared/i18n/tr';
import { formatDateTime } from '@/shared/lib/format';
import { buttonVariants } from '@/shared/ui/button';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Skeleton } from '@/shared/ui/skeleton';
import { useMyRequests } from './api';
import { ListFilterBar, ListResultLine, NoMatch } from './ListFilterBar';
import { statusOptions } from './listFilters';
import { Pagination } from './Pagination';
import { PriorityText, StatusText } from './RequestBadges';
import { lastPageOf } from './usePageClamp';
import { useListFilters } from './useListFilters';

const columns = tr.requests.fields;

/**
 * Spec 0004, R-7 and User experience: Taleplerim; spec 0009: its status filter and search. The status and
 * the search live in the address (R-5); the page number does not (spec 0004, G3) and goes back to 1
 * whenever they change (R-4). The filter's behavior is shared with Bana Atanan İşler (spec 0013).
 */
export function MyRequestsPage() {
  const {
    filters,
    requests,
    term,
    setTerm,
    submitSearch,
    chooseStatus,
    clearFilters,
    changePage,
    pastTheEnd,
    filterLoading,
    pageLoading,
    loading,
    tableRef,
    retryRef,
  } = useListFilters(statusOptions, useMyRequests);

  return (
    <div className="flex flex-col gap-6">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold tracking-tight">{tr.nav.myRequests}</h1>
        <Link to="/talepler/yeni" className={buttonVariants({ variant: 'outline', size: 'sm' })}>
          <FilePlus aria-hidden="true" />
          {tr.requests.mine.newRequest}
        </Link>
      </header>

      <ListFilterBar
        idPrefix="my-requests"
        options={statusOptions}
        status={filters.status}
        term={term}
        onTermChange={setTerm}
        onSubmit={submitSearch}
        onStatusChange={chooseStatus}
      />

      {requests.isPending || pastTheEnd ? (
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
      ) : !requests.data.hasAnyRequest ? (
        // No request at all, whatever the filters (spec 0009, AC-7)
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
          <ListResultLine
            count={requests.data.totalCount}
            filterLoading={filterLoading}
            loadingLabel={tr.requests.mine.loading}
          />
          {requests.data.totalCount === 0 ? (
            <NoMatch onClear={clearFilters} />
          ) : (
            <>
              {/* The scroll box would clip a ring drawn around the focused table, so the box draws it
                  (spec 0008, CB-1). */}
              <div className="overflow-x-auto rounded-xl border has-[>table:focus-visible]:ring-2 has-[>table:focus-visible]:ring-ring">
                <table
                  ref={tableRef}
                  tabIndex={-1}
                  aria-busy={loading}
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
                pageCount={lastPageOf(requests.data)}
                onChange={changePage}
                busy={loading}
                loading={pageLoading}
              />
            </>
          )}
        </>
      )}
    </div>
  );
}
