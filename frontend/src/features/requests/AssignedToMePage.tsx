import { Inbox } from 'lucide-react';
import { Link } from 'react-router';
import { tr } from '@/shared/i18n/tr';
import { formatDateTime } from '@/shared/lib/format';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Skeleton } from '@/shared/ui/skeleton';
import { useAssignedToMe } from './api';
import { ListFilterBar, ListResultLine, NoMatch } from './ListFilterBar';
import { assignedStatusOptions } from './listFilters';
import { Pagination } from './Pagination';
import { PriorityText, StatusText } from './RequestBadges';
import { lastPageOf } from './usePageClamp';
import { useListFilters } from './useListFilters';

const columns = tr.requests.fields;

/**
 * Spec 0011, R-1 and User experience: Bana Atanan İşler — the requests assigned to the user now, in every status,
 * newest first, 20 a page. The same list as Birim Talepleri (spec 0010) without the assignee column: it is the
 * user. Spec 0013: its status filter and search, with Taleplerim's behavior (spec 0009): they live in the
 * address, the page number does not (spec 0004, G3).
 */
export function AssignedToMePage() {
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
  } = useListFilters(assignedStatusOptions, useAssignedToMe);

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-2xl font-semibold tracking-tight">{tr.nav.assignedToMe}</h1>

      <ListFilterBar
        idPrefix="assigned"
        options={assignedStatusOptions}
        status={filters.status}
        term={term}
        onTermChange={setTerm}
        onSubmit={submitSearch}
        onStatusChange={chooseStatus}
      />

      {requests.isPending || pastTheEnd ? (
        <div
          role="status"
          aria-label={tr.requests.assigned.loading}
          className="flex flex-col gap-2"
        >
          <Skeleton className="h-9 w-full" />
          <Skeleton className="h-9 w-full" />
          <Skeleton className="h-9 w-full" />
        </div>
      ) : requests.isError ? (
        <ErrorState
          message={tr.requests.assigned.error}
          retryLabel={tr.systemStatus.retry}
          onRetry={() => void requests.refetch()}
          retryRef={retryRef}
        />
      ) : !requests.data.hasAnyAssigned ? (
        // Nothing assigned at all, whatever the filters (spec 0013, AC-7)
        <EmptyState
          icon={Inbox}
          title={tr.requests.assigned.emptyTitle}
          description={tr.requests.assigned.emptyDescription}
        />
      ) : (
        <>
          <ListResultLine
            count={requests.data.totalCount}
            filterLoading={filterLoading}
            loadingLabel={tr.requests.assigned.loading}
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
                  <caption className="sr-only">{tr.nav.assignedToMe}</caption>
                  <thead className="bg-muted/50 text-muted-foreground">
                    <tr>
                      {[
                        columns.number,
                        columns.title,
                        columns.category,
                        columns.requester,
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
                        <td className="px-3 py-2">{request.categoryName}</td>
                        <td className="px-3 py-2">{request.requesterName}</td>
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
