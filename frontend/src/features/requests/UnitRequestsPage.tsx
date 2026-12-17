import { Building2, Inbox } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router';
import type { UnitRequestPage } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { formatDateTime } from '@/shared/lib/format';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Skeleton } from '@/shared/ui/skeleton';
import { useUnitRequests } from './api';
import { ListFilterBar, ListResultLine, NoMatch } from './ListFilterBar';
import { statusOptions } from './listFilters';
import { Pagination } from './Pagination';
import { PriorityText, StatusText } from './RequestBadges';
import { lastPageOf } from './usePageClamp';
import { useListFilters } from './useListFilters';

const columns = tr.requests.fields;

/**
 * Spec 0010, R-3 and User experience: Birim Talepleri — every request of the unit the user manages, newest
 * first, 20 a page. Spec 0016: its status filter (the 9 statuses) and search, with Taleplerim's behavior
 * (spec 0009): they live in the address, the page number does not (spec 0004, G3).
 */
export function UnitRequestsPage() {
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
  } = useListFilters(statusOptions, useUnitRequests);

  // The filter bar shows once a page has said the user manages a unit, and stays through filter changes and
  // errors; a user who manages none never sees it (spec 0016, G1; plan 0016, Risk 3).
  const [unit, setUnit] = useState<UnitRequestPage['unit'] | undefined>(undefined);
  const loadedUnit = requests.isSuccess ? requests.data.unit : undefined;
  if (loadedUnit !== undefined && loadedUnit !== unit) setUnit(loadedUnit);

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-2xl font-semibold tracking-tight">{tr.nav.unitRequests}</h1>

      {unit ? (
        <ListFilterBar
          idPrefix="unit"
          options={statusOptions}
          status={filters.status}
          term={term}
          onTermChange={setTerm}
          onSubmit={submitSearch}
          onStatusChange={chooseStatus}
        />
      ) : null}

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
      ) : !requests.data.hasAnyInUnit ? (
        // Nothing in the unit at all, whatever the filters (spec 0016, AC-7)
        <EmptyState
          icon={Inbox}
          title={tr.requests.unit.emptyTitle}
          description={tr.requests.unit.emptyDescription}
        />
      ) : (
        <>
          <div className="flex flex-wrap items-center gap-2 text-sm text-muted-foreground">
            <span>{tr.requests.itUnits[requests.data.unit]}</span>
            <span aria-hidden="true">·</span>
            <ListResultLine
              count={requests.data.totalCount}
              filterLoading={filterLoading}
              loadingLabel={tr.requests.unit.loading}
            />
          </div>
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
                        <td className="px-3 py-2">
                          {request.assigneeName ?? tr.requests.unassigned}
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
