import { LoaderCircle, Plus, SearchX } from 'lucide-react';
import { useEffect, useEffectEvent, useRef, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'react-router';
import { tr } from '@/shared/i18n/tr';
import { Button, buttonVariants } from '@/shared/ui/button';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { focusListTop } from '@/shared/ui/focusList';
import { Input } from '@/shared/ui/input';
import { Select } from '@/shared/ui/select';
import { Skeleton } from '@/shared/ui/skeleton';
import { useDepartments, useUsers, type UserFilters } from './api';
import { roleNames, roleOptions } from './userSchema';

/** The search waits this long after the last key before it filters (plan 0005, Risk 10). */
export const SEARCH_DELAY_MS = 300;

const statuses = ['active', 'inactive'] as const;

/** Spec 0028, S2: the server refuses a NUL in the search (B-25); the screen leaves it out, so it never shows an error. */
const withoutNul = (value: string) => value.replaceAll('\u0000', '');

function filtersOf(params: URLSearchParams): UserFilters {
  const status = params.get('durum');
  const page = Number(params.get('sayfa') ?? '1');
  return {
    search: withoutNul(params.get('ara') ?? ''),
    departmentId: params.get('departman') ?? '',
    role: params.get('rol') ?? '',
    status: status === 'active' || status === 'inactive' ? status : '',
    page: Number.isInteger(page) && page >= 1 ? page : 1,
  };
}

/**
 * Spec 0005, R-2 / R-3 and User experience: Kullanıcı Yönetimi. The search, filters and page live in the
 * address, so coming back from a user's page opens the list where it was (plan 0005, Risk 10).
 */
export function UsersPage() {
  const [params, setParams] = useSearchParams();
  const location = useLocation();
  const filters = filtersOf(params);
  const users = useUsers(filters);
  const departments = useDepartments();
  const [term, setTerm] = useState(filters.search);
  const tableRef = useRef<HTMLTableElement>(null);
  const searchTimer = useRef<ReturnType<typeof setTimeout>>(undefined);
  // Set by the page's own address changes, so any other change (the menu, the back button) is told apart.
  const ownNavigation = useRef(false);

  // A change of the search or a filter goes back to the first page (R-3).
  const update = (changes: Partial<Record<'ara' | 'departman' | 'rol' | 'durum', string>>) => {
    ownNavigation.current = true;
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        for (const [key, value] of Object.entries(changes)) {
          if (value) next.set(key, value);
          else next.delete(key);
        }
        next.delete('sayfa');
        return next;
      },
      { replace: true },
    );
  };

  // The search applies on the address as it is when the wait ends, not as it was when the typing started:
  // a filter chosen in between is kept (B-26).
  const applyTypedSearch = useEffectEvent((typed: string) => update({ ara: withoutNul(typed) }));
  useEffect(() => {
    if (term === filters.search) return;
    searchTimer.current = setTimeout(() => applyTypedSearch(term), SEARCH_DELAY_MS);
    return () => clearTimeout(searchTimer.current);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- runs on typing only
  }, [term]);

  // An address change the page did not make itself — the menu, the back button — drops a search still
  // waiting to apply and shows the address's own search in the box (B-26).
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
    ownNavigation.current = true;
    setTerm('');
    setParams(new URLSearchParams(), { replace: true });
  };

  const changePage = (page: number) => {
    ownNavigation.current = true;
    setParams((current) => {
      const next = new URLSearchParams(current);
      next.set('sayfa', String(page));
      return next;
    });
    focusListTop(tableRef.current); // the page button may vanish; the focus stays on the list, its top in view (spec 0030)
  };

  return (
    <div className="flex flex-col gap-6">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold tracking-tight">{tr.nav.userManagement}</h1>
        {/* spec 0006, R-1: this page is shown only with Kullanıcı Yönetimi, so the button is too */}
        <Link to="/yonetim/kullanicilar/yeni" className={buttonVariants()}>
          <Plus aria-hidden="true" />
          {tr.users.create.newUser}
        </Link>
      </header>

      <section
        aria-label={tr.users.list.filters}
        className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4"
      >
        <div className="flex flex-col gap-1.5">
          <label htmlFor="users-search" className="text-sm font-medium">
            {tr.users.list.search}
          </label>
          <Input
            id="users-search"
            type="search"
            value={term}
            placeholder={tr.users.list.searchHint}
            onChange={(event) => setTerm(event.target.value)}
          />
        </div>
        <FilterSelect
          id="users-department"
          label={tr.users.fields.department}
          value={filters.departmentId}
          onChange={(value) => update({ departman: value })}
          options={(departments.data ?? []).map((d) => [d.id, d.name] as const)}
        />
        <FilterSelect
          id="users-role"
          label={tr.users.fields.roles}
          value={filters.role}
          onChange={(value) => update({ rol: value })}
          options={roleOptions}
        />
        <FilterSelect
          id="users-status"
          label={tr.users.fields.status}
          value={filters.status}
          onChange={(value) => update({ durum: value })}
          options={statuses.map((s) => [s, tr.users.statuses[s]] as const)}
        />
      </section>

      {users.isPending ? (
        <div role="status" aria-label={tr.users.list.loading} className="flex flex-col gap-2">
          <Skeleton className="h-9 w-full" />
          <Skeleton className="h-9 w-full" />
          <Skeleton className="h-9 w-full" />
        </div>
      ) : users.isError ? (
        <ErrorState
          message={tr.users.list.error}
          retryLabel={tr.systemStatus.retry}
          onRetry={() => void users.refetch()}
        />
      ) : users.data.totalCount === 0 ? (
        <EmptyState
          icon={SearchX}
          title={tr.users.list.emptyTitle}
          description={tr.users.list.emptyDescription}
          action={
            <Button size="sm" variant="outline" onClick={clearFilters}>
              {tr.users.list.clearFilters}
            </Button>
          }
        />
      ) : (
        <>
          <div className="overflow-x-auto rounded-xl border">
            <table
              ref={tableRef}
              tabIndex={-1}
              aria-busy={users.isPlaceholderData}
              className="w-full text-left text-sm focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
            >
              <caption className="sr-only">{tr.nav.userManagement}</caption>
              <thead className="bg-muted/50 text-muted-foreground">
                <tr>
                  {[
                    tr.users.fields.fullName,
                    tr.users.fields.email,
                    tr.users.fields.department,
                    tr.users.fields.roles,
                    tr.users.fields.status,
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
                {users.data.items.map((user) => (
                  <tr key={user.id} className="border-t">
                    <td className="px-3 py-2">
                      <Link
                        to={{
                          pathname: `/yonetim/kullanicilar/${user.id}`,
                          search: params.toString(),
                        }}
                        className="font-medium underline-offset-4 hover:underline focus-visible:rounded-sm focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
                      >
                        {user.fullName}
                      </Link>
                    </td>
                    <td className="px-3 py-2">{user.email}</td>
                    <td className="px-3 py-2 whitespace-nowrap">{user.departmentName}</td>
                    <td className="px-3 py-2">{roleNames(user.roles)}</td>
                    <td className="px-3 py-2 whitespace-nowrap">
                      {user.isActive ? tr.users.statuses.active : tr.users.statuses.inactive}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pagination
            page={users.data.page}
            pageCount={Math.ceil(users.data.totalCount / users.data.pageSize)}
            onChange={changePage}
            loading={users.isPlaceholderData}
          />
        </>
      )}
    </div>
  );
}

function FilterSelect({
  id,
  label,
  value,
  onChange,
  options,
}: {
  id: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
  options: readonly (readonly [string, string])[];
}) {
  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={id} className="text-sm font-medium">
        {label}
      </label>
      <Select id={id} value={value} onChange={(event) => onChange(event.target.value)}>
        <option value="">{tr.users.list.all}</option>
        {options.map(([optionValue, optionLabel]) => (
          <option key={optionValue} value={optionValue}>
            {optionLabel}
          </option>
        ))}
      </Select>
    </div>
  );
}

/** As in Taleplerim: the loading state is said visibly here, and the page buttons wait. */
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
            {tr.users.list.loading}
          </>
        )}
      </span>
    </nav>
  );
}
