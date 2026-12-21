import { LoaderCircle, SearchX } from 'lucide-react';
import type { FormEvent, ReactNode } from 'react';
import { tr } from '@/shared/i18n/tr';
import { Button } from '@/shared/ui/button';
import { EmptyState } from '@/shared/ui/EmptyState';
import { Input } from '@/shared/ui/input';
import { Select } from '@/shared/ui/select';
import { SEARCH_MAX, type ListFilters, type RequestStatus } from './listFilters';

const texts = tr.requests.filters;

/**
 * Spec 0009 and spec 0013: the search box and the status choice of a request list, each with a visible label
 * (Accessibility). `idPrefix` keeps the ids apart between lists. Spec 0017: `assignee` is a third field, after the
 * status (Birim Talepleri only). Spec 0018: `withStatus={false}` leaves the status out (the staff's forwarded view).
 */
export function ListFilterBar({
  idPrefix,
  options,
  status,
  term,
  onTermChange,
  onSubmit,
  onStatusChange,
  assignee,
  withStatus = true,
}: {
  idPrefix: string;
  options: readonly RequestStatus[];
  status: ListFilters['status'];
  term: string;
  onTermChange: (term: string) => void;
  onSubmit: (event: FormEvent) => void;
  onStatusChange: (status: ListFilters['status']) => void;
  assignee?: ReactNode;
  withStatus?: boolean;
}) {
  return (
    <section
      aria-label={texts.filters}
      className={assignee ? 'grid gap-3 sm:grid-cols-3' : 'grid gap-3 sm:grid-cols-2'}
    >
      <form role="search" onSubmit={onSubmit} className="flex flex-col gap-1.5">
        <label htmlFor={`${idPrefix}-search`} className="text-sm font-medium">
          {texts.search}
        </label>
        <Input
          id={`${idPrefix}-search`}
          type="search"
          value={term}
          maxLength={SEARCH_MAX}
          placeholder={texts.searchHint}
          onChange={(event) => onTermChange(event.target.value)}
        />
      </form>
      {withStatus ? (
        <div className="flex flex-col gap-1.5">
          <label htmlFor={`${idPrefix}-status`} className="text-sm font-medium">
            {tr.requests.fields.status}
          </label>
          <Select
            id={`${idPrefix}-status`}
            value={status}
            onChange={(event) => onStatusChange(event.target.value as ListFilters['status'])}
          >
            <option value="">{texts.allStatuses}</option>
            {options.map((option) => (
              <option key={option} value={option}>
                {tr.requests.statuses[option]}
              </option>
            ))}
          </Select>
        </div>
      ) : null}
      {assignee}
    </section>
  );
}

/**
 * The result count, said whenever the list changes (spec 0009, R-4); a filter that is loading is said here too,
 * while the previous list stays on screen (AC-10). The count is of every page (spec 0013, G1).
 */
export function ListResultLine({
  count,
  filterLoading,
  loadingLabel,
}: {
  count: number;
  filterLoading: boolean;
  loadingLabel: string;
}) {
  return (
    <p
      role="status"
      aria-live="polite"
      className="flex min-h-5 items-center gap-2 text-sm text-muted-foreground"
    >
      {filterLoading ? (
        <>
          <LoaderCircle aria-hidden="true" className="size-4 animate-spin" />
          {loadingLabel}
        </>
      ) : (
        texts.found(count)
      )}
    </p>
  );
}

/**
 * "Aramanızla eşleşen talep yok" and "Filtreleri temizle" (spec 0009, AC-7; spec 0013, AC-7). A list without a status
 * choice passes its own description (B-40: the forwarded view of spec 0018).
 */
export function NoMatch({
  onClear,
  description = texts.noMatchDescription,
}: {
  onClear: () => void;
  description?: string;
}) {
  return (
    <EmptyState
      icon={SearchX}
      title={texts.noMatchTitle}
      description={description}
      action={
        <Button size="sm" variant="outline" onClick={onClear}>
          {texts.clearFilters}
        </Button>
      }
    />
  );
}
