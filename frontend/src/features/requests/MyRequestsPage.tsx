import { FilePlus, Inbox, LoaderCircle, SearchX } from 'lucide-react';
import {
  useEffect,
  useEffectEvent,
  useLayoutEffect,
  useRef,
  useState,
  type FormEvent,
} from 'react';
import { Link, useLocation, useSearchParams } from 'react-router';
import { tr } from '@/shared/i18n/tr';
import { formatDateTime } from '@/shared/lib/format';
import { Button, buttonVariants } from '@/shared/ui/button';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Input } from '@/shared/ui/input';
import { Select } from '@/shared/ui/select';
import { Skeleton } from '@/shared/ui/skeleton';
import { useMyRequests } from './api';
import {
  normalizeSearch,
  readFilters,
  SEARCH_DELAY_MS,
  SEARCH_MAX,
  statusOptions,
  withFilters,
  type MyRequestsFilters,
} from './myRequestsFilters';
import { PriorityText, StatusText } from './RequestBadges';

const columns = tr.requests.fields;

/**
 * Spec 0004, R-7 and User experience: Taleplerim; spec 0009: its status filter and search. The status and
 * the search live in the address (R-5); the page number does not (spec 0004, G3) and goes back to 1
 * whenever they change (R-4).
 */
export function MyRequestsPage() {
  const [params, setParams] = useSearchParams();
  const location = useLocation();
  const filters = readFilters(params);
  const filterKey = `${filters.status}\n${filters.search}`;

  // The page belongs to one set of filters: other filters start again from page 1 (R-4; plan 0009, Risk 8).
  // The page is reset, not only ignored, so filters used before do not bring their old page back
  // (review 0009 round 1, M-1).
  const [paging, setPaging] = useState({ filterKey, page: 1 });
  if (paging.filterKey !== filterKey) setPaging({ filterKey, page: 1 });
  const page = paging.filterKey === filterKey ? paging.page : 1;
  const requests = useMyRequests({ ...filters, page });

  // What the search box shows. It follows the address whenever the address changes from outside the box
  // — the menu, "Filtreleri temizle", the browser's back button (R-5; plan 0009, Risk 9). A search the
  // box applied itself leaves the box alone, so a key typed while it applies is never lost; that is used
  // once, so a later return to the same search from outside (the back button) updates the box again
  // (review 0009 round 1, M-2). An outside change that leaves the search as it was (the menu) is handled
  // by the `location.key` effect below, which also drops a search still waiting to apply.
  const [term, setTerm] = useState(filters.search);
  const [shownSearch, setShownSearch] = useState(filters.search);
  const [appliedSearch, setAppliedSearch] = useState<string | null>(null);
  if (shownSearch !== filters.search) {
    setShownSearch(filters.search);
    if (filters.search === appliedSearch) setAppliedSearch(null);
    else if (normalizeSearch(term) !== filters.search) setTerm(filters.search);
  }

  const tableRef = useRef<HTMLTableElement>(null);
  const retryRef = useRef<HTMLButtonElement>(null);
  const pageChanged = useRef(false);
  // "Filtreleri temizle" removes itself with the empty result; the list that replaces it takes the focus
  // (spec 0008 rule; 0009 ship review).
  const filtersCleared = useRef(false);
  // Set by the page's own address changes, so any other change (the menu, the back button) is told apart.
  const ownNavigation = useRef(false);
  // Which change the list is loading for: the page area says a page is loading (spec 0004, AC-14), the
  // result line says a filter is loading (spec 0009, AC-10); never both at once.
  const [loadingFor, setLoadingFor] = useState<'page' | 'filter'>('page');
  const searchTimer = useRef<ReturnType<typeof setTimeout>>(undefined);

  // A filter change keeps the focus where the user is; only a page change moves it (plan 0009, Risk 10).
  const applyFilters = (changes: Partial<MyRequestsFilters>) => {
    pageChanged.current = false;
    ownNavigation.current = true;
    setLoadingFor('filter');
    // only a search that changes the address is awaited there; any other would never be used up
    const search = changes.search === undefined ? null : normalizeSearch(changes.search);
    setAppliedSearch(search !== null && search !== filters.search ? search : null);
    setParams((current) => withFilters(current, changes), { replace: true });
  };

  // The search applies once the user stops typing for a moment (R-4). It applies on the address as it is
  // then, not as it was when the typing started: a status chosen in between is kept (0009 ship review).
  const applyTypedSearch = useEffectEvent((typed: string) => applyFilters({ search: typed }));
  useEffect(() => {
    if (normalizeSearch(term) === filters.search) return;
    searchTimer.current = setTimeout(() => applyTypedSearch(term), SEARCH_DELAY_MS);
    return () => clearTimeout(searchTimer.current);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- runs on typing only
  }, [term]);

  // Enter applies at once (R-4).
  const submitSearch = (event: FormEvent) => {
    event.preventDefault();
    clearTimeout(searchTimer.current);
    if (normalizeSearch(term) !== filters.search) applyFilters({ search: term });
  };

  // An address change the page did not make itself — the menu (R-5), the back button — drops a search
  // still waiting to apply and shows the address's own search in the box (0009 ship review).
  useEffect(() => {
    if (ownNavigation.current) {
      ownNavigation.current = false;
      return;
    }
    clearTimeout(searchTimer.current);
    setTerm(filters.search);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- runs on each address change only
  }, [location.key]);

  const clearFilters = () => {
    filtersCleared.current = true;
    clearTimeout(searchTimer.current);
    setTerm('');
    applyFilters({ status: '', search: '' });
  };

  // A page button can disappear on the new page; the focus moves to the list instead of falling to the
  // page body, so a keyboard user carries on from the rows (review 0004 round 1, L-3).
  const changePage = (next: number) => {
    pageChanged.current = true;
    setLoadingFor('page');
    setPaging({ filterKey, page: next });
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

  useLayoutEffect(() => {
    if (!filtersCleared.current || requests.isPlaceholderData) return;
    filtersCleared.current = false;
    if (document.activeElement !== document.body) return;
    if (requests.isError) retryRef.current?.focus();
    else tableRef.current?.focus();
  }, [requests.isError, requests.isPlaceholderData, requests.data]);

  const loading = requests.isPlaceholderData;

  return (
    <div className="flex flex-col gap-6">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold tracking-tight">{tr.nav.myRequests}</h1>
        <Link to="/talepler/yeni" className={buttonVariants({ variant: 'outline', size: 'sm' })}>
          <FilePlus aria-hidden="true" />
          {tr.requests.mine.newRequest}
        </Link>
      </header>

      <section aria-label={tr.requests.mine.filters} className="grid gap-3 sm:grid-cols-2">
        <form role="search" onSubmit={submitSearch} className="flex flex-col gap-1.5">
          <label htmlFor="my-requests-search" className="text-sm font-medium">
            {tr.requests.mine.search}
          </label>
          <Input
            id="my-requests-search"
            type="search"
            value={term}
            maxLength={SEARCH_MAX}
            placeholder={tr.requests.mine.searchHint}
            onChange={(event) => setTerm(event.target.value)}
          />
        </form>
        <div className="flex flex-col gap-1.5">
          <label htmlFor="my-requests-status" className="text-sm font-medium">
            {columns.status}
          </label>
          <Select
            id="my-requests-status"
            value={filters.status}
            onChange={(event) =>
              applyFilters({ status: event.target.value as MyRequestsFilters['status'] })
            }
          >
            <option value="">{tr.requests.mine.allStatuses}</option>
            {statusOptions.map((status) => (
              <option key={status} value={status}>
                {tr.requests.statuses[status]}
              </option>
            ))}
          </Select>
        </div>
      </section>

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
          {/* The result count is said whenever the list changes (R-4); a filter that is loading is said
              here too, while the previous list stays on screen (AC-10). */}
          <p
            role="status"
            aria-live="polite"
            className="flex min-h-5 items-center gap-2 text-sm text-muted-foreground"
          >
            {loading && loadingFor === 'filter' ? (
              <>
                <LoaderCircle aria-hidden="true" className="size-4 animate-spin" />
                {tr.requests.mine.loading}
              </>
            ) : (
              tr.requests.mine.found(requests.data.totalCount)
            )}
          </p>
          {requests.data.totalCount === 0 ? (
            <EmptyState
              icon={SearchX}
              title={tr.requests.mine.noMatchTitle}
              description={tr.requests.mine.noMatchDescription}
              action={
                <Button size="sm" variant="outline" onClick={clearFilters}>
                  {tr.requests.mine.clearFilters}
                </Button>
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
                busy={loading}
                loading={loading && loadingFor === 'page'}
              />
            </>
          )}
        </>
      )}
    </div>
  );
}

/**
 * While the next page loads, the previous page stays on screen (keepPreviousData); the loading state is
 * then said here, visibly, and the page buttons wait (spec 0004, AC-14; review 0004 round 2, L-2). The
 * buttons also wait while a filter loads (`busy`), but the result line says that one.
 */
function Pagination({
  page,
  pageCount,
  onChange,
  busy,
  loading,
}: {
  page: number;
  pageCount: number;
  onChange: (page: number) => void;
  busy: boolean;
  loading: boolean;
}) {
  if (pageCount <= 1) return null;
  return (
    <nav aria-label={tr.requests.mine.pagination} className="flex flex-wrap items-center gap-3">
      {page > 1 && (
        <Button variant="outline" size="sm" disabled={busy} onClick={() => onChange(page - 1)}>
          {tr.requests.mine.previous}
        </Button>
      )}
      <span className="text-sm text-muted-foreground">
        {tr.requests.mine.pageOf(page, pageCount)}
      </span>
      {page < pageCount && (
        <Button variant="outline" size="sm" disabled={busy} onClick={() => onChange(page + 1)}>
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
