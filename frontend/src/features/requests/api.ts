import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  apiClient,
  withTimeout,
  type AssignableStaff,
  type AssignedRequestPage,
  type Category,
  type CreateRequestInput,
  type RequestDetail,
  type RequestPage,
  type UnitRequestPage,
} from '@/shared/api/client';
import type { ListFilters } from './listFilters';

export const requestsQueryKey = ['requests'] as const;

async function call<T>(
  signal: AbortSignal | undefined,
  send: (signal: AbortSignal) => Promise<{ data?: T; response: Response }>,
): Promise<{ data?: T; response: Response }> {
  const timeout = withTimeout(signal);
  try {
    return await timeout.race(send(timeout.signal));
  } finally {
    timeout.dispose();
  }
}

/** The categories of both IT units, in their defined order (spec 0004, R-1). */
export function useCategories() {
  return useQuery({
    queryKey: ['categories'],
    queryFn: async ({ signal }): Promise<Category[]> => {
      const { data, response } = await call(signal, (s) =>
        apiClient.GET('/api/catalog/categories', { signal: s }),
      );
      if (!response.ok || !data) throw new Error(`Categories request failed (${response.status})`);
      return data;
    },
    staleTime: Infinity,
  });
}

/**
 * One page of the user's own requests (spec 0004, R-7), of one status and matching a search (spec 0009).
 * The key holds the filters: only the latest filters' answer is shown, and an older request still on its
 * way is cancelled, so a late answer never replaces the newer one (R-4; plan 0009, Risk 7).
 */
export function useMyRequests({ status, search, page }: ListFilters & { page: number }) {
  return useQuery({
    queryKey: [...requestsQueryKey, 'mine', { status, search, page }],
    queryFn: async ({ signal }): Promise<RequestPage> => {
      const query = {
        page,
        ...(status ? { status } : {}),
        ...(search ? { search } : {}),
      };
      const { data, response } = await call(signal, (s) =>
        apiClient.GET('/api/requests/mine', { params: { query }, signal: s }),
      );
      if (!response.ok || !data) throw new Error(`My requests failed (${response.status})`);
      return data;
    },
    // The previous page stays on screen while the next one loads, so the list and the focus do not
    // vanish on a page change (review 0004 round 1, L-3).
    placeholderData: keepPreviousData,
  });
}

/** A request by its number; `null` when the server says it is not found (spec 0004, R-8). */
export function useRequest(number: string) {
  return useQuery({
    queryKey: [...requestsQueryKey, 'detail', number],
    queryFn: async ({ signal }): Promise<RequestDetail | null> => {
      const { data, response } = await call(signal, (s) =>
        apiClient.GET('/api/requests/{number}', { params: { path: { number } }, signal: s }),
      );
      if (response.status === 404) return null;
      if (!response.ok || !data) throw new Error(`Request detail failed (${response.status})`);
      return data;
    },
  });
}

export type CreateOutcome =
  | { kind: 'created'; request: RequestDetail }
  | { kind: 'invalid'; errors: Record<string, string[]> }
  | { kind: 'failed' };

/** Sends the new-request form; field errors come back as data, not as a thrown error. */
export function useCreateRequest() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: CreateRequestInput): Promise<CreateOutcome> => {
      try {
        const timeout = withTimeout(undefined);
        const { data, error, response } = await timeout
          .race(apiClient.POST('/api/requests', { body: input, signal: timeout.signal }))
          .finally(() => timeout.dispose());
        if (response.status === 201 && data) return { kind: 'created', request: data };
        if (response.status === 400 && error && 'errors' in error && error.errors) {
          return { kind: 'invalid', errors: error.errors as Record<string, string[]> };
        }
        return { kind: 'failed' };
      } catch {
        return { kind: 'failed' };
      }
    },
    onSuccess: async (outcome) => {
      // the new request shows at the top of "Taleplerim" without a manual reload (G6)
      if (outcome.kind === 'created')
        await queryClient.invalidateQueries({ queryKey: requestsQueryKey });
    },
  });
}

