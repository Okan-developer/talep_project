import type { UseQueryResult } from '@tanstack/react-query';
import {
  useEffect,
  useEffectEvent,
  useLayoutEffect,
  useRef,
  useState,
  type FormEvent,
} from 'react';
import { useLocation, useSearchParams } from 'react-router';
import { focusListTop } from '@/shared/ui/focusList';
import {
  normalizeSearch,
  readFilters,
  SEARCH_DELAY_MS,
  withFilters,
  type ListFilters,
  type RequestStatus,
} from './listFilters';
import { usePageClamp } from './usePageClamp';

type Paged = { page: number; pageSize: number; totalCount: number };

/**
 * Spec 0009 (Taleplerim) and spec 0013 (Bana Atanan İşler): a request list's status filter and search, its page,
 * and where the focus goes. The status and the search live in the address (R-5); the page number does not
 * (spec 0004, G3) and goes back to 1 whenever they change (R-4). `useList` loads one page for the filters; it is
 * called on every render, as a hook. Spec 0017: `withAssignee` adds Birim Talepleri's assignee, which behaves
 * like the status; without it an assignee in the address is ignored.
 */
export function useListFilters<T extends Paged>(
  options: readonly RequestStatus[],
  useList: (query: ListFilters & { page: number }) => UseQueryResult<T>,
  withAssignee = false,
) {
  const [params, setParams] = useSearchParams();
  const location = useLocation();
  const filters = readFilters(params, options, withAssignee);
  const filterKey = `${filters.status}\n${filters.search}\n${filters.assignee}`;

  // The page belongs to one set of filters: other filters start again from page 1 (R-4; plan 0009, Risk 8).
  // The page is reset, not only ignored, so filters used before do not bring their old page back
  // (review 0009 round 1, M-1).
  const [paging, setPaging] = useState({ filterKey, page: 1 });
  if (paging.filterKey !== filterKey) setPaging({ filterKey, page: 1 });
  const page = paging.filterKey === filterKey ? paging.page : 1;
  const requests = useList({ ...filters, page });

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
  // "Filtreleri temizle" removes itself with the empty result, and a page past the end of a shrunk list
  // shows as loading; the list that replaces them takes the focus (spec 0008 rule; 0009 ship review;
  // spec 0010, R-9).
  const focusListWhenLoaded = useRef(false);
  // Set by the page's own address changes, so any other change (the menu, the back button) is told apart.
  const ownNavigation = useRef(false);
  // Which change the list is loading for: the page area says a page is loading (spec 0004, AC-14), the
  // result line says a filter is loading (spec 0009, AC-10); never both at once.
  const [loadingFor, setLoadingFor] = useState<'page' | 'filter'>('page');
  const searchTimer = useRef<ReturnType<typeof setTimeout>>(undefined);

  // A filter change keeps the focus where the user is; only a page change moves it (plan 0009, Risk 10).
  const applyFilters = (changes: Partial<ListFilters>) => {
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

  const chooseStatus = (status: ListFilters['status']) => applyFilters({ status });

  const chooseAssignee = (assignee: string) => applyFilters({ assignee });

  const clearFilters = () => {
    focusListWhenLoaded.current = true;
    clearTimeout(searchTimer.current);
    setTerm('');
    applyFilters({ status: '', search: '', ...(withAssignee ? { assignee: '' } : {}) });
  };

  // A page button can disappear on the new page; the focus moves to the list instead of falling to the
  // page body, so a keyboard user carries on from the rows (review 0004 round 1, L-3).
  const changePage = (next: number) => {
    pageChanged.current = true;
    setLoadingFor('page');
    setPaging({ filterKey, page: next });
    focusListTop(tableRef.current); // and its top below the header (spec 0030)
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
    if (!focusListWhenLoaded.current || requests.isPlaceholderData) return;
    focusListWhenLoaded.current = false;
    if (document.activeElement !== document.body) return;
    if (requests.isError) retryRef.current?.focus();
    else tableRef.current?.focus();
  }, [requests.isError, requests.isPlaceholderData, requests.data]);

  // The list shrank under the open page: back to its last page with rows (spec 0010, R-9).
  const pastTheEnd = usePageClamp(requests.data, (last) => {
    focusListWhenLoaded.current = true;
    setLoadingFor('page');
    setPaging({ filterKey, page: last });
  });

  const loading = requests.isPlaceholderData;

  return {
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
    /** The list is loading for a filter change: the result line says so (spec 0009, AC-10). */
    filterLoading: loading && loadingFor === 'filter',
    /** The list is loading for a page change: the page area says so (spec 0004, AC-14). */
    pageLoading: loading && loadingFor === 'page',
    loading,
    tableRef,
    retryRef,
  };
}
