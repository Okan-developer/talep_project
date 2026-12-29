import { notifyManager, onlineManager } from '@tanstack/react-query';
import { act, fireEvent, screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it, vi } from 'vitest';
import type { RequestSummary } from '@/shared/api/client';
import { SEARCH_DELAY_MS } from './listFilters';
import { renderApp } from '@/test/renderApp';
import { hiddenListTop } from '@/test/scroll';
import {
  filterRequestRows,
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
          hasAnyRequest: rows.length > 0,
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
          hasAnyRequest: rows.length > 0,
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
          return HttpResponse.json({
            items: [],
            page: 1,
            pageSize: 20,
            totalCount: 0,
            hasAnyRequest: false,
          });
        }
        return HttpResponse.json({
          items: summaries(1),
          page: 1,
          pageSize: 20,
          totalCount: 1,
          hasAnyRequest: true,
        });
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
      hasAnyRequest: rows.length > 0,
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

/** A row of "Taleplerim" with its own number, title and status. */
function row(n: number, title: string, status: RequestSummary['status'] = 'forwardedToUnit') {
  return { ...summaries(n)[0]!, title, status };
}

/** Requests of several statuses and Turkish titles, newest first. */
const mixed: RequestSummary[] = [
  row(6, 'Ağ bağlantısı yok', 'completed'),
  row(5, 'Disk %90 dolu', 'inProgress'),
  row(4, 'IŞIK arızası', 'completed'),
  row(3, 'İSTANBUL ofisi yazıcısı'),
  row(2, 'Monitör titriyor', 'assigned'),
  row(1, 'Fare çalışmıyor'),
];

const searchBox = () => screen.getByRole('searchbox', { name: 'Ara' });
const statusSelect = () => screen.getByRole('combobox', { name: 'Durum' });
const shownNumbers = () => bodyRows().map((r) => within(r).getByRole('link').textContent);
const lastAsked = (asked: URLSearchParams[]) => Object.fromEntries(asked.at(-1)!);

/** Serves `mixed` as the real server does, but first awaits `hold(query)` (a test holds or fails it). */
function heldResponse(
  rows: RequestSummary[],
  hold: (query: URLSearchParams) => Promise<void> | 'fail' | undefined,
) {
  return http.get(myRequestsUrl, async ({ request }) => {
    const query = new URL(request.url).searchParams;
    const held = hold(query);
    if (held === 'fail') return HttpResponse.error();
    if (held) await held;
    const page = Number(query.get('page') ?? '1');
    const matching = filterRequestRows(rows, query.get('status'), query.get('search'));
    return HttpResponse.json({
      items: matching.slice((page - 1) * 20, page * 20),
      page,
      pageSize: 20,
      totalCount: matching.length,
      hasAnyRequest: rows.length > 0,
    });
  });
}

