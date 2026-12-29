import { screen, waitFor, within } from '@testing-library/react';
import { delay, http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { Notification } from '@/shared/api/client';
import { gate } from '@/test/gate';
import { renderApp } from '@/test/renderApp';
import { hiddenListTop } from '@/test/scroll';
import {
  markReadUrl,
  notifications,
  notificationsServer,
  notificationsUrl,
  readAllUrl,
  requestDetail,
  requestUrl,
  server,
  userWith,
} from '@/test/server';
import { expectUsable, expectWaiting } from '@/test/waiting';

const requester = userWith(['Requester'], 'Rana Talep');
const list = () => screen.getByRole('list', { name: 'Bildirimler' });
const titles = () =>
  within(list())
    .getAllByRole('listitem')
    .map((item) => /Bildirim \d+/.exec(item.textContent)![0]);

function serve(rows: Notification[], asked: URLSearchParams[] = []) {
  server.use(...notificationsServer(() => rows, asked));
  return rows;
}

describe('NotificationsPage (spec 0015)', () => {
  it('AC-8: 21 notifications are 20 on the first page, newest first, and 1 on the second', async () => {
    const asked: URLSearchParams[] = [];
    serve(notifications(21), asked);
    const { user } = renderApp('/bildirimler', { user: requester });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Bildirimler' }),
    ).toBeInTheDocument();
    await screen.findByText('21 bildirim');
    expect(titles()).toEqual(Array.from({ length: 20 }, (_, i) => `Bildirim ${i + 1}`));
    expect(Object.fromEntries(asked.at(-1)!)).toEqual({ page: '1', pageSize: '20' });
    expect(screen.getByText('Sayfa 1 / 2')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));

    expect(await screen.findByText('Sayfa 2 / 2')).toBeInTheDocument();
    expect(titles()).toEqual(['Bildirim 21']);
    expect(screen.queryByRole('button', { name: 'Sonraki sayfa' })).not.toBeInTheDocument();
  });

  it('AC-8: while the next page loads the page says "Bildirimler yükleniyor", not the requests text (review r1 L-2)', async () => {
    const rows = notifications(21);
    let release!: () => void;
    const held = new Promise<void>((resolve) => (release = resolve));
    server.use(
      // first: MSW takes the first handler that matches
      http.get(notificationsUrl, async ({ request }) => {
        const page = Number(new URL(request.url).searchParams.get('page'));
        if (page === 2) await held;
        return HttpResponse.json({
          items: rows.slice((page - 1) * 20, page * 20),
          page,
          pageSize: 20,
          totalCount: rows.length,
        });
      }),
      ...notificationsServer(() => rows),
    );
    const { user } = renderApp('/bildirimler', { user: requester });
    await screen.findByText('21 bildirim');

    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));

    const pages = screen.getByRole('navigation', { name: 'Sayfalar' });
    expect(within(pages).getByRole('status')).toHaveTextContent('Bildirimler yükleniyor');
    expect(screen.queryByText('Talepler yükleniyor')).not.toBeInTheDocument();
    release();
    expect(await screen.findByText('Sayfa 2 / 2')).toBeInTheDocument();
  });

  it('AC-8: exactly 20 notifications have no next page', async () => {
    serve(notifications(20));
    renderApp('/bildirimler', { user: requester });

    await screen.findByText('20 bildirim');
    expect(titles()).toHaveLength(20);
    expect(screen.queryByRole('navigation', { name: 'Sayfalar' })).not.toBeInTheDocument();
  });

  it('AC-8: an unread notification says "Okunmadı" in words; a read one does not', async () => {
    serve(notifications(3, 1));
    renderApp('/bildirimler', { user: requester });

    await screen.findByText('3 bildirim');
    const items = within(list()).getAllByRole('listitem');
    expect(within(items[0]!).getByText('Okunmadı')).toBeInTheDocument();
    expect(within(items[1]!).queryByText('Okunmadı')).not.toBeInTheDocument();
    expect(within(items[2]!).queryByText('Okunmadı')).not.toBeInTheDocument();
  });

  it('AC-8: the page says it is loading', async () => {
    server.use(
      http.get(notificationsUrl, async () => {
        await delay('infinite');
        return HttpResponse.json({});
      }),
    );
    renderApp('/bildirimler', { user: requester });

    expect(
      await screen.findByRole('status', { name: 'Bildirimler yükleniyor' }),
    ).toBeInTheDocument();
  });

  it('AC-8: a failed page shows the error, and "Tekrar dene" loads it again', async () => {
    const rows = notifications(2);
    let fail = true;
    server.use(
      // first: MSW takes the first handler that matches
      http.get(notificationsUrl, () =>
        fail
          ? HttpResponse.error()
          : HttpResponse.json({ items: rows, page: 1, pageSize: 20, totalCount: rows.length }),
      ),
      ...notificationsServer(() => rows),
    );
    const { user } = renderApp('/bildirimler', { user: requester });

    expect(
      await screen.findByText('Bildirimler alınamadı. Sunucuya şu anda ulaşılamıyor.'),
    ).toBeInTheDocument();
    fail = false;
    await user.click(screen.getByRole('button', { name: 'Tekrar dene' }));

    expect(await screen.findByText('2 bildirim')).toBeInTheDocument();
  });

  it('AC-8: with no notification the page says "Bildiriminiz yok" and nothing can be marked', async () => {
    serve([]);
    renderApp('/bildirimler', { user: requester });

    expect(await screen.findByRole('heading', { name: 'Bildiriminiz yok' })).toBeInTheDocument();
    expectWaiting(screen.getByRole('button', { name: 'Tümünü okundu işaretle' }), {
      focused: false,
    });
  });

  it('S4 (spec 0026): with nothing unread a press on "Tümünü okundu işaretle" sends nothing', async () => {
    serve(notifications(2, 0));
    let posts = 0;
    server.use(
      http.post(readAllUrl, () => {
        posts += 1;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp('/bildirimler', { user: requester });
    await screen.findByText('2 bildirim');

    await user.click(screen.getByRole('button', { name: 'Tümünü okundu işaretle' }));

    expect(screen.getByRole('button', { name: 'Tümünü okundu işaretle' })).toHaveFocus();
    expect(posts).toBe(0);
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
    const { user } = renderApp('/bildirimler', { user: requester });
    const item = await screen.findByRole('button', { name: /Bildirim 1/ });

    await user.click(item);
    await waitFor(() => expectWaiting(item));
    held.open();

    expect(
      await screen.findByText('Bildirim okundu işaretlenemedi. Lütfen tekrar deneyin.'),
    ).toBeInTheDocument();
    expectUsable(item);
  });

  it('AC-8 / AC-9: the page works with the keyboard alone: next page, then open a notification', async () => {
    serve(notifications(21));
    server.use(
      http.get(requestUrl, ({ params }) =>
        HttpResponse.json(requestDetail({ number: String(params['number']) })),
      ),
    );
    const { user, router } = renderApp('/bildirimler', { user: requester });
    await screen.findByText('21 bildirim');

    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');
    await screen.findByText('Sayfa 2 / 2');
    expect(list()).toHaveFocus();

    await user.tab();
    expect(within(list()).getByRole('button', { name: /Bildirim 21/ })).toHaveFocus();
    await user.keyboard('{Enter}');

    expect(
      await screen.findByRole('button', { name: 'Bildirimler, 20 okunmamış' }),
    ).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/talepler/TLP-2026-000021');
  });

  it('AC-9: a read notification opens its request without marking it again', async () => {
    let marks = 0;
    serve(notifications(1, 0));
    server.use(
      http.post(markReadUrl, () => {
        marks++;
        return new HttpResponse(null, { status: 204 });
      }),
      http.get(requestUrl, () => HttpResponse.json(requestDetail())),
    );
    const { user, router } = renderApp('/bildirimler', { user: requester });

    await user.click(await screen.findByRole('button', { name: /Bildirim 1/ }));

    expect(router.state.location.pathname).toBe('/talepler/TLP-2026-000001');
    expect(marks).toBe(0);
  });

  it('AC-9: when marking fails the page shows the error and the notification stays unread', async () => {
    const rows = serve(notifications(2));
    server.use(http.post(markReadUrl, () => HttpResponse.error()));
    const { user, router } = renderApp('/bildirimler', { user: requester });

    await user.click(await screen.findByRole('button', { name: /Bildirim 1/ }));

    expect(
      await screen.findByText('Bildirim okundu işaretlenemedi. Lütfen tekrar deneyin.'),
    ).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/bildirimler');
    expect(rows[0]!.isRead).toBe(false);
    expect(
      within(within(list()).getAllByRole('listitem')[0]!).getByText('Okunmadı'),
    ).toBeInTheDocument();
  });

  it('AC-9 / CB-4 (spec 0026): "Tümünü okundu işaretle" marks every one read, clears the count and then waits with the focus', async () => {
    serve(notifications(3));
    const { user } = renderApp('/bildirimler', { user: requester });
    await screen.findByText('3 bildirim');

    await user.click(screen.getByRole('button', { name: 'Tümünü okundu işaretle' }));

    expect(await screen.findByRole('button', { name: 'Bildirimler' })).toBeInTheDocument();
    expect(within(list()).queryByText('Okunmadı')).not.toBeInTheDocument();
    expectWaiting(screen.getByRole('button', { name: 'Tümünü okundu işaretle' }));
  });
});

describe('NotificationsPage and the claim notice (spec 0021)', () => {
  it('AC-4: a claim notice reads "Biriminizdeki talep üstlenildi" with the claimer\'s name and opens the request', async () => {
    const manager = userWith(['ItUnitManager'], 'Mert Yönetici');
    const [row] = notifications(1);
    let marked = '';
    serve([
      { ...row!, kind: 'unitRequestClaimed', actorName: 'Bora Kaya', requestTitle: 'Bildirim 1' },
    ]);
    server.use(
      http.post(markReadUrl, ({ params }) => {
        marked = String(params.id);
        return new HttpResponse(null, { status: 204 });
      }),
      http.get(requestUrl, () => HttpResponse.json(requestDetail())),
    );
    const { user, router } = renderApp('/bildirimler', { user: manager });

    const item = await screen.findByRole('button', { name: /Bildirim 1/ });
    expect(item).toHaveTextContent('Biriminizdeki talep üstlenildi');
    expect(item).toHaveTextContent('Bora Kaya');
    expect(item).toHaveTextContent('TLP-2026-000001');

    await user.click(item);

    expect(marked).toBe('n-1');
    expect(router.state.location.pathname).toBe('/talepler/TLP-2026-000001');
  });
});

describe('NotificationsPage and the release notice (spec 0023)', () => {
  it('AC-6 (spec 0023): a release notice reads "Biriminizdeki talep bırakıldı" and opens the request', async () => {
    const manager = userWith(['ItUnitManager'], 'Mert Yönetici');
    const [row] = notifications(1);
    let marked = '';
    serve([
      { ...row!, kind: 'unitRequestReleased', actorName: 'Bora Kaya', requestTitle: 'Bildirim 1' },
    ]);
    server.use(
      http.post(markReadUrl, ({ params }) => {
        marked = String(params.id);
        return new HttpResponse(null, { status: 204 });
      }),
      http.get(requestUrl, () => HttpResponse.json(requestDetail())),
    );
    const { user, router } = renderApp('/bildirimler', { user: manager });

    const item = await screen.findByRole('button', { name: /Bildirim 1/ });
    expect(item).toHaveTextContent('Biriminizdeki talep bırakıldı');
    expect(item).toHaveTextContent('Bora Kaya');
    expect(item).toHaveTextContent('TLP-2026-000001');

    await user.click(item);

    expect(marked).toBe('n-1');
    expect(router.state.location.pathname).toBe('/talepler/TLP-2026-000001');
  });
});

describe('spec 0030 (B-23)', () => {
  it("CB-2 (spec 0030): a keyboard page change shows the list's top below the header", async () => {
    serve(notifications(21));
    const { user } = renderApp('/bildirimler', { user: requester });
    const list = await screen.findByRole('list', { name: 'Bildirimler' });
    const scrolled = hiddenListTop(list);

    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByText('Sayfa 2 / 2')).toBeInTheDocument();
    expect(scrolled).toHaveBeenCalledExactlyOnceWith({ block: 'start' });
    expect(list).toHaveFocus();
  });
});
