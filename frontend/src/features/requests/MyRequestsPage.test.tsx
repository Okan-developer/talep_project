import { onlineManager } from '@tanstack/react-query';
import { act, screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { RequestSummary } from '@/shared/api/client';
import { renderApp } from '@/test/renderApp';
import {
  loginUrl,
  myRequestsResponse,
  myRequestsUrl,
  requestDetail,
  requestsUrl,
  requestUrl,
  server,
  sessionFor,
  summaries,
  userWith,
} from '@/test/server';

const table = () => screen.getByRole('table', { name: 'Taleplerim' });
const bodyRows = () => within(table()).getAllByRole('row').slice(1);

describe('MyRequestsPage (spec 0004)', () => {
  it('AC-9: lists the requests with their columns, newest first, dates in Turkish time', async () => {
    server.use(myRequestsResponse(summaries(2)));
    renderApp('/taleplerim');

    await screen.findByRole('table', { name: 'Taleplerim' });
    expect(
      within(table())
        .getAllByRole('columnheader')
        .map((h) => h.textContent),
    ).toEqual([
      'Talep No',
      'Başlık',
      'BT Birimi',
      'Kategori',
      'Öncelik',
      'Durum',
      'Oluşturma tarihi',
    ]);
    const cells = within(bodyRows()[0]!)
      .getAllByRole('cell')
      .map((c) => c.textContent);
    expect(cells).toEqual([
      'TLP-2026-000002',
      'Talep 2',
      'BT Sistem',
      'Sunucu',
      'Yüksek',
      'Birime İletildi',
      '30.11.2026 11:02',
    ]);
    expect(within(bodyRows()[1]!).getByRole('link')).toHaveTextContent('TLP-2026-000001');
  });

  it('AC-9: a new request is at the top of the list without reloading the page', async () => {
    const rows: RequestSummary[] = [];
    server.use(
      myRequestsResponse(rows),
      http.post(requestsUrl, () => {
        rows.unshift(summaries(1)[0]!);
        return HttpResponse.json(requestDetail(), { status: 201 });
      }),
      http.get(requestUrl, () => HttpResponse.json(requestDetail())),
    );
    const { user } = renderApp('/taleplerim');
    expect(await screen.findByText('Henüz talebiniz yok')).toBeInTheDocument();

    await user.click(screen.getByRole('link', { name: 'Yeni Talep Oluştur' }));
    await user.selectOptions(screen.getByLabelText(/BT Birimi/), 'BT Yazılım');
    await user.selectOptions(screen.getByLabelText(/Kategori/), 'Hata Bildirimi');
    await user.type(screen.getByLabelText(/Başlık/), 'Yazıcı çalışmıyor');
    await user.type(screen.getByLabelText(/Açıklama/), 'Üçüncü kattaki yazıcı kağıt sıkıştırıyor.');
    await user.click(screen.getByRole('button', { name: 'Talep Oluştur' }));
    await screen.findByText('Talebiniz oluşturuldu: TLP-2026-000001');
    await user.click(screen.getByRole('link', { name: 'Taleplerim' }));

    expect(await screen.findByRole('link', { name: 'TLP-2026-000001' })).toBeInTheDocument();
  });

  it('AC-10: 21 requests are 20 on the first page and 1 on the second', async () => {
    server.use(myRequestsResponse(summaries(21)));
    const { user } = renderApp('/taleplerim');

    await screen.findByRole('table', { name: 'Taleplerim' });
    expect(bodyRows()).toHaveLength(20);
    const pages = screen.getByRole('navigation', { name: 'Sayfalar' });
    expect(pages).toHaveTextContent('Sayfa 1 / 2');
    expect(within(pages).queryByRole('button', { name: 'Önceki sayfa' })).not.toBeInTheDocument();

    await user.click(within(pages).getByRole('button', { name: 'Sonraki sayfa' }));

    expect(await screen.findByRole('link', { name: 'TLP-2026-000001' })).toBeInTheDocument();
    expect(bodyRows()).toHaveLength(1);
    expect(screen.getByRole('navigation', { name: 'Sayfalar' })).toHaveTextContent('Sayfa 2 / 2');
    expect(screen.queryByRole('button', { name: 'Sonraki sayfa' })).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Önceki sayfa' }));
    expect(await screen.findByRole('link', { name: 'TLP-2026-000021' })).toBeInTheDocument();
  });

  it('AC-15: after a page change with the keyboard the focus is on the list, and Tab reaches its first request', async () => {
    server.use(myRequestsResponse(summaries(21)));
    const { user } = renderApp('/taleplerim');
    const table = await screen.findByRole('table', { name: 'Taleplerim' });

    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByRole('link', { name: 'TLP-2026-000001' })).toBeInTheDocument();
    expect(table).toHaveFocus();
    await user.tab();
    expect(screen.getByRole('link', { name: 'TLP-2026-000001' })).toHaveFocus();

    screen.getByRole('button', { name: 'Önceki sayfa' }).focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByRole('link', { name: 'TLP-2026-000021' })).toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'Taleplerim' })).toHaveFocus();
  });

  it('AC-14: while the next page loads, the page area says so visibly and its buttons wait', async () => {
    const rows = summaries(41);
    let release!: () => void;
    const gate = new Promise<void>((resolve) => (release = resolve));
    server.use(
      http.get(myRequestsUrl, async ({ request }) => {
        const page = Number(new URL(request.url).searchParams.get('page') ?? '1');
        if (page === 2) await gate;
        return HttpResponse.json({
          items: rows.slice((page - 1) * 20, page * 20),
          page,
          pageSize: 20,
          totalCount: rows.length,
        });
      }),
    );
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });
    const pages = () => screen.getByRole('navigation', { name: 'Sayfalar' });
    expect(within(pages()).queryByText('Talepler yükleniyor')).not.toBeInTheDocument();

    await user.click(within(pages()).getByRole('button', { name: 'Sonraki sayfa' }));

    expect(await within(pages()).findByText('Talepler yükleniyor')).toBeVisible();
    expect(within(pages()).getByRole('button', { name: 'Sonraki sayfa' })).toBeDisabled();

    release();

    expect(await screen.findByRole('link', { name: 'TLP-2026-000021' })).toBeInTheDocument();
    expect(within(pages()).queryByText('Talepler yükleniyor')).not.toBeInTheDocument();
    expect(within(pages()).getByRole('button', { name: 'Sonraki sayfa' })).toBeEnabled();
    expect(pages()).toHaveTextContent('Sayfa 2 / 3');
  });

  it('AC-15: when the next page fails, the focus goes to the retry button, which recovers', async () => {
    const rows = summaries(21);
    server.use(
      http.get(myRequestsUrl, ({ request }) => {
        const page = Number(new URL(request.url).searchParams.get('page') ?? '1');
        if (page === 2) return HttpResponse.error();
        return HttpResponse.json({
          items: rows.slice(0, 20),
          page,
          pageSize: 20,
          totalCount: rows.length,
        });
      }),
    );
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });

    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Talepler alınamadı. Sunucuya şu anda ulaşılamıyor.');
    expect(within(alert).getByRole('button', { name: 'Tekrar dene' })).toHaveFocus();

    server.use(myRequestsResponse(rows));
    await user.keyboard('{Enter}');
    expect(await screen.findByRole('link', { name: 'TLP-2026-000001' })).toBeInTheDocument();
  });

  it('AC-10: exactly 20 requests have no next page', async () => {
    server.use(myRequestsResponse(summaries(20)));
    renderApp('/taleplerim');

    await screen.findByRole('table', { name: 'Taleplerim' });
    expect(bodyRows()).toHaveLength(20);
    expect(screen.queryByRole('navigation', { name: 'Sayfalar' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Sonraki sayfa' })).not.toBeInTheDocument();
  });

  it('AC-11: without requests it says "Henüz talebiniz yok" and the button opens the form', async () => {
    const { user, router } = renderApp('/taleplerim');

    const empty = await screen.findByText('Henüz talebiniz yok');
    const region = empty.parentElement!;
    await user.click(within(region).getByRole('link', { name: 'Yeni Talep' }));

    expect(router.state.location.pathname).toBe('/talepler/yeni');
    expect(
      screen.getByRole('heading', { level: 1, name: 'Yeni Talep Oluştur' }),
    ).toBeInTheDocument();
  });

  it('AC-14: shows loading, then a Turkish error whose retry recovers', async () => {
    server.use(http.get(myRequestsUrl, () => HttpResponse.error()));
    const { user } = renderApp('/taleplerim');

    expect(screen.getByRole('status', { name: 'Talepler yükleniyor' })).toBeInTheDocument();
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Talepler alınamadı. Sunucuya şu anda ulaşılamıyor.');

    server.use(myRequestsResponse(summaries(1)));
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));
    expect(await screen.findByRole('link', { name: 'TLP-2026-000001' })).toBeInTheDocument();
  });

  it('AC-15: a request is opened with the keyboard alone', async () => {
    server.use(
      myRequestsResponse(summaries(1)),
      http.get(requestUrl, () => HttpResponse.json(requestDetail())),
    );
    const { user, router } = renderApp('/taleplerim');

    const link = await screen.findByRole('link', { name: 'TLP-2026-000001' });
    link.focus();
    await user.keyboard('{Enter}');

    expect(router.state.location.pathname).toBe('/talepler/TLP-2026-000001');
  });

  it('AC-9: after "Çıkış" the next user in the same tab never sees the previous user’s requests', async () => {
    const userA = userWith(['Requester'], 'Ayşe Yılmaz');
    const userB = {
      ...userWith(['Requester'], 'Mehmet Demir'),
      id: '019ab000-0000-7000-8000-0000000000aa',
    };
    let releaseB!: () => void;
    const bAnswered = new Promise<void>((resolve) => (releaseB = resolve));
    let signedIn = userA;
    server.use(
      http.get(myRequestsUrl, async () => {
        if (signedIn === userB) {
          await bAnswered;
          return HttpResponse.json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
        }
        return HttpResponse.json({ items: summaries(1), page: 1, pageSize: 20, totalCount: 1 });
      }),
      http.post(loginUrl, () => {
        signedIn = userB;
        return HttpResponse.json(sessionFor(userB));
      }),
    );
    const { user } = renderApp('/taleplerim', { user: userA });
    expect(await screen.findByRole('link', { name: 'TLP-2026-000001' })).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Çıkış' }));
    await user.type(await screen.findByLabelText('E-posta'), 'mehmet@demo.local');
    await user.type(screen.getByLabelText('Parola'), 'Demo.2026!');
    await user.click(screen.getByRole('button', { name: 'Giriş yap' }));
    await user.click(await screen.findByRole('link', { name: 'Taleplerim' }));

    // B's own list has not arrived yet: nothing of A's may be on the screen meanwhile
    expect(await screen.findByRole('status', { name: 'Talepler yükleniyor' })).toBeInTheDocument();
    expect(screen.queryByText('TLP-2026-000001')).not.toBeInTheDocument();
    releaseB();
    expect(await screen.findByText('Henüz talebiniz yok')).toBeInTheDocument();
    expect(screen.queryByText('TLP-2026-000001')).not.toBeInTheDocument();
  });
});