/** One page of the requests of the unit the user manages, newest first (spec 0010, R-3). */
export function useUnitRequests({
  status,
  search,
  assignee,
  page,
}: ListFilters & { page: number }) {
  return useQuery({
    queryKey: [...requestsQueryKey, 'unit', { status, search, assignee, page }],
    queryFn: async ({ signal }): Promise<UnitRequestPage> => {
      const query = {
        page,
        ...(status ? { status } : {}),
        ...(search ? { search } : {}),
        ...(assignee ? { assignee } : {}), // spec 0017
      };
      const { data, response } = await call(signal, (s) =>
        apiClient.GET('/api/requests/unit', { params: { query }, signal: s }),
      );
      if (!response.ok || !data) throw new Error(`Unit requests failed (${response.status})`);
      return data;
    },
    placeholderData: keepPreviousData,
  });
}

/** The active staff a request can be assigned to, in the server's order (spec 0010, R-4). */
export function useAssignableStaff(number: string) {
  const queryClient = useQueryClient();
  return useQuery({
    queryKey: [...requestsQueryKey, 'assignable-staff', number],
    queryFn: async ({ signal }): Promise<AssignableStaff[]> => {
      const { data, response } = await call(signal, (s) =>
        apiClient.GET('/api/requests/{number}/assignable-staff', {
          params: { path: { number } },
          signal: s,
        }),
      );
      // 404 / 403: the user no longer sees the request or may no longer assign it (R-1): the request is
      // read again, so the detail shows what is true now instead of "the server cannot be reached"
      // (review 2 I-1)
      if (response.status === 404 || response.status === 403)
        void queryClient.invalidateQueries({ queryKey: [...requestsQueryKey, 'detail', number] });
      if (!response.ok || !data) throw new Error(`Assignable staff failed (${response.status})`);
      return data;
    },
  });
}

export type AssignOutcome =
  | { kind: 'assigned'; request: RequestDetail }
  /** The server refused it with a message for the user (the person, the status). */
  | { kind: 'refused'; message: string }
  /** The request changed since the screen read it (spec 0010, R-7). */
  | { kind: 'changed'; message: string }
  | { kind: 'failed' };

function firstError(errors: unknown): string | undefined {
  if (typeof errors !== 'object' || errors === null) return undefined;
  for (const messages of Object.values(errors as Record<string, unknown>)) {
    if (Array.isArray(messages) && typeof messages[0] === 'string') return messages[0];
  }
  return undefined;
}

/**
 * Assigns or reassigns a request with the version the screen shows (spec 0010, R-4 / R-7). Whatever the
 * outcome, the request, its lists and the staff list are read again, so the screen shows what is true now.
 */
export function useAssignRequest(number: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { assigneeId: string; version: number }): Promise<AssignOutcome> => {
      try {
        const timeout = withTimeout(undefined);
        const { data, error, response } = await timeout
          .race(
            apiClient.POST('/api/requests/{number}/assignment', {
              params: { path: { number } },
              body: input,
              signal: timeout.signal,
            }),
          )
          .finally(() => timeout.dispose());
        if (response.ok && data) return { kind: 'assigned', request: data };
        const problem = (error ?? {}) as { detail?: string; errors?: unknown };
        if (response.status === 409 && problem.detail)
          return { kind: 'changed', message: problem.detail };
        const message = firstError(problem.errors) ?? problem.detail;
        // 404: the user no longer sees the request (a role or department changed meanwhile, R-1); it is
        // read again and the detail says so, rather than "the server cannot be reached" (review 1 L-2)
        if ([400, 403, 404].includes(response.status) && message)
          return { kind: 'refused', message };
        return { kind: 'failed' };
      } catch {
        return { kind: 'failed' };
      }
    },
    onSuccess: async (outcome) => {
      if (outcome.kind === 'assigned')
        queryClient.setQueryData([...requestsQueryKey, 'detail', number], outcome.request);
      if (outcome.kind === 'failed') return;
      await queryClient.invalidateQueries({
        queryKey: requestsQueryKey,
        predicate: (query) => outcome.kind !== 'assigned' || query.queryKey[1] !== 'detail',
      });
    },
  });
}

