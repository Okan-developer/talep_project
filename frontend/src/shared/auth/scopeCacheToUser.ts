import type { QueryClient } from '@tanstack/react-query';
import { getSession, subscribe } from './session';

/**
 * Server data in the query cache belongs to the signed-in user (spec 0004, BR-17 / AC-9). When the
 * session's user changes — logout, expiry, another user's login — the cache is emptied before React
 * renders again, so the next user never sees the previous user's rows, not even while their own load.
 * A token refresh for the same user keeps the cache. Returns the unsubscribe function.
 */
export function scopeCacheToUser(queryClient: QueryClient) {
  let userId = getSession()?.user.id ?? null;
  return subscribe(() => {
    const next = getSession()?.user.id ?? null;
    if (next === userId) return;
    userId = next;
    queryClient.clear();
  });
}
