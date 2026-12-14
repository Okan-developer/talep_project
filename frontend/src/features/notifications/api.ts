import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  apiClient,
  withTimeout,
  type NotificationPage,
  type UnreadCount,
} from '@/shared/api/client';

/** The Bildirimler page (spec 0015, R-7); reached from the bell's panel, not from the menu. */
export const NOTIFICATIONS_PATH = '/bildirimler';

/** R-6: the panel shows the last 10; R-7: the page shows 20. */
export const PANEL_SIZE = 10;
export const PAGE_SIZE = 20;

/** R-5: the count is read again at most every 60 s while the tab is visible. */
export const UNREAD_REFRESH_MS = 60_000;

export const notificationsQueryKey = ['notifications'] as const;
export const unreadCountQueryKey = [...notificationsQueryKey, 'unread-count'] as const;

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

/**
 * The user's unread count (R-5). Read again every 60 s while the tab is visible — not in the background — and on
 * every page change (the bell invalidates it).
 */
export function useUnreadCount() {
  return useQuery({
    queryKey: unreadCountQueryKey,
    queryFn: async ({ signal }): Promise<number> => {
      const { data, response } = await call(signal, (s) =>
        apiClient.GET('/api/notifications/unread-count', { signal: s }),
      );
      if (!response.ok || !data) throw new Error(`Unread count failed (${response.status})`);
      return (data as UnreadCount).count;
    },
    refetchInterval: UNREAD_REFRESH_MS,
    refetchIntervalInBackground: false,
  });
}

/** One page of the user's notifications, newest first (R-6, R-7). */
export function useNotifications(page: number, pageSize: number, enabled = true) {
  return useQuery({
    queryKey: [...notificationsQueryKey, 'list', { page, pageSize }],
    queryFn: async ({ signal }): Promise<NotificationPage> => {
      const { data, response } = await call(signal, (s) =>
        apiClient.GET('/api/notifications', {
          params: { query: { page, pageSize } },
          signal: s,
        }),
      );
      if (!response.ok || !data) throw new Error(`Notifications failed (${response.status})`);
      return data;
    },
    enabled,
    placeholderData: keepPreviousData,
  });
}

/** R-8: marks one notification read; the count and the lists are read again. */
export function useMarkRead() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (id: string) => {
      const { response } = await call(undefined, (s) =>
        apiClient.POST('/api/notifications/{id}/read', { params: { path: { id } }, signal: s }),
      );
      if (!response.ok) throw new Error(`Mark read failed (${response.status})`);
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: notificationsQueryKey }),
  });
}

/** R-8: marks every unread notification of the user read. */
export function useMarkAllRead() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      const { response } = await call(undefined, (s) =>
        apiClient.POST('/api/notifications/read-all', { signal: s }),
      );
      if (!response.ok) throw new Error(`Mark all read failed (${response.status})`);
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: notificationsQueryKey }),
  });
}
