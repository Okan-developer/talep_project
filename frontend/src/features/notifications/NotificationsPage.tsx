import { CircleAlert, Inbox } from 'lucide-react';
import { useRef, useState } from 'react';
import { tr } from '@/shared/i18n/tr';
import { Button } from '@/shared/ui/button';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { focusListTop } from '@/shared/ui/focusList';
import { Pagination } from '@/shared/ui/Pagination';
import { Skeleton } from '@/shared/ui/skeleton';
import { PAGE_SIZE, useMarkAllRead, useNotifications, useUnreadCount } from './api';
import { NotificationItem, useOpenNotification } from './NotificationItem';

const texts = tr.notifications;

/**
 * Spec 0015, R-7 / R-8: every notification of the user, newest first, 20 a page. The page number is not in the
 * address, as on Taleplerim (spec 0004, G3).
 */
export function NotificationsPage() {
  const [page, setPage] = useState(1);
  const list = useNotifications(page, PAGE_SIZE);
  const unread = useUnreadCount();
  const markAll = useMarkAllRead();
  const opener = useOpenNotification();
  const listRef = useRef<HTMLUListElement>(null);

  const changePage = (next: number) => {
    setPage(next);
    focusListTop(listRef.current); // spec 0030
  };

  const loading = list.isPlaceholderData;

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold tracking-tight">{texts.title}</h1>
        <Button
          variant="outline"
          size="sm"
          pending={(unread.data ?? 0) === 0 || markAll.isPending} // spec 0026, S4: the focus stays when it is done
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
          <Skeleton className="h-14 w-full" />
          <Skeleton className="h-14 w-full" />
          <Skeleton className="h-14 w-full" />
        </div>
      ) : list.isError ? (
        <ErrorState
          message={texts.error}
          retryLabel={tr.systemStatus.retry}
          onRetry={() => void list.refetch()}
        />
      ) : list.data.totalCount === 0 ? (
        <EmptyState icon={Inbox} title={texts.emptyTitle} description={texts.emptyDescription} />
      ) : (
        <>
          <p className="text-sm text-muted-foreground">{texts.found(list.data.totalCount)}</p>
          <ul
            ref={listRef}
            tabIndex={-1}
            aria-label={texts.title}
            aria-busy={loading}
            className="flex flex-col gap-1 rounded-xl border p-2 focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
          >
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
          <Pagination
            page={list.data.page}
            pageCount={Math.max(1, Math.ceil(list.data.totalCount / list.data.pageSize))}
            onChange={changePage}
            busy={loading}
            loading={loading}
            loadingLabel={texts.loading}
          />
        </>
      )}
    </div>
  );
}