/**
 * One page of the requests assigned to the user now, newest first (spec 0011, R-1), of one status and matching a
 * search (spec 0013). The key holds the filters, so a late answer never replaces the newer one (R-4).
 */
export function useAssignedToMe({ status, search, page }: ListFilters & { page: number }) {
  return useQuery({
    queryKey: [...requestsQueryKey, 'assigned-to-me', { status, search, page }],
    queryFn: async ({ signal }): Promise<AssignedRequestPage> => {
      const query = {
        page,
        ...(status ? { status } : {}),
        ...(search ? { search } : {}),
      };
      const { data, response } = await call(signal, (s) =>
        apiClient.GET('/api/requests/assigned-to-me', { params: { query }, signal: s }),
      );
      if (!response.ok || !data) throw new Error(`Assigned requests failed (${response.status})`);
      return data;
    },
    placeholderData: keepPreviousData,
  });
}

export type ClaimOutcome =
  | { kind: 'claimed'; request: RequestDetail }
  /** Refused with a message for the user: no longer claimable, not the unit's staff, or changed meanwhile. */
  | { kind: 'refused'; message: string }
  | { kind: 'failed' };

/**
 * Claims a forwarded request for the user with the version the screen shows (spec 0020, R-1…R-4). Unless the server
 * could not be reached, the request and its lists are read again, so the screen shows what is true now: a request
 * someone else took meanwhile, which the user no longer sees, turns into "Talep bulunamadı" (G1).
 */
export function useClaimRequest(number: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { version: number }): Promise<ClaimOutcome> => {
      try {
        const timeout = withTimeout(undefined);
        const { data, error, response } = await timeout
          .race(
            apiClient.POST('/api/requests/{number}/claim', {
              params: { path: { number } },
              body: input,
              signal: timeout.signal,
            }),
          )
          .finally(() => timeout.dispose());
        if (response.ok && data) return { kind: 'claimed', request: data };
        const problem = (error ?? {}) as { detail?: string; errors?: unknown };
        const message = firstError(problem.errors) ?? problem.detail;
        if ([400, 403, 404, 409].includes(response.status) && message)
          return { kind: 'refused', message };
        return { kind: 'failed' };
      } catch {
        return { kind: 'failed' };
      }
    },
    onSuccess: async (outcome) => {
      if (outcome.kind === 'claimed')
        queryClient.setQueryData([...requestsQueryKey, 'detail', number], outcome.request);
      if (outcome.kind === 'failed') return;
      await queryClient.invalidateQueries({
        queryKey: requestsQueryKey,
        predicate: (query) => outcome.kind !== 'claimed' || query.queryKey[1] !== 'detail',
      });
    },
  });
}

export type ReleaseOutcome =
  | { kind: 'released'; request: RequestDetail }
  /** Refused with a message for the user: no longer releasable, not the assignee, or changed meanwhile. */
  | { kind: 'refused'; message: string }
  | { kind: 'failed' };

/**
 * Gives the request back to its unit with the version the screen shows (spec 0023, R-1…R-4). Unless the server could
 * not be reached, the request and its lists are read again, so the screen shows what is true now: a request the user
 * no longer sees turns into "Talep bulunamadı".
 */
export function useReleaseRequest(number: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { version: number }): Promise<ReleaseOutcome> => {
      try {
        const timeout = withTimeout(undefined);
        const { data, error, response } = await timeout
          .race(
            apiClient.POST('/api/requests/{number}/release', {
              params: { path: { number } },
              body: input,
              signal: timeout.signal,
            }),
          )
          .finally(() => timeout.dispose());
        if (response.ok && data) return { kind: 'released', request: data };
        const problem = (error ?? {}) as { detail?: string; errors?: unknown };
        const message = firstError(problem.errors) ?? problem.detail;
        if ([400, 403, 404, 409].includes(response.status) && message)
          return { kind: 'refused', message };
        return { kind: 'failed' };
      } catch {
        return { kind: 'failed' };
      }
    },
    onSuccess: async (outcome) => {
      if (outcome.kind === 'released')
        queryClient.setQueryData([...requestsQueryKey, 'detail', number], outcome.request);
      if (outcome.kind === 'failed') return;
      await queryClient.invalidateQueries({
        queryKey: requestsQueryKey,
        predicate: (query) => outcome.kind !== 'released' || query.queryKey[1] !== 'detail',
      });
    },
  });
}

