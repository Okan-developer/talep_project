import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  apiClient,
  withTimeout,
  type CreatedUser,
  type CreateUserInput,
  type Department,
  type UpdateUserInput,
  type UserDetail,
  type UserPage,
} from '@/shared/api/client';

export const usersQueryKey = ['users'] as const;

/** The list's search and filters as the address keeps them; '' means "Tümü" (spec 0005, R-3). */
export interface UserFilters {
  search: string;
  departmentId: string;
  role: string;
  status: '' | 'active' | 'inactive';
  page: number;
}

async function call<T>(
  signal: AbortSignal | undefined,
  send: (signal: AbortSignal) => Promise<{ data?: T; error?: unknown; response: Response }>,
): Promise<{ data?: T; error?: unknown; response: Response }> {
  const timeout = withTimeout(signal);
  try {
    return await timeout.race(send(timeout.signal));
  } finally {
    timeout.dispose();
  }
}

/** One page of users (spec 0005, R-2 / R-3). */
export function useUsers(filters: UserFilters) {
  return useQuery({
    queryKey: [...usersQueryKey, 'list', filters],
    queryFn: async ({ signal }): Promise<UserPage> => {
      const query = {
        page: filters.page,
        ...(filters.search.trim() ? { search: filters.search.trim() } : {}),
        ...(filters.departmentId ? { departmentId: filters.departmentId } : {}),
        ...(filters.role ? { role: filters.role } : {}),
        ...(filters.status ? { status: filters.status } : {}),
      };
      const { data, response } = await call(signal, (s) =>
        apiClient.GET('/api/admin/users', { params: { query }, signal: s }),
      );
      if (!response.ok || !data) throw new Error(`Users request failed (${response.status})`);
      return data;
    },
    // the previous page stays on screen while the next one loads (as in Taleplerim)
    placeholderData: keepPreviousData,
  });
}

/** The six departments, in Turkish order. */
export function useDepartments() {
  return useQuery({
    queryKey: [...usersQueryKey, 'departments'],
    queryFn: async ({ signal }): Promise<Department[]> => {
      const { data, response } = await call(signal, (s) =>
        apiClient.GET('/api/admin/departments', { signal: s }),
      );
      if (!response.ok || !data) throw new Error(`Departments request failed (${response.status})`);
      return data;
    },
    staleTime: Infinity,
  });
}

/** A user by id; `null` when the server says not found (spec 0005, AC-10). */
export function useUser(id: string) {
  return useQuery({
    queryKey: [...usersQueryKey, 'detail', id],
    queryFn: async ({ signal }): Promise<UserDetail | null> => {
      const { data, response } = await call(signal, (s) =>
        apiClient.GET('/api/admin/users/{id}', { params: { path: { id } }, signal: s }),
      );
      if (response.status === 404) return null;
      if (!response.ok || !data) throw new Error(`User request failed (${response.status})`);
      return data;
    },
    // The edit page always opens on a fresh answer, never on a cached one: its version is what the save is
    // checked against (R-4). Nothing refetches it behind an open form either (review 0005 round 1, L-2).
    gcTime: 0,
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
  });
}

/** What a write came back with; business errors and field errors are data, not thrown errors. */
export type UserWriteOutcome =
  | { kind: 'saved'; user: UserDetail }
  | { kind: 'invalid'; errors: Record<string, string[]> }
  /** A rule (R-7) or a concurrent change (R-4) refused it; the message is the server's Turkish text. */
  | { kind: 'refused'; message: string }
  | { kind: 'failed' };

interface ProblemBody {
  detail?: string | null;
  errors?: Record<string, string[]>;
}

function outcomeOf(
  data: UserDetail | undefined,
  error: unknown,
  response: Response,
): UserWriteOutcome {
  const problem = (error ?? {}) as ProblemBody;
  if (response.ok && data) return { kind: 'saved', user: data };
  if (response.status === 400 && problem.errors) return { kind: 'invalid', errors: problem.errors };
  // 409: a rule (R-7) or a concurrent change (R-4); 403: no longer an active Admin (review 0005 round 1, M-1)
  if ((response.status === 409 || response.status === 403) && problem.detail)
    return { kind: 'refused', message: problem.detail };
  return { kind: 'failed' };
}

function useUserWrite<TInput>(
  id: string,
  send: (
    input: TInput,
    signal: AbortSignal,
  ) => Promise<{ data?: UserDetail; error?: unknown; response: Response }>,
) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: TInput): Promise<UserWriteOutcome> => {
      try {
        const { data, error, response } = await call(undefined, (signal) => send(input, signal));
        return outcomeOf(data, error, response);
      } catch {
        return { kind: 'failed' };
      }
    },
    onSuccess: async (outcome) => {
      if (outcome.kind !== 'saved') return;
      queryClient.setQueryData([...usersQueryKey, 'detail', id], outcome.user);
      // the list shows the new values (AC-4)
      await queryClient.invalidateQueries({ queryKey: [...usersQueryKey, 'list'] });
    },
  });
}

/** Saves the edit form (spec 0005, R-4). */
export function useUpdateUser(id: string) {
  return useUserWrite<UpdateUserInput>(id, (body, signal) =>
    apiClient.PUT('/api/admin/users/{id}', { params: { path: { id } }, body, signal }),
  );
}

/** Deactivates or reactivates (spec 0005, R-5). */
export function useSetUserActive(id: string) {
  return useUserWrite<{ activate: boolean; version: string }>(
    id,
    ({ activate, version }, signal) =>
      activate
        ? apiClient.POST('/api/admin/users/{id}/activate', {
            params: { path: { id } },
            body: { version },
            signal,
          })
        : apiClient.POST('/api/admin/users/{id}/deactivate', {
            params: { path: { id } },
            body: { version },
            signal,
          }),
  );
}

/** What a create came back with (spec 0006); field errors and refusals are data, not thrown errors. */
export type CreateUserOutcome =
  | { kind: 'created'; user: CreatedUser }
  | { kind: 'invalid'; errors: Record<string, string[]> }
  | { kind: 'refused'; message: string }
  | { kind: 'failed' };

/**
 * Creates a user (spec 0006, R-1…R-5). The answer holds the initial password: it is never written to
 * the query cache, and the mutation keeps it no longer than the caller needs (`gcTime: 0`; the page
 * copies it into its own state and resets the mutation) — plan 0006, Risk 3.
 */
export function useCreateUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: CreateUserInput): Promise<CreateUserOutcome> => {
      try {
        const { data, error, response } = await call(undefined, (signal) =>
          apiClient.POST('/api/admin/users', { body: input, signal }),
        );
        const problem = (error ?? {}) as ProblemBody;
        if (response.status === 201 && data) return { kind: 'created', user: data };
        if (response.status === 400 && problem.errors)
          return { kind: 'invalid', errors: problem.errors };
        // 403: no longer an active Admin (plan 0006, Risk 7)
        if (response.status === 403 && problem.detail)
          return { kind: 'refused', message: problem.detail };
        return { kind: 'failed' };
      } catch {
        return { kind: 'failed' };
      }
    },
    gcTime: 0,
    onSuccess: async (outcome) => {
      // the list shows the new user (AC-2)
      if (outcome.kind === 'created')
        await queryClient.invalidateQueries({ queryKey: [...usersQueryKey, 'list'] });
    },
  });
}
