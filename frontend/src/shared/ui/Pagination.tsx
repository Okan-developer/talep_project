import { LoaderCircle } from 'lucide-react';
import { tr } from '@/shared/i18n/tr';
import { Button } from './button';

/**
 * While the next page loads, the previous page stays on screen (keepPreviousData); the loading state is
 * then said here, visibly, and the page buttons wait (spec 0004, AC-14; review 0004 round 2, L-2). The
 * buttons also wait while a filter loads (`busy`), but the result line says that one. Shared by the request
 * lists and the notifications page (spec 0015).
 */
export function Pagination({
  page,
  pageCount,
  onChange,
  busy,
  loading,
  loadingLabel = tr.requests.mine.loading,
}: {
  page: number;
  pageCount: number;
  onChange: (page: number) => void;
  busy: boolean;
  loading: boolean;
  /** What is loading, said while the next page comes (review 0015 r1 L-2); the request lists keep their text. */
  loadingLabel?: string;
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
            {loadingLabel}
          </>
        )}
      </span>
    </nav>
  );
}