/**
 * Serves `rows` 20 a page, except page 2, which answers by `secondPage(attempt)`: 'fail' is a network
 * error; a promise is awaited first, so a test can hold the page while it checks the loading state.
 */
function pagesWithSecond(
  rows: RequestSummary[],
  secondPage: (attempt: number) => 'fail' | 'ok' | Promise<'fail' | 'ok'>,
) {
  let attempts = 0;
  return http.get(myRequestsUrl, async ({ request }) => {
    const page = Number(new URL(request.url).searchParams.get('page') ?? '1');
    if (page === 2) {
      attempts += 1;
      if ((await secondPage(attempts)) === 'fail') return HttpResponse.error();
    }
    return HttpResponse.json({
      items: rows.slice((page - 1) * 20, page * 20),
      page,
      pageSize: 20,
      totalCount: rows.length,
    });
  });
}

const pageLoading = () =>
  within(screen.getByRole('navigation', { name: 'Sayfalar' })).findByText('Talepler yükleniyor');

describe('MyRequestsPage keyboard focus (spec 0008)', () => {
  it('CB-2: after a failed page is retried, the focus stays on the list while it loads and after, and Tab reaches its first request', async () => {
    let release!: () => void;
    const retried = new Promise<'ok'>((resolve) => (release = () => resolve('ok')));
    server.use(pagesWithSecond(summaries(21), (attempt) => (attempt === 1 ? 'fail' : retried)));
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });
    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');
    const alert = await screen.findByRole('alert');
    expect(within(alert).getByRole('button', { name: 'Tekrar dene' })).toHaveFocus();

    await user.keyboard('{Enter}');

    // loading again: the list is back on screen and holds the focus, not the page body
    expect(await pageLoading()).toBeVisible();
    expect(screen.getByRole('table', { name: 'Taleplerim' })).toHaveFocus();
    release();
    expect(await screen.findByRole('link', { name: 'TLP-2026-000001' })).toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'Taleplerim' })).toHaveFocus();
    await user.tab();
    expect(screen.getByRole('link', { name: 'TLP-2026-000001' })).toHaveFocus();
  });

  it('CB-3: when the retry fails again, the focus returns to the retry button', async () => {
    let release!: () => void;
    const retried = new Promise<'fail'>((resolve) => (release = () => resolve('fail')));
    server.use(pagesWithSecond(summaries(21), (attempt) => (attempt === 1 ? 'fail' : retried)));
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });
    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');
    await screen.findByRole('alert');

    await user.keyboard('{Enter}');
    expect(await pageLoading()).toBeVisible();
    release();

    const again = await screen.findByRole('alert');
    expect(within(again).getByRole('button', { name: 'Tekrar dene' })).toHaveFocus();
  });

  it('a page that comes back by itself (reconnect) leaves the focus where the user moved it', async () => {
    server.use(pagesWithSecond(summaries(21), (attempt) => (attempt === 1 ? 'fail' : 'ok')));
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });
    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');
    await screen.findByRole('alert');
    const elsewhere = screen.getByRole('link', { name: 'Yeni Talep' });
    elsewhere.focus();

    // the network drops and returns: TanStack refetches the failed page without the user asking
    act(() => onlineManager.setOnline(false));
    act(() => onlineManager.setOnline(true));

    expect(await screen.findByRole('link', { name: 'TLP-2026-000001' })).toBeInTheDocument();
    expect(elsewhere).toHaveFocus();
  });

  it('PB-4: opening the page, a first-load error and its retry move the focus nowhere', async () => {
    server.use(http.get(myRequestsUrl, () => HttpResponse.error()));
    const { user } = renderApp('/taleplerim');

    const alert = await screen.findByRole('alert');
    expect(document.body).toHaveFocus();

    server.use(myRequestsResponse(summaries(1)));
    within(alert).getByRole('button', { name: 'Tekrar dene' }).focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByRole('link', { name: 'TLP-2026-000001' })).toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'Taleplerim' })).not.toHaveFocus();
    expect(document.body).toHaveFocus();
  });
});
