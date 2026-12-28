import { useNavigate } from 'react-router';
import type { Notification } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { formatDateTime } from '@/shared/lib/format';
import { cn } from '@/shared/lib/utils';
import { pendingPress } from '@/shared/ui/pending';
import { useMarkRead } from './api';

const texts = tr.notifications;

/**
 * R-8 / AC-9: opening a notification marks it read first, then goes to the request; if marking fails the user
 * stays where they are and the error shows (plan 0015, Risk 5). A read one goes straight to the request.
 */
export function useOpenNotification(onOpened?: () => void) {
  const navigate = useNavigate();
  const markRead = useMarkRead();

  const open = (notification: Notification) => {
    const go = () => {
      onOpened?.();
      void navigate(`/talepler/${notification.requestNumber}`);
    };
    if (notification.isRead) {
      go();
      return;
    }
    markRead.mutate(notification.id, { onSuccess: go });
  };

  return {
    open,
    failed: markRead.isError,
    pendingId: markRead.isPending ? markRead.variables : undefined,
  };
}

/**
 * One notification (R-3): the event's text, Talep No and title, who did it and when. An unread one says
 * "Okunmadı" in words, not only by its look (R-7). While it is marked read it waits and keeps the focus (spec 0026, CB-2).
 */
export function NotificationItem({
  notification,
  onOpen,
  busy,
}: {
  notification: Notification;
  onOpen: (notification: Notification) => void;
  busy: boolean;
}) {
  const unread = !notification.isRead;
  return (
    <button
      type="button"
      {...pendingPress(busy, () => onOpen(notification))}
      aria-busy={busy}
      className={cn(
        'flex w-full flex-col items-start gap-1 rounded-md px-3 py-2 text-left text-sm hover:bg-muted focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none aria-disabled:cursor-not-allowed aria-disabled:opacity-60',
        unread && 'bg-muted/50',
      )}
    >
      <span className="flex w-full items-center gap-2">
        <span className={cn(unread ? 'font-semibold' : 'font-normal')}>
          {texts.kinds[notification.kind]}
        </span>
        {unread && (
          <span className="ml-auto shrink-0 rounded-full bg-primary px-2 py-0.5 text-xs font-medium text-primary-foreground">
            {texts.unread}
          </span>
        )}
      </span>
      <span>
        <span className="font-medium">{notification.requestNumber}</span> ·{' '}
        {notification.requestTitle}
      </span>
      <span className="text-xs text-muted-foreground">
        {notification.actorName} · {formatDateTime(notification.occurredAt)}
      </span>
    </button>
  );
}
