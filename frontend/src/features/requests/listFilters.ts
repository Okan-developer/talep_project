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
/** Spec 0017, R-6: Birim Talepleri's assignee; the other lists have none and leave it alone. */
export const ASSIGNEE_PARAM = 'atanan';

/** Spec 0017, R-2: the "Atanmamış" choice, as the address and the API write it. */
export const UNASSIGNED = 'unassigned';

const USER_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export interface ListFilters {
  /** `''` is "Tümü". */
  status: RequestStatus | '';
  /** Trimmed, at most {@link SEARCH_MAX} characters; `''` is no search. */
  search: string;
  /**
   * Spec 0017: `''` is "Tümü", {@link UNASSIGNED} "Atanmamış", otherwise a user id in lower case. Always `''` on
   * a list without the assignee choice.
   */
  assignee: string;
}

/**
 * Spec 0017, R-6 / R-8: the assignee an address holds, as the API takes it; anything malformed is "Tümü" without
 * an error, and never sent. Whether a well-formed id is one of the choices only the answer can tell.
 */
export function readAssignee(value: string | null): string {
  if (value === UNASSIGNED) return UNASSIGNED;
  return value !== null && USER_ID.test(value) ? value.toLowerCase() : '';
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
  withAssignee = false,
): ListFilters {
  const status = params.get(STATUS_PARAM);
  return {
    status:
      status !== null && (options as readonly string[]).includes(status)
        ? (status as RequestStatus)
        : '',
    search: normalizeSearch(params.get(SEARCH_PARAM) ?? ''),
    assignee: withAssignee ? readAssignee(params.get(ASSIGNEE_PARAM)) : '',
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
  if (changes.assignee !== undefined) set(ASSIGNEE_PARAM, changes.assignee);
  return next;
}
