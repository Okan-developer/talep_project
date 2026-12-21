import { Building2, Inbox } from 'lucide-react';
import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import type { UnitAssigneeChoice, UnitRequestPage } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { formatDateTime } from '@/shared/lib/format';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Skeleton } from '@/shared/ui/skeleton';
import { useUnitRequests } from './api';
import { AssigneeSelect } from './AssigneeSelect';
import { ListFilterBar, ListResultLine, NoMatch } from './ListFilterBar';
import { statusOptions, UNASSIGNED } from './listFilters';
import { Pagination } from './Pagination';
import { PriorityText, StatusText } from './RequestBadges';
import { lastPageOf } from './usePageClamp';
import { useListFilters } from './useListFilters';

const columns = tr.requests.fields;

/**
 * Spec 0010, R-3 and User experience: Birim Talepleri — every request of the unit the user manages, newest
 * first, 20 a page. Spec 0016: its status filter (the 9 statuses) and search, with Taleplerim's behavior
 * (spec 0009): they live in the address, the page number does not (spec 0004, G3). Spec 0017: its assignee
 * choice, whose people come with every page of the list (R-2, G2). Spec 0018: the unit's staff get the forwarded
 * view — their units' forwarded, unassigned requests, with a description, the search only and no assignee column
 * (R-3, R-7); a status or an assignee in the address is not used there (G3).
 */
export function UnitRequestsPage() {
  const {
    filters,
    requests,
    term,
    setTerm,
    submitSearch,
    chooseStatus,
    chooseAssignee,
    clearFilters,
    changePage,
    pastTheEnd,
    filterLoading,
    pageLoading,
    loading,
    tableRef,
    retryRef,
  } = useListFilters(statusOptions, useUnitRequests, true);

  // The filter bar shows once a page has said which view it is, and stays through filter changes and errors; a
  // user who neither manages nor works in a unit never sees it (spec 0016, G1; plan 0016, Risk 3; spec 0018, R-3).
  const [scope, setScope] = useState<UnitRequestPage['scope'] | undefined>(undefined);
  const loadedScope = requests.isSuccess ? requests.data.scope : undefined;
  if (loadedScope !== undefined && loadedScope !== scope) setScope(loadedScope);
  const forwarded = scope === 'forwarded';

  // The assignee's people are those of the latest answer for the filters on screen; they stay through a loading
  // filter and an error (spec 0017, G3).
  const answered = requests.isSuccess && !requests.isPlaceholderData ? requests.data : undefined;
  const [choices, setChoices] = useState<readonly UnitAssigneeChoice[]>([]);
  if (answered && answered.assignees !== choices) setChoices(answered.assignees);

  // A person who is not one of the choices — another unit's, nobody, or one who has just dropped out — is
  // "Tümü" without an error: the address loses them and the list is read again, loading meanwhile, never showing
  // their empty result (R-6, G4; plan 0017, Risk 3).
  // Only a fresh answer decides it: one kept from before may predate the person's return (review 0017 r1, L-1).
  // The forwarded view has no assignee choice: an assignee in its address is left alone, not dropped (spec 0018, G3).
  const unknownAssignee =
    answered !== undefined &&
    answered.scope === 'managed' &&
    !requests.isFetching &&
    filters.assignee !== '' &&
    filters.assignee !== UNASSIGNED &&
    !answered.assignees.some((choice) => choice.id.toLowerCase() === filters.assignee);
  // While "Tümü" loads, the screen keeps the person's empty answer as its placeholder: the skeleton stays until
  // the first real answer or an error (review 0017 round 1, M-1).
  const [dropping, setDropping] = useState(false);
  if (unknownAssignee && !dropping) setDropping(true);
  if (dropping && (requests.isError || (answered !== undefined && !unknownAssignee)))
    setDropping(false);
  useEffect(() => {
    if (unknownAssignee) chooseAssignee('');
    // eslint-disable-next-line react-hooks/exhaustive-deps -- runs when the answer says the person is unknown
  }, [unknownAssignee]);

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">{tr.nav.unitRequests}</h1>
        {forwarded ? (
          <p className="text-sm text-muted-foreground">{tr.requests.unit.forwardedDescription}</p>
        ) : null}
      </div>

      {forwarded ? (
        <ListFilterBar
          idPrefix="unit"
          options={statusOptions}
          status=""
          term={term}
          onTermChange={setTerm}
          onSubmit={submitSearch}
          onStatusChange={chooseStatus}
          withStatus={false}
        />
      ) : scope === 'managed' ? (
        <ListFilterBar
          idPrefix="unit"
          options={statusOptions}
          status={filters.status}
          term={term}
          onTermChange={setTerm}
          onSubmit={submitSearch}
          onStatusChange={chooseStatus}
          assignee={
            <AssigneeSelect
              id="unit-assignee"
              value={unknownAssignee ? '' : filters.assignee}
              choices={choices}
              onChange={chooseAssignee}
            />
          }
        />
      ) : null}

      {requests.isPending || pastTheEnd || unknownAssignee || dropping ? (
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
      ) : requests.data.scope === null ? (
        <EmptyState
          icon={Building2}
          title={tr.requests.unit.noUnitTitle}
          description={tr.requests.unit.noUnitDescription}
        />
      ) : !requests.data.hasAnyInUnit ? (
        // Nothing in the unit at all, whatever the filters (spec 0016, AC-7); nothing waiting (spec 0018, R-7)
        requests.data.scope === 'forwarded' ? (
          <EmptyState
            icon={Inbox}
            title={tr.requests.unit.forwardedEmptyTitle}
            description={tr.requests.unit.forwardedEmptyDescription}
          />
        ) : (
          <EmptyState
            icon={Inbox}
            title={tr.requests.unit.emptyTitle}
            description={tr.requests.unit.emptyDescription}
          />
        )
      ) : (
        <>
          <div className="flex flex-wrap items-center gap-2 text-sm text-muted-foreground">
            {requests.data.unit ? (
              <>
                <span>{tr.requests.itUnits[requests.data.unit]}</span>
                <span aria-hidden="true">·</span>
              </>
            ) : null}
            <ListResultLine
              count={requests.data.totalCount}
              filterLoading={filterLoading}
              loadingLabel={tr.requests.unit.loading}
            />
          </div>
          {requests.data.totalCount === 0 ? (
            <NoMatch
              onClear={clearFilters}
              description={
                requests.data.scope === 'forwarded'
                  ? tr.requests.unit.forwardedNoMatchDescription
                  : undefined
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
                        // always empty in the forwarded view, so not shown there (spec 0018, G2)
                        ...(requests.data.scope === 'forwarded' ? [] : [columns.assignee]),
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
                        {requests.data.scope === 'forwarded' ? null : (
                          <td className="px-3 py-2">
                            {request.assigneeName ?? tr.requests.unassigned}
                          </td>
                        )}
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