describe('MyRequestsPage status filter and search (spec 0009)', () => {
  it('AC-1: opens with "Tümü" and an empty search; the statuses are "Tümü" and the 9 in dictionary order', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse(mixed, asked));
    renderApp('/taleplerim');

    await screen.findByRole('table', { name: 'Taleplerim' });
    expect(statusSelect()).toHaveValue('');
    expect(searchBox()).toHaveValue('');
    expect(shownNumbers()).toHaveLength(6);
    expect(lastAsked(asked)).toEqual({ page: '1' });
    expect(
      within(statusSelect())
        .getAllByRole('option')
        .map((o) => o.textContent),
    ).toEqual([
      'Tümü',
      'Onay Bekliyor',
      'Birime İletildi',
      'Atandı',
      'İşlemde',
      'Ek Bilgi Bekleniyor',
      'Tamamlandı',
      'Kapatıldı',
      'Reddedildi',
      'İptal Edildi',
    ]);
  });

  it('AC-1: choosing a status lists only that status at once, from page 1', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse(mixed, asked));
    const { user, router } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });

    await user.selectOptions(statusSelect(), 'Tamamlandı');

    expect(router.state.location.search).toBe('?durum=completed');
    expect(await screen.findByText('2 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000006', 'TLP-2026-000004']);
    expect(lastAsked(asked)).toEqual({ page: '1', status: 'completed' });
  });

  it('AC-2: the search finds by a part of the number and by a part of the title', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse(mixed, asked));
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });

    await user.type(searchBox(), '000002{Enter}');
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000002']);
    expect(lastAsked(asked)).toEqual({ page: '1', search: '000002' });

    await user.clear(searchBox());
    await user.type(searchBox(), 'arıza{Enter}');
    expect(await screen.findByRole('link', { name: 'TLP-2026-000004' })).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000004']);
  });

  it('AC-3: the search is sent trimmed; an empty or spaces-only search shows the whole list', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse(mixed, asked));
    const { user, router } = renderApp('/taleplerim?ara=disk');
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();

    await user.clear(searchBox());
    await user.type(searchBox(), '   {Enter}');

    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(router.state.location.search).toBe('');
    expect(lastAsked(asked)).toEqual({ page: '1' });

    await user.clear(searchBox());
    await user.type(searchBox(), '  ışık  {Enter}');
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1', search: 'ışık' });
  });

  it('AC-3: no more than 100 characters can be entered in the search', async () => {
    server.use(myRequestsResponse(mixed));
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });

    await user.click(searchBox());
    await user.paste('ş'.repeat(101));

    expect(searchBox()).toHaveAttribute('maxLength', '100');
    expect(searchBox()).toHaveValue('ş'.repeat(100));
  });

  it('AC-5: the search applies by itself shortly after typing stops, and the count is announced', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse(mixed, asked));
    const { user, router } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });

    await user.type(searchBox(), 'istanbul');

    // not yet: it waits for the typing to stop
    expect(router.state.location.search).toBe('');
    expect(asked.every((q) => !q.has('search'))).toBe(true);

    const count = await screen.findByText('1 talep bulundu');
    expect(count).toHaveAttribute('role', 'status');
    expect(count).toHaveAttribute('aria-live', 'polite');
    expect(router.state.location.search).toBe('?ara=istanbul');
    expect(shownNumbers()).toEqual(['TLP-2026-000003']);
    expect(asked.filter((q) => q.has('search'))).toHaveLength(1);
  });

  it('AC-5: Enter applies the search at once', async () => {
    server.use(myRequestsResponse(mixed));
    const { user, router } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });

    await user.type(searchBox(), 'monitör{Enter}');

    expect(router.state.location.search).toBe(`?ara=${encodeURIComponent('monitör')}`);
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
  });

  it('AC-5: on page 2 a status or search change goes back to page 1', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse(summaries(45), asked));
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });
    const pages = () => screen.getByRole('navigation', { name: 'Sayfalar' });

    await user.click(within(pages()).getByRole('button', { name: 'Sonraki sayfa' }));
    expect(await screen.findByText('Sayfa 2 / 3')).toBeInTheDocument();

    await user.selectOptions(statusSelect(), 'Birime İletildi');
    expect(await screen.findByText('Sayfa 1 / 3')).toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1', status: 'forwardedToUnit' });

    await user.click(within(pages()).getByRole('button', { name: 'Sonraki sayfa' }));
    expect(await screen.findByText('Sayfa 2 / 3')).toBeInTheDocument();

    await user.type(searchBox(), 'Talep 1{Enter}');
    expect(await screen.findByText('11 talep bulundu')).toBeInTheDocument();
    expect(screen.queryByRole('navigation', { name: 'Sayfalar' })).not.toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1', status: 'forwardedToUnit', search: 'Talep 1' });
  });

  it('AC-5: going back to filters used before also starts from page 1 (review 0009 round 1, M-1)', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse(summaries(45), asked));
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });
    const nextPage = () => user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));

    // a status, then "Tümü" again
    await nextPage();
    expect(await screen.findByText('Sayfa 2 / 3')).toBeInTheDocument();
    await user.selectOptions(statusSelect(), 'Birime İletildi');
    expect(await screen.findByText('Sayfa 1 / 3')).toBeInTheDocument();
    await user.selectOptions(statusSelect(), 'Tümü');
    expect(await screen.findByText('45 talep bulundu')).toBeInTheDocument();
    expect(screen.getByText('Sayfa 1 / 3')).toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1' });

    // a search, then the empty search again
    await nextPage();
    expect(await screen.findByText('Sayfa 2 / 3')).toBeInTheDocument();
    await user.type(searchBox(), 'Talep{Enter}');
    expect(await screen.findByText('Sayfa 1 / 3')).toBeInTheDocument();
    await user.clear(searchBox());
    await user.keyboard('{Enter}');
    await waitFor(() => expect(lastAsked(asked)).toEqual({ page: '1' }));
    expect(screen.getByText('Sayfa 1 / 3')).toBeInTheDocument();
  });

  it('AC-5: an earlier search that answers late never replaces the latest result', async () => {
    let release!: () => void;
    const late = new Promise<void>((resolve) => (release = resolve));
    let lateAnswered = false;
    server.use(
      heldResponse(summaries(3), (query) =>
        query.get('search') === 'Talep 1' ? late.then(() => void (lateAnswered = true)) : undefined,
      ),
    );
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });

    await user.type(searchBox(), 'Talep 1{Enter}');
    await user.clear(searchBox());
    await user.type(searchBox(), 'Talep 2{Enter}');
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000002']);

    release();
    await waitFor(() => expect(lateAnswered).toBe(true));
    await act(() => new Promise((resolve) => setTimeout(resolve, 50)));

    expect(shownNumbers()).toEqual(['TLP-2026-000002']);
    expect(searchBox()).toHaveValue('Talep 2');
  });

  it('AC-6: the status and search are in the address, the page number is not', async () => {
    server.use(myRequestsResponse(summaries(45)));
    const { user, router } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });

    await user.selectOptions(statusSelect(), 'Birime İletildi');
    await user.type(searchBox(), 'Talep{Enter}');
    await screen.findByText('45 talep bulundu');
    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await screen.findByText('Sayfa 2 / 3');

    expect([...new URLSearchParams(router.state.location.search)]).toEqual([
      ['durum', 'forwardedToUnit'],
      ['ara', 'Talep'],
    ]);
  });

  it('AC-6: back from a request’s detail shows the same status, search and list', async () => {
    server.use(
      myRequestsResponse(mixed),
      http.get(requestUrl, () => HttpResponse.json(requestDetail({ number: 'TLP-2026-000004' }))),
    );
    const { user, router } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });
    await user.selectOptions(statusSelect(), 'Tamamlandı');
    await user.type(searchBox(), 'ışık{Enter}');
    await screen.findByText('1 talep bulundu');
    await user.click(screen.getByRole('link', { name: 'TLP-2026-000004' }));
    expect(router.state.location.pathname).toBe('/talepler/TLP-2026-000004');

    await act(() => router.navigate(-1));

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(statusSelect()).toHaveValue('completed');
    expect(searchBox()).toHaveValue('ışık');
    expect(shownNumbers()).toEqual(['TLP-2026-000004']);
  });

  it('AC-6: the address opened on its own brings the list with the same filters', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse(mixed, asked));
    renderApp(`/taleplerim?durum=completed&ara=${encodeURIComponent('IŞIK')}`);

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(statusSelect()).toHaveValue('completed');
    expect(searchBox()).toHaveValue('IŞIK');
    expect(shownNumbers()).toEqual(['TLP-2026-000004']);
    expect(asked.map((q) => Object.fromEntries(q))).toEqual([
      { page: '1', status: 'completed', search: 'IŞIK' },
    ]);
  });

  it('a NUL in the address or the box is left out of the search, so the screen never shows an error (review 0009 round 2, L-1)', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse(mixed, asked));
    const { user } = renderApp('/taleplerim?ara=d%00isk');

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(searchBox()).toHaveValue('disk');
    expect(lastAsked(asked)).toEqual({ page: '1', search: 'disk' });

    await user.clear(searchBox());
    await user.paste('mon\u0000itör');
    await user.keyboard('{Enter}');

    expect(await screen.findByRole('link', { name: 'TLP-2026-000002' })).toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1', search: 'monitör' });
  });

  it('a tab in the search is searched as typed, without an error (review 0009 round 2, L-1)', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse([row(7, 'Yazıcı\tarızası'), ...mixed], asked));
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });

    await user.click(searchBox());
    await user.paste('cı\tar');
    await user.keyboard('{Enter}');

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1', search: 'cı\tar' });
  });

  it('AC-6: an unknown status opens with "Tümü", a 101-character search with its first 100, without an error', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse(mixed, asked));
    renderApp(`/taleplerim?durum=Completed&ara=${encodeURIComponent('ğ'.repeat(101))}`);

    expect(await screen.findByText('Aramanızla eşleşen talep yok')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(statusSelect()).toHaveValue('');
    expect(searchBox()).toHaveValue('ğ'.repeat(100));
    expect(lastAsked(asked)).toEqual({ page: '1', search: 'ğ'.repeat(100) });
  });

  it('AC-7: without a match it says so, and "Filtreleri temizle" brings back the whole list', async () => {
    server.use(myRequestsResponse(mixed));
    const { user, router } = renderApp(
      `/taleplerim?durum=completed&ara=${encodeURIComponent('yazıcı')}`,
    );

    expect(await screen.findByText('Aramanızla eşleşen talep yok')).toBeInTheDocument();
    expect(screen.getByText('0 talep bulundu')).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Filtreleri temizle' }));

    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(statusSelect()).toHaveValue('');
    expect(searchBox()).toHaveValue('');
    expect(router.state.location.search).toBe('');
    expect(shownNumbers()).toHaveLength(6);
  });

  it('AC-7: a user without any request sees "Henüz talebiniz yok" and "Yeni Talep", even with filters', async () => {
    server.use(myRequestsResponse([]));
    renderApp(`/taleplerim?durum=completed&ara=${encodeURIComponent('yazıcı')}`);

    const empty = await screen.findByText('Henüz talebiniz yok');
    expect(
      within(empty.parentElement!).getByRole('link', { name: 'Yeni Talep' }),
    ).toBeInTheDocument();
    expect(screen.queryByText('Aramanızla eşleşen talep yok')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Filtreleri temizle' })).not.toBeInTheDocument();
  });

  it('AC-10: while a filter loads, the previous list stays on screen and the result line says it is loading', async () => {
    let release!: () => void;
    const held = new Promise<void>((resolve) => (release = resolve));
    server.use(heldResponse(mixed, (query) => (query.has('status') ? held : undefined)));
    const { user } = renderApp('/taleplerim');
    await screen.findByText('6 talep bulundu');

    await user.selectOptions(statusSelect(), 'Tamamlandı');

    expect(await screen.findByText('Talepler yükleniyor')).toBeVisible();
    expect(table()).toHaveAttribute('aria-busy', 'true');
    expect(shownNumbers()).toHaveLength(6);
    expect(screen.queryByText('6 talep bulundu')).not.toBeInTheDocument();

    release();

    expect(await screen.findByText('2 talep bulundu')).toBeInTheDocument();
    expect(table()).toHaveAttribute('aria-busy', 'false');
    expect(screen.queryByText('Talepler yükleniyor')).not.toBeInTheDocument();
  });

  it('AC-10: a filter that fails shows the Turkish error, and retry loads with the same status and search', async () => {
    const asked: URLSearchParams[] = [];
    server.use(heldResponse(mixed, (query) => (query.has('status') ? 'fail' : undefined)));
    const { user } = renderApp('/taleplerim');
    await screen.findByText('6 talep bulundu');

    await user.selectOptions(statusSelect(), 'Tamamlandı');
    await user.type(searchBox(), 'ışık{Enter}');
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Talepler alınamadı. Sunucuya şu anda ulaşılamıyor.');

    server.use(myRequestsResponse(mixed, asked));
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1', status: 'completed', search: 'ışık' });
  });

  it('AC-10: the search and the status have visible labels; search, filter and "Filtreleri temizle" work by keyboard alone', async () => {
    server.use(myRequestsResponse(mixed));
    const { user } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });

    expect(screen.getByText('Ara', { selector: 'label' })).toBeVisible();
    expect(screen.getByText('Durum', { selector: 'label' })).toBeVisible();

    screen.getByRole('link', { name: 'Yeni Talep' }).focus();
    await user.tab();
    expect(searchBox()).toHaveFocus();
    await user.keyboard('bulunmayan{Enter}');
    await user.tab();
    expect(statusSelect()).toHaveFocus();

    // a filter change leaves the focus where the user is (plan 0009, Risk 10)
    const clear = await screen.findByRole('button', { name: 'Filtreleri temizle' });
    expect(statusSelect()).toHaveFocus();
    await user.tab();
    expect(clear).toHaveFocus();
    await user.keyboard('{Enter}');

    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(searchBox()).toHaveValue('');
  });
});

