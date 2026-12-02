import { useMutation, useQuery } from '@tanstack/react-query';
import {
  apiClient,
  withTimeout,
  type ChangePasswordInput,
  type Profile,
} from '@/shared/api/client';

/**
 * The signed-in user's own current record (spec 0007, R-3). Fetched each time the page opens, so a
 * change made during the session shows (G1).
 */
export function useProfile() {
  return useQuery({
    queryKey: ['profile'],
    queryFn: async ({ signal }): Promise<Profile> => {
      const timeout = withTimeout(signal);
      try {
        const { data, response } = await timeout.race(
          apiClient.GET('/api/auth/profile', { signal: timeout.signal }),
        );
        if (!response.ok || !data) throw new Error(`Profile request failed (${response.status})`);
        return data;
      } finally {
        timeout.dispose();
      }
    },
    staleTime: 0,
    gcTime: 0,
  });
}

export type ChangePasswordOutcome =
  | { kind: 'changed' }
  | { kind: 'invalid'; code: string | undefined; errors: Record<string, string[]> }
  | { kind: 'failed' };

/** Sends the password form; field errors come back as data, not as a thrown error (spec 0007, R-4…R-6). */
export function useChangePassword() {
  return useMutation({
    mutationFn: async (input: ChangePasswordInput): Promise<ChangePasswordOutcome> => {
      try {
        const timeout = withTimeout(undefined);
        const { error, response } = await timeout
          .race(apiClient.POST('/api/auth/password', { body: input, signal: timeout.signal }))
          .finally(() => timeout.dispose());
        if (response.status === 204) return { kind: 'changed' };
        if (response.status === 400 && error && 'errors' in error && error.errors) {
          const code = 'code' in error && typeof error.code === 'string' ? error.code : undefined;
          return { kind: 'invalid', code, errors: error.errors as Record<string, string[]> };
        }
        return { kind: 'failed' };
      } catch {
        return { kind: 'failed' };
      }
    },
  });
}
