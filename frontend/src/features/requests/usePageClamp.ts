import { useEffect, useEffectEvent } from 'react';

type Paged = { page: number; pageSize: number; totalCount: number };

/** The last page of a list that has `totalCount` rows; 1 when it has none. */
export function lastPageOf({ pageSize, totalCount }: Paged): number {
  return Math.max(1, Math.ceil(totalCount / pageSize));
}

/**
 * Spec 0010, R-9: when the list shrinks under the open page (a request left it), the open page is past the
 * end and comes back empty. Then `moveTo` is called with the last page that has rows. Returns whether the
 * page is past the end now, so the screen shows it as loading — never an empty table or "Sayfa 2 / 1".
 */
export function usePageClamp(data: Paged | undefined, moveTo: (page: number) => void): boolean {
  const last = data ? lastPageOf(data) : 1;
  const beyond = data !== undefined && data.totalCount > 0 && data.page > last;
  const move = useEffectEvent((page: number) => moveTo(page));
  useEffect(() => {
    if (beyond) move(last);
  }, [beyond, last]);
  return beyond;
}