describe('MyRequestsPage regressions (0009 ship review)', () => {
  /**
   * Runs `steps` while the search waits to apply: only the timer functions are faked (promises, MSW and
   * React keep running on real microtasks), so the steps always happen inside the wait, however slow the
   * machine, and the wait then ends at once. The steps use `fireEvent`: user-event waits on a timer between
   * its steps. TanStack Query hands its results over on a `setTimeout(0)`, which would be lost to the fake
   * timers, so it hands them over on a microtask meanwhile. The real timers come back for the checks that
   * follow.
   */
  async function duringSearchDelay(steps: () => void, beforeDelayEnds: () => void) {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    notifyManager.setScheduler(queueMicrotask);
    try {
      steps();
      beforeDelayEnds();
      await act(() => vi.advanceTimersByTimeAsync(SEARCH_DELAY_MS));
    } finally {
      vi.useRealTimers();
      notifyManager.setScheduler((callback) => setTimeout(callback, 0));
    }
  }

  it('a status chosen while a search waits to apply is kept, and the search applies with it', async () => {
    server.use(myRequestsResponse(mixed));
    const { router } = renderApp('/taleplerim');
    await screen.findByText('6 talep bulundu');

    await duringSearchDelay(
      () => {
        fireEvent.change(searchBox(), { target: { value: 'ışık' } });
        fireEvent.change(statusSelect(), { target: { value: 'completed' } });
      },
      // the status applied at once, the search still waits
      () => expect(router.state.location.search).toBe('?durum=completed'),
    );

    expect([...new URLSearchParams(router.state.location.search)]).toEqual([
      ['durum', 'completed'],
      ['ara', 'ışık'],
    ]);
    expect(statusSelect()).toHaveValue('completed');
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
  });

  it('R-5: the menu clicked while a search waits to apply resets the status and the search', async () => {
    server.use(myRequestsResponse(mixed));
    const { router } = renderApp('/taleplerim?durum=completed');
    await screen.findByText('2 talep bulundu');

    await duringSearchDelay(
      () => {
        fireEvent.change(searchBox(), { target: { value: 'ışık' } });
        fireEvent.click(screen.getByRole('link', { name: 'Taleplerim' }));
      },
      () => expect(router.state.location.search).toBe(''),
    );

    expect(router.state.location.search).toBe('');
    expect(statusSelect()).toHaveValue('');
    expect(searchBox()).toHaveValue('');
    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
  });

  it('after "Filtreleri temizle" by keyboard, the focus goes to the list, not the page body', async () => {
    server.use(myRequestsResponse(mixed));
    const { user } = renderApp('/taleplerim?ara=bulunmayan');
    const clear = await screen.findByRole('button', { name: 'Filtreleri temizle' });

    clear.focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(document.activeElement).not.toBe(document.body);
    expect(table()).toHaveFocus();
  });

  it('when the list fails to load after "Filtreleri temizle", the focus goes to the retry button', async () => {
    server.use(heldResponse(mixed, (query) => (query.has('search') ? undefined : 'fail')));
    const { user } = renderApp('/taleplerim?ara=bulunmayan');
    const clear = await screen.findByRole('button', { name: 'Filtreleri temizle' });

    clear.focus();
    await user.keyboard('{Enter}');

    const alert = await screen.findByRole('alert');
    expect(within(alert).getByRole('button', { name: 'Tekrar dene' })).toHaveFocus();
  });

  it('the focus goes to the list also when the whole list comes back from the cache', async () => {
    server.use(myRequestsResponse(mixed));
    const { user } = renderApp('/taleplerim');
    await screen.findByText('6 talep bulundu');

    await user.type(searchBox(), 'bulunmayan{Enter}');
    const clear = await screen.findByRole('button', { name: 'Filtreleri temizle' });
    clear.focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(table()).toHaveFocus();
  });
});