/** The two steps of the assignee's work (spec 0011, R-2 / R-3). */
export type WorkTarget = 'inProgress' | 'completed';

export type ChangeStatusOutcome =
  | { kind: 'moved'; request: RequestDetail }
  /** Refused with a message for the user, or the request changed since the screen read it (R-6). */
  | { kind: 'refused'; message: string }
  | { kind: 'failed' };

/**
 * Moves the request on with the version the screen shows (spec 0011, R-2…R-6). Unless the server could not be
 * reached, the request and its lists are read again, so the screen shows what is true now: a request the user no
 * longer sees turns into "Talep bulunamadı".
 */
export function useChangeStatus(number: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: {
      status: WorkTarget;
      version: number;
      /** Spec 0012, R-7: with a completion only; blank means none. */
      resolutionNote?: string;
    }): Promise<ChangeStatusOutcome> => {
      try {
        const timeout = withTimeout(undefined);
        const { data, error, response } = await timeout
          .race(
            apiClient.POST('/api/requests/{number}/status', {
              params: { path: { number } },
              body: input,
              signal: timeout.signal,
            }),
          )
          .finally(() => timeout.dispose());
        if (response.ok && data) return { kind: 'moved', request: data };
        const problem = (error ?? {}) as { detail?: string; errors?: unknown };
        const message = firstError(problem.errors) ?? problem.detail;
        if ([400, 403, 404, 409].includes(response.status) && message)
          return { kind: 'refused', message };
        return { kind: 'failed' };
      } catch {
        return { kind: 'failed' };
      }
    },
    onSuccess: async (outcome) => {
      if (outcome.kind === 'moved')
        queryClient.setQueryData([...requestsQueryKey, 'detail', number], outcome.request);
      if (outcome.kind === 'failed') return;
      await queryClient.invalidateQueries({
        queryKey: requestsQueryKey,
        predicate: (query) => outcome.kind !== 'moved' || query.queryKey[1] !== 'detail',
      });
    },
  });
}

export type AddCommentOutcome =
  | { kind: 'added'; request: RequestDetail }
  /** The server refused the text: its message belongs to the field (spec 0012, R-2). */
  | { kind: 'invalid'; message: string }
  /** Refused with a message for the user: no internal-note right, a closed request, or one no longer seen. */
  | { kind: 'refused'; message: string }
  | { kind: 'failed' };

/**
 * Writes a comment or an internal note (spec 0012, R-1…R-6). No version is sent: a comment does not change the
 * request (G1). Unless the server could not be reached, the request and its lists are read again, so a request the
 * user no longer sees turns into "Talep bulunamadı".
 */
export function useAddComment(number: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { body: string; internal: boolean }): Promise<AddCommentOutcome> => {
      try {
        const timeout = withTimeout(undefined);
        const { data, error, response } = await timeout
          .race(
            apiClient.POST('/api/requests/{number}/comments', {
              params: { path: { number } },
              body: input,
              signal: timeout.signal,
            }),
          )
          .finally(() => timeout.dispose());
        if (response.ok && data) return { kind: 'added', request: data };
        const problem = (error ?? {}) as { detail?: string; errors?: unknown };
        const fieldMessage = firstError(problem.errors);
        if (response.status === 400 && fieldMessage)
          return { kind: 'invalid', message: fieldMessage };
        if ([400, 403, 404].includes(response.status) && problem.detail)
          return { kind: 'refused', message: problem.detail };
        return { kind: 'failed' };
      } catch {
        return { kind: 'failed' };
      }
    },
    onSuccess: async (outcome) => {
      if (outcome.kind === 'added')
        queryClient.setQueryData([...requestsQueryKey, 'detail', number], outcome.request);
      if (outcome.kind === 'failed' || outcome.kind === 'invalid') return;
      await queryClient.invalidateQueries({
        queryKey: requestsQueryKey,
        predicate: (query) => outcome.kind !== 'added' || query.queryKey[1] !== 'detail',
      });
    },
  });
}
