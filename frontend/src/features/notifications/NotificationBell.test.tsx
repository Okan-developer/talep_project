import { focusManager } from '@tanstack/react-query';
import { act, screen, waitFor, within } from '@testing-library/react';
import { delay, http, HttpResponse } from 'msw';
import { describe, expect, it, vi } from 'vitest';
import type { Notification } from '@/shared/api/client';
import { unreadCountQueryKey } from '@/features/notifications/api';
import { gate } from '@/test/gate';
import { renderApp } from '@/test/renderApp';
import {
  markReadUrl,
  notifications,
  notificationsServer,
  notificationsUrl,
  readAllUrl,
  requestDetail,
  requestUrl,
  server,
  unreadCountUrl,
  userWith,
} from '@/test/server';
import { expectUsable, expectWaiting } from '@/test/waiting';

const requester = userWith(['Requester'], 'Rana Talep');
const bell = () => screen.getByRole('button', { name: /^Bildirimler/ });
const badge = () => screen.queryByTestId('notification-badge');
const panel = () => screen.getByRole('dialog', { name: 'Bildirimler' });

function serve(rows: Notification[], asked: URLSearchParams[] = []) {
  server.use(...notificationsServer(() => rows, asked));
  return rows;
}

describe('NotificationBell (spec 0015)', () => {
  it('AC-6: with no unread notification the bell has no badge and is named "Bildirimler"', async () => {
    serve(notifications(2, 0));
    renderApp('/', { user: requester });

    expect(await screen.findByRole('button', { name: 'Bildirimler' })).toBeInTheDocument();
    expect(badge()).not.toBeInTheDocument();
  });

  it.each([
    [1, '1'],
    [42, '42'],
    [99, '99'],
    [100, '99+'],
  ])('AC-6: %i unread shows "%s" and the name holds the count', async (unread, shown) => {
    serve(notifications(unread));
    renderApp('/', { user: requester });

    expect(
      await screen.findByRole('button', { name: `Bildirimler, ${unread} okunmamış` }),
    ).toBeInTheDocument();
    expect(badge()).toHaveTextContent(shown);
  });

  it('AC-6: a page change shows a new notification', async () => {
    const rows = serve([]);
    const { user } = renderApp('/', { user: requester });
    await screen.findByRole('button', { name: 'Bildirimler' });

    rows.push(...notifications(1));
    await user.click(screen.getByRole('link', { name: 'Taleplerim' }));

    expect(
      await screen.findByRole('button', { name: 'Bildirimler, 1 okunmamış' }),
    ).toBeInTheDocument();
  });

  it('AC-6: while the tab is visible a new notification shows within 60 seconds; a hidden tab does not ask', async () => {
    // Spec 0032 (B-35): the hidden half is proven by counting the requests, not by a check made before a reply.
    // A request still running makes the next interval join it instead of sending one (TanStack Query), so each
    // interval is waited out until no count request runs: every hidden interval that asks is counted (review r1 L-1).
    vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
    try {
      const rows = serve([]);
      let asked = 0;
      server.use(
        http.get(unreadCountUrl, () => {
          asked += 1;
          return HttpResponse.json({ count: rows.filter((n) => !n.isRead).length });
        }),
      );
      const { queryClient } = renderApp('/', { user: requester });
      // waitFor polls with setInterval, which is fake here: wait in real time instead (docs/conventions.md)
      const until = async (done: () => boolean) => {
        for (let i = 0; i < 200 && !done(); i++) {
          await act(() => new Promise((resolve) => setTimeout(resolve, 10)));
        }
        expect(done()).toBe(true);
      };
      const settled = () =>
        until(() => queryClient.isFetching({ queryKey: unreadCountQueryKey }) === 0);
      await screen.findByRole('button', { name: 'Bildirimler' });
      await until(() => asked > 0);
      await settled();
      const before = asked;

      rows.push(...notifications(1));
      focusManager.setFocused(false);
      await act(() => vi.advanceTimersByTimeAsync(60_000));
      await settled();
      await act(() => vi.advanceTimersByTimeAsync(60_000));
      await settled();
      expect(screen.getByRole('button', { name: 'Bildirimler' })).toBeInTheDocument();

      focusManager.setFocused(true);
      await act(() => vi.advanceTimersByTimeAsync(60_000));
      expect(
        await screen.findByRole('button', { name: 'Bildirimler, 1 okunmamış' }),
      ).toBeInTheDocument();
      await settled();
      // Every request a hidden interval sent is counted here, each interval having been waited out (S1)
      expect(asked).toBe(before + 1);
    } finally {
      focusManager.setFocused(undefined);
      vi.useRealTimers();
    }
  });

  it('AC-7 / AC-4: the panel shows the last 10, newest first, with their content; the 11th is on "Tümünü gör"', async () => {
    const asked: URLSearchParams[] = [];
    const rows = serve(notifications(11, 1), asked);
    rows[0] = { ...rows[0]!, kind: 'reassignedAway', requestTitle: 'Yazıcı arızası' };
    const { user, router } = renderApp('/', { user: requester });

    await user.click(await screen.findByRole('button', { name: 'Bildirimler, 1 okunmamış' }));

    const items = await within(panel()).findAllByRole('listitem');
    expect(items).toHaveLength(10);
    expect(Object.fromEntries(asked.at(-1)!)).toEqual({ page: '1', pageSize: '10' });
    expect(items[0]).toHaveTextContent('Talep başka personele atandı');
    expect(items[0]).toHaveTextContent('TLP-2026-000001 · Yazıcı arızası');
    expect(items[0]).toHaveTextContent('Mert Yönetici · 14.12.2026 12:00');
    expect(within(items[0]!).getByText('Okunmadı')).toBeInTheDocument();
    expect(within(items[1]!).queryByText('Okunmadı')).not.toBeInTheDocument();
    expect(within(panel()).queryByText(/Bildirim 11/)).not.toBeInTheDocument();

    await user.click(within(panel()).getByRole('link', { name: 'Tümünü gör' }));

    expect(router.state.location.pathname).toBe('/bildirimler');
    expect(screen.queryByRole('dialog', { name: 'Bildirimler' })).not.toBeInTheDocument();
    expect(await screen.findByText(/Bildirim 11/)).toBeInTheDocument();
  });

  it('AC-7: the panel says it is loading', async () => {
    serve(notifications(1));
    server.use(
      http.get(notificationsUrl, async () => {
        await delay('infinite');
        return HttpResponse.json({});
      }),
    );
    const { user } = renderApp('/', { user: requester });

    await user.click(await screen.findByRole('button', { name: 'Bildirimler, 1 okunmamış' }));

    expect(
      within(panel()).getByRole('status', { name: 'Bildirimler yükleniyor' }),
    ).toBeInTheDocument();
  });

  it('AC-7: a failed panel shows the error, and "Tekrar dene" loads it again', async () => {
    const rows = serve(notifications(1));
    let fail = true;
    server.use(
      http.get(notificationsUrl, () =>
        fail
          ? HttpResponse.error()
          : HttpResponse.json({ items: rows, page: 1, pageSize: 10, totalCount: rows.length }),
      ),
    );
    const { user } = renderApp('/', { user: requester });
    await user.click(await screen.findByRole('button', { name: 'Bildirimler, 1 okunmamış' }));

    expect(
      await within(panel()).findByText('Bildirimler alınamadı. Sunucuya şu anda ulaşılamıyor.'),
    ).toBeInTheDocument();
    fail = false;
    await user.click(within(panel()).getByRole('button', { name: 'Tekrar dene' }));

    expect(await within(panel()).findByText(/Bildirim 1/)).toBeInTheDocument();
  });

  it('AC-7: with no notification the panel says "Bildiriminiz yok"', async () => {
    serve([]);
    const { user } = renderApp('/', { user: requester });

    await user.click(await screen.findByRole('button', { name: 'Bildirimler' }));

    expect(await within(panel()).findByText('Bildiriminiz yok')).toBeInTheDocument();
  });

  it('AC-7: the panel opens with the keyboard, Esc closes it and the focus goes back to the bell', async () => {
    serve(notifications(2));
    const { user } = renderApp('/', { user: requester });
    await screen.findByRole('button', { name: 'Bildirimler, 2 okunmamış' });

    bell().focus();
    await user.keyboard('{Enter}');
    expect(await within(panel()).findAllByRole('listitem')).toHaveLength(2);

    await user.keyboard('{Escape}');

    expect(screen.queryByRole('dialog', { name: 'Bildirimler' })).not.toBeInTheDocument();
    expect(bell()).toHaveFocus();
  });

  it('AC-9: opening a notification marks it read, opens the request and lowers the count', async () => {
    serve(notifications(2));
    server.use(
      http.get(requestUrl, ({ params }) =>
        HttpResponse.json(requestDetail({ number: String(params['number']) })),
      ),
    );
    const { user, router } = renderApp('/', { user: requester });
    await user.click(await screen.findByRole('button', { name: 'Bildirimler, 2 okunmamış' }));

    await user.click(within(panel()).getByRole('button', { name: /Bildirim 2/ }));

    expect(
      await screen.findByRole('button', { name: 'Bildirimler, 1 okunmamış' }),
    ).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/talepler/TLP-2026-000002');
    expect(screen.queryByRole('dialog', { name: 'Bildirimler' })).not.toBeInTheDocument();
  });

  it('AC-9: when marking fails the error shows, the user stays and the count stays', async () => {
    const rows = serve(notifications(2));
    server.use(http.post(markReadUrl, () => HttpResponse.error()));
    const { user, router } = renderApp('/', { user: requester });
    await user.click(await screen.findByRole('button', { name: 'Bildirimler, 2 okunmamış' }));

    await user.click(within(panel()).getByRole('button', { name: /Bildirim 2/ }));

    expect(
      await within(panel()).findByText('Bildirim okundu işaretlenemedi. Lütfen tekrar deneyin.'),
    ).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/');
    expect(rows[1]!.isRead).toBe(false);
    expect(screen.getByRole('button', { name: 'Bildirimler, 2 okunmamış' })).toBeInTheDocument();
  });

  it('AC-9 / CB-4 (spec 0026): "Tümünü okundu işaretle" clears the count and then waits with the focus', async () => {
    serve(notifications(3));
    const { user } = renderApp('/', { user: requester });
    await user.click(await screen.findByRole('button', { name: 'Bildirimler, 3 okunmamış' }));
    await within(panel()).findAllByRole('listitem');

    await user.click(within(panel()).getByRole('button', { name: 'Tümünü okundu işaretle' }));

    expect(await screen.findByRole('button', { name: 'Bildirimler' })).toBeInTheDocument();
    expect(badge()).not.toBeInTheDocument();
    expect(within(panel()).queryByText('Okunmadı')).not.toBeInTheDocument();
    expectWaiting(within(panel()).getByRole('button', { name: 'Tümünü okundu işaretle' }));
  });

  it('AC-9: a notification that came after the last count enables "Tümünü okundu işaretle" when the panel opens (review r1 L-1)', async () => {
    const rows = serve([]);
    const { user } = renderApp('/', { user: requester });
    await screen.findByRole('button', { name: 'Bildirimler' });
    rows.push(...notifications(1));

    await user.click(bell());

    expect(await within(panel()).findByText('Okunmadı')).toBeInTheDocument();
    expect(
      await screen.findByRole('button', { name: 'Bildirimler, 1 okunmamış' }),
    ).toBeInTheDocument();
    expectUsable(within(panel()).getByRole('button', { name: 'Tümünü okundu işaretle' }));
  });

  it('AC-9: when "Tümünü okundu işaretle" fails the error shows and the count stays', async () => {
    serve(notifications(3));
    server.use(http.post(readAllUrl, () => HttpResponse.error()));
    const { user } = renderApp('/', { user: requester });
    await user.click(await screen.findByRole('button', { name: 'Bildirimler, 3 okunmamış' }));

    await user.click(within(panel()).getByRole('button', { name: 'Tümünü okundu işaretle' }));

    expect(
      await within(panel()).findByText('Bildirimler okundu işaretlenemedi. Lütfen tekrar deneyin.'),
    ).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Bildirimler, 3 okunmamış' })).toBeInTheDocument();
  });

  it('CB-4 (spec 0026): while marking all read the button keeps the focus and a second press sends nothing', async () => {
    serve(notifications(3));
    const held = gate();
    let posts = 0;
    server.use(
      http.post(readAllUrl, async () => {
        posts += 1;
        await held.hold;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    held.close();
    const { user } = renderApp('/', { user: requester });
    await user.click(await screen.findByRole('button', { name: 'Bildirimler, 3 okunmamış' }));
    await within(panel()).findAllByRole('listitem');
    const markAll = within(panel()).getByRole('button', { name: 'Tümünü okundu işaretle' });

    await user.click(markAll);
    await waitFor(() => expectWaiting(markAll));
    await user.click(markAll);
    held.open();

    await waitFor(() => expect(posts).toBe(1));
    expectWaiting(markAll);
  });

  it('CB-2 (spec 0026): an unread notification keeps the focus while it is marked', async () => {
    serve(notifications(2));
    const held = gate();
    server.use(
      http.post(markReadUrl, async () => {
        await held.hold;
        return HttpResponse.error();
      }),
    );
    held.close();
    const { user } = renderApp('/', { user: requester });
    await user.click(await screen.findByRole('button', { name: 'Bildirimler, 2 okunmamış' }));
    const item = (await within(panel()).findAllByRole('button', { name: /Bildirim 1/ }))[0]!;

    await user.click(item);
    await waitFor(() => expectWaiting(item));
    held.open();

    expect(
      await within(panel()).findByText('Bildirim okundu işaretlenemedi. Lütfen tekrar deneyin.'),
    ).toBeInTheDocument();
    expectUsable(item);
  });
});
