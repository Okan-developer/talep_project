import type { RequestSummary } from '@/shared/api/client';

export type RequestStatus = RequestSummary['status'];

/** Spec 0009, R-1: Taleplerim offers the 9 statuses in dictionary order (docs/domain.md, Talep Durumu). */
export const statusOptions: readonly RequestStatus[] = [
  'pendingApproval',
  'forwardedToUnit',
  'assigned',
  'inProgress',
  'awaitingInformation',
  'completed',
  'closed',
  'rejected',
  'cancelled',
];

/**
 * Spec 0013, R-1: Bana Atanan İşler offers only the statuses an assigned request can be in, in dictionary
 * order; the others could never match.
 */
export const assignedStatusOptions: readonly RequestStatus[] = [
  'assigned',
  'inProgress',
  'awaitingInformation',
  'completed',
  'closed',
];

/** Spec 0009, R-2: the longest search term, in characters (code points, as the server counts). */
export const SEARCH_MAX = 100;

/** Spec 0009, R-4: the search waits this long after the last key before it applies. */
export const SEARCH_DELAY_MS = 300;

/** The address keys (spec 0009, R-5). The page is not one of them (spec 0004, R-7). */
export const STATUS_PARAM = 'durum';
export const SEARCH_PARAM = 'ara';

export interface ListFilters {
  /** `''` is "Tümü". */
  status: RequestStatus | '';
  /** Trimmed, at most {@link SEARCH_MAX} characters; `''` is no search. */
  search: string;
}

/**
 * The term as it is applied: without NUL, trimmed and cut to {@link SEARCH_MAX} characters. The server refuses
 * a NUL, which the screen would show as an error (review 0009 round 2, L-1); any other character stays (R-2).
 */
export function normalizeSearch(value: string): string {
  const term = value.replaceAll('\u0000', '').trim();
  return Array.from(term).slice(0, SEARCH_MAX).join('').trim();
}

/**
 * The filters an address holds. A status the list does not offer is "Tümü" and a longer search is cut to its
 * first 100 characters, without an error (spec 0009, R-5; spec 0013, R-5).
 */
export function readFilters(
  params: URLSearchParams,
  options: readonly RequestStatus[] = statusOptions,
): ListFilters {
  const status = params.get(STATUS_PARAM);
  return {
    status:
      status !== null && (options as readonly string[]).includes(status)
        ? (status as RequestStatus)
        : '',
    search: normalizeSearch(params.get(SEARCH_PARAM) ?? ''),
  };
}

/** `current` with `changes` applied; an empty value leaves the address. */
export function withFilters(
  current: URLSearchParams,
  changes: Partial<ListFilters>,
): URLSearchParams {
  const next = new URLSearchParams(current);
  const set = (key: string, value: string) => {
    if (value) next.set(key, value);
    else next.delete(key);
  };
  if (changes.status !== undefined) set(STATUS_PARAM, changes.status);
  if (changes.search !== undefined) set(SEARCH_PARAM, normalizeSearch(changes.search));
  return next;
}