describe('MyRequestsPage, a list that shrinks under the open page (spec 0010, R-9)', () => {
  it('AC-9: the last page that has rows is shown, never an empty table or "Sayfa 2 / 1"', async () => {
    const rows = summaries(21);
    server.use(myRequestsResponse(rows));
    const { user, queryClient } = renderApp('/taleplerim');
    await screen.findByRole('table', { name: 'Taleplerim' });
    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await screen.findByText('Sayfa 2 / 2');
    expect(bodyRows()).toHaveLength(1);

    rows.splice(20); // the oldest request left the list (e.g. another status under a filter)
    await act(() => queryClient.invalidateQueries());

    // page 1 may first come from the cache (21 requests), then from the server (20)
    await screen.findByText('20 talep bulundu');
    expect(bodyRows()).toHaveLength(20);
    expect(screen.queryByText(/Sayfa 2 \/ 1/)).not.toBeInTheDocument();
    expect(screen.queryByRole('navigation', { name: 'Sayfalar' })).not.toBeInTheDocument();
    expect(table()).toHaveFocus();
  });
});

describe('spec 0030 (B-23)', () => {
  it("CB-1 (spec 0030): a keyboard page change shows the list's top below the header", async () => {
    server.use(myRequestsResponse(summaries(21)));
    const { user } = renderApp('/taleplerim');
    const list = await screen.findByRole('table', { name: 'Taleplerim' });
    const scrolled = hiddenListTop(list);

    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByText('Sayfa 2 / 2')).toBeInTheDocument();
    expect(scrolled).toHaveBeenCalledExactlyOnceWith({ block: 'start' });
    expect(list).toHaveFocus();
  });

  it("CB-4 (spec 0030): a page change with the mouse also shows the list's top, without a focus ring", async () => {
    server.use(myRequestsResponse(summaries(21)));
    const { user } = renderApp('/taleplerim');
    const list = await screen.findByRole('table', { name: 'Taleplerim' });
    const scrolled = hiddenListTop(list);

    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));

    expect(await screen.findByText('Sayfa 2 / 2')).toBeInTheDocument();
    expect(scrolled).toHaveBeenCalledExactlyOnceWith({ block: 'start' });
    expect(list).toHaveFocus();
  });
});
