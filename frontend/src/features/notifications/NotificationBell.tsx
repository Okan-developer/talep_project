import { useQueryClient } from '@tanstack/react-query';
import { Bell, CircleAlert, Inbox } from 'lucide-react';
import { Popover } from 'radix-ui';
import { useEffect, useRef, useState } from 'react';
import { Link, useLocation } from 'react-router';
import { tr } from '@/shared/i18n/tr';
import { Button } from '@/shared/ui/button';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Skeleton } from '@/shared/ui/skeleton';
import {
  NOTIFICATIONS_PATH,
  PANEL_SIZE,
  unreadCountQueryKey,
  useMarkAllRead,
  useNotifications,
  useUnreadCount,
} from './api';
import { NotificationItem, useOpenNotification } from './NotificationItem';

const texts = tr.notifications;

/**
 * Spec 0015, R-5 / R-6: the bell in the top bar with the unread count, and its panel of the last 10 notifications.
 * The count is read again on every page change and every 60 s while the tab is visible. Radix Popover closes on
 * Esc and gives the focus back to the bell (AC-7).
 */
export function NotificationBell() {
  const [open, setOpen] = useState(false);
  const queryClient = useQueryClient();
  const unread = useUnreadCount();
  const count = unread.data ?? 0;
  useRefreshOnPageChange();

  return (
    <Popover.Root
      open={open}
      onOpenChange={(next) => {
        setOpen(next);
        // the panel's list is read fresh; so is the count, or "Tümünü okundu işaretle" could stay off for a
        // notification that came after the last count (review r1 L-1)
        if (next) void queryClient.invalidateQueries({ queryKey: unreadCountQueryKey });
      }}
    >
      <Popover.Trigger asChild>
        <Button variant="ghost" size="icon" className="relative" aria-label={texts.bell(count)}>
          <Bell aria-hidden="true" />
          {count > 0 && (
            <span
              aria-hidden="true"
              data-testid="notification-badge"
              className="absolute -top-0.5 -right-0.5 min-w-5 rounded-full bg-primary px-1 text-center text-xs leading-5 font-semibold text-primary-foreground"
            >
              {texts.badge(count)}
            </span>
          )}
        </Button>
      </Popover.Trigger>
      <Popover.Portal>
        <Popover.Content
          align="end"
          sideOffset={8}
          aria-label={texts.title}
          className="z-50 flex w-[22rem] max-w-[calc(100vw-1rem)] flex-col gap-2 rounded-xl border bg-card p-3 text-card-foreground shadow-lg"
        >
          <Panel unread={count} onClose={() => setOpen(false)} />
        </Popover.Content>
      </Popover.Portal>
    </Popover.Root>
  );
}

/** R-5: a page change reads the count again (the first render reads it anyway). */
function useRefreshOnPageChange() {
  const queryClient = useQueryClient();
  const { pathname } = useLocation();
  const previous = useRef(pathname);
  useEffect(() => {
    if (previous.current === pathname) return;
    previous.current = pathname;
    void queryClient.invalidateQueries({ queryKey: unreadCountQueryKey });
  }, [pathname, queryClient]);
}

function Panel({ unread, onClose }: { unread: number; onClose: () => void }) {
  const list = useNotifications(1, PANEL_SIZE);
  const markAll = useMarkAllRead();
  const opener = useOpenNotification(onClose);

  return (
    <>
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-sm font-semibold">{texts.title}</h2>
        <Button
          variant="ghost"
          size="sm"
          pending={unread === 0 || markAll.isPending} // spec 0026, S4: the focus stays when it is done
          onClick={() => markAll.mutate()}
        >
          {texts.markAllRead}
        </Button>
      </div>
      {(opener.failed || markAll.isError) && (
        <p role="alert" className="flex items-center gap-2 text-sm text-danger">
          <CircleAlert aria-hidden="true" className="size-4" />
          {opener.failed ? texts.markFailed : texts.markAllFailed}
        </p>
      )}
      {list.isPending ? (
        <div role="status" aria-label={texts.loading} className="flex flex-col gap-2">
          <Skeleton className="h-12 w-full" />
          <Skeleton className="h-12 w-full" />
        </div>
      ) : list.isError ? (
        <ErrorState
          message={texts.error}
          retryLabel={tr.systemStatus.retry}
          onRetry={() => void list.refetch()}
        />
      ) : list.data.items.length === 0 ? (
        <p className="flex items-center gap-2 py-4 text-sm text-muted-foreground">
          <Inbox aria-hidden="true" className="size-4" />
          {texts.emptyTitle}
        </p>
      ) : (
        <ul className="flex max-h-[60vh] flex-col gap-1 overflow-y-auto">
          {list.data.items.map((notification) => (
            <li key={notification.id}>
              <NotificationItem
                notification={notification}
                onOpen={opener.open}
                busy={opener.pendingId === notification.id}
              />
            </li>
          ))}
        </ul>
      )}
      <Link
        to={NOTIFICATIONS_PATH}
        onClick={onClose}
        className="self-start rounded-sm text-sm font-medium underline-offset-4 hover:underline focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
      >
        {texts.seeAll}
      </Link>
    </>
  );
}
