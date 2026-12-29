import { act, screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { AssignedRequestSummary, RequestDetail } from '@/shared/api/client';
import { renderApp } from '@/test/renderApp';
import { hiddenListTop } from '@/test/scroll';
import {
  assignedSummaries,
  assignedToMeResponse,
  assignedToMeUrl,
  changeStatusUrl,
  filterRequestRows,
  requestDetail,
  requestUrl,
  server,
  userWith,
} from '@/test/server';

const staff = userWith(['SoftwareStaff'], 'Ayşe Yılmaz');
const table = () => screen.getByRole('table', { name: 'Bana Atanan İşler' });
const bodyRows = () => within(table()).getAllByRole('row').slice(1);

describe('AssignedToMePage (spec 0011)', () => {
  it('AC-1: lists the requests assigned to the user with their columns, newest first, in every status', async () => {
    const rows = assignedSummaries(3);
    rows[0] = { ...rows[0]!, status: 'completed', priority: 'high' };
    rows[1] = { ...rows[1]!, status: 'inProgress' };
    server.use(assignedToMeResponse(() => rows));
    renderApp('/bana-atananlar', { user: staff });

    await screen.findByRole('table', { name: 'Bana Atanan İşler' });
    expect(
      within(table())
        .getAllByRole('columnheader')
        .map((h) => h.textContent),
    ).toEqual([
      'Talep No',
      'Başlık',
      'Kategori',
      'Talep sahibi',
      'Öncelik',
      'Durum',
      'Oluşturma tarihi',
    ]);
    const cells = (row: HTMLElement) =>
      within(row)
        .getAllByRole('cell')
        .map((c) => c.textContent);
    expect(cells(bodyRows()[0]!)).toEqual([
      'TLP-2026-000003',
      'Atanan talep 3',
      'Hata Bildirimi',
      'Rana Talep',
      'Yüksek',
      'Tamamlandı',
      '30.11.2026 11:03',
    ]);
    expect(cells(bodyRows()[1]!)[5]).toBe('İşlemde');
    expect(cells(bodyRows()[2]!)[5]).toBe('Atandı');
    expect(screen.getByText('3 talep bulundu')).toBeInTheDocument();
    expect(within(bodyRows()[0]!).getByRole('link', { name: 'TLP-2026-000003' })).toHaveAttribute(
      'href',
      '/talepler/TLP-2026-000003',
    );
  });

  it('AC-1: 21 requests make two pages; the second has one, and the focus goes to the list', async () => {
    server.use(assignedToMeResponse(() => assignedSummaries(21)));
    const { user } = renderApp('/bana-atananlar', { user: staff });
    await screen.findByRole('table', { name: 'Bana Atanan İşler' });
    expect(bodyRows()).toHaveLength(20);
    expect(screen.getByText('Sayfa 1 / 2')).toBeInTheDocument();

    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');

    await screen.findByText('Sayfa 2 / 2');
    expect(bodyRows()).toHaveLength(1);
    expect(within(bodyRows()[0]!).getByRole('link')).toHaveTextContent('TLP-2026-000001');
    expect(table()).toHaveFocus();
  });

  it('AC-2: a user with no assigned request sees "Size atanmış talep yok"', async () => {
    server.use(assignedToMeResponse(() => []));
    renderApp('/bana-atananlar', { user: userWith(['ItUnitManager'], 'Mert Yönetici') });

    expect(await screen.findByText('Size atanmış talep yok')).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it('AC-9: loading is said in Turkish; an error is Turkish and retry loads the list', async () => {
    let fail = true;
    server.use(
      http.get(assignedToMeUrl, () => (fail ? new HttpResponse(null, { status: 503 }) : undefined)),
      assignedToMeResponse(() => assignedSummaries(1)),
    );
    const { user } = renderApp('/bana-atananlar', { user: staff });

    expect(screen.getByRole('status', { name: 'Atanan işler yükleniyor' })).toBeInTheDocument();
    expect(
      await screen.findByText('Atanan işler alınamadı. Sunucuya şu anda ulaşılamıyor.'),
    ).toBeInTheDocument();

    fail = false;
    await user.click(screen.getByRole('button', { name: 'Tekrar dene' }));
    expect(await screen.findByRole('table', { name: 'Bana Atanan İşler' })).toBeInTheDocument();
  });

  it('a list that shrinks under the open page shows its last page with rows, never "Sayfa 2 / 1" (spec 0010, R-9)', async () => {
    let rows = assignedSummaries(21);
    server.use(assignedToMeResponse(() => rows));
    const { user, queryClient } = renderApp('/bana-atananlar', { user: staff });
    await screen.findByRole('table', { name: 'Bana Atanan İşler' });
    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await screen.findByText('Sayfa 2 / 2');

    rows = rows.slice(0, 20);
    await act(() => queryClient.invalidateQueries());

    await screen.findByText('20 talep bulundu');
    expect(bodyRows()).toHaveLength(20);
    expect(screen.queryByText(/Sayfa 2 \/ 1/)).not.toBeInTheDocument();
    expect(table()).toHaveFocus();
  });
});

/** An assigned request of `status`, numbered `n`, with `title`. */
function row(
  n: number,
  title: string,
  status: AssignedRequestSummary['status'] = 'assigned',
): AssignedRequestSummary {
  return { ...assignedSummaries(n)[0]!, title, status };
}

/** Assigned requests of several statuses and Turkish titles, newest first. */
const mixed: AssignedRequestSummary[] = [
  row(6, 'Ağ bağlantısı yok', 'completed'),
  row(5, 'Disk %90 dolu', 'inProgress'),
  row(4, 'IŞIK arızası', 'completed'),
  row(3, 'İSTANBUL ofisi yazıcısı'),
  row(2, 'Monitör titriyor', 'inProgress'),
  row(1, 'Fare çalışmıyor'),
];

const searchBox = () => screen.getByRole('searchbox', { name: 'Ara' });
const statusSelect = () => screen.getByRole('combobox', { name: 'Durum' });
const shownNumbers = () => bodyRows().map((r) => within(r).getByRole('link').textContent);
const lastAsked = (asked: URLSearchParams[]) => Object.fromEntries(asked.at(-1)!);

/** Serves `rows` as the real server does, but first awaits `hold(query)` (a test holds or fails it). */
function heldResponse(
  rows: AssignedRequestSummary[],
  hold: (query: URLSearchParams) => Promise<void> | 'fail' | undefined,
) {
  return http.get(assignedToMeUrl, async ({ request }) => {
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
      hasAnyAssigned: rows.length > 0,
    });
  });
}

describe('AssignedToMePage status filter and search (spec 0013)', () => {
  it('AC-1: opens with "Tümü" and an empty search; the statuses are "Tümü" and the 5 of an assigned request', async () => {
    const asked: URLSearchParams[] = [];
    server.use(assignedToMeResponse(() => mixed, asked));
    renderApp('/bana-atananlar', { user: staff });

    await screen.findByRole('table', { name: 'Bana Atanan İşler' });
    expect(statusSelect()).toHaveValue('');
    expect(searchBox()).toHaveValue('');
    expect(shownNumbers()).toHaveLength(6);
    expect(lastAsked(asked)).toEqual({ page: '1' });
    expect(
      within(statusSelect())
        .getAllByRole('option')
        .map((o) => o.textContent),
    ).toEqual(['Tümü', 'Atandı', 'İşlemde', 'Ek Bilgi Bekleniyor', 'Tamamlandı', 'Kapatıldı']);
  });

  it('AC-1: choosing a status lists only that status at once, from page 1', async () => {
    const asked: URLSearchParams[] = [];
    server.use(assignedToMeResponse(() => mixed, asked));
    const { user, router } = renderApp('/bana-atananlar', { user: staff });
    await screen.findByRole('table', { name: 'Bana Atanan İşler' });

    await user.selectOptions(statusSelect(), 'İşlemde');

    expect(await screen.findByText('2 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000005', 'TLP-2026-000002']);
    expect(router.state.location.search).toBe('?durum=inProgress');
    expect(lastAsked(asked)).toEqual({ page: '1', status: 'inProgress' });
  });

  it('AC-2 / AC-3: the search finds by a part of the number or the title, is sent trimmed, and takes at most 100 characters', async () => {
    const asked: URLSearchParams[] = [];
    server.use(assignedToMeResponse(() => mixed, asked));
    const { user } = renderApp('/bana-atananlar', { user: staff });
    await screen.findByRole('table', { name: 'Bana Atanan İşler' });
    expect(searchBox()).toHaveAttribute('maxLength', '100');

    await user.type(searchBox(), '000005{Enter}');
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000005']);

    await user.clear(searchBox());
    await user.type(searchBox(), '  istanbul  {Enter}');
    await waitFor(() => expect(shownNumbers()).toEqual(['TLP-2026-000003']));
    expect(lastAsked(asked)).toEqual({ page: '1', search: 'istanbul' });

    await user.clear(searchBox());
    await user.type(searchBox(), '   {Enter}');
    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1' });
  });

  it('AC-5: the search applies by itself shortly after typing stops, and the count is announced', async () => {
    const asked: URLSearchParams[] = [];
    server.use(assignedToMeResponse(() => mixed, asked));
    const { user, router } = renderApp('/bana-atananlar', { user: staff });
    await screen.findByRole('table', { name: 'Bana Atanan İşler' });

    await user.type(searchBox(), 'ışık');

    // not yet: it waits for the typing to stop
    expect(router.state.location.search).toBe('');
    expect(asked.every((q) => !q.has('search'))).toBe(true);

    const count = await screen.findByText('1 talep bulundu');
    expect(count).toHaveAttribute('role', 'status');
    expect(count).toHaveAttribute('aria-live', 'polite');
    expect(router.state.location.search).toBe(`?ara=${encodeURIComponent('ışık')}`);
    expect(shownNumbers()).toEqual(['TLP-2026-000004']);
    expect(asked.filter((q) => q.has('search'))).toHaveLength(1);
  });

  it('AC-5: the count is of every page, also on page 2; a status or search change goes back to page 1', async () => {
    const rows = assignedSummaries(25);
    server.use(assignedToMeResponse(() => rows));
    const { user } = renderApp('/bana-atananlar', { user: staff });
    await screen.findByText('25 talep bulundu');
    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await screen.findByText('Sayfa 2 / 2');
    expect(screen.getByText('25 talep bulundu')).toBeInTheDocument();

    await user.type(searchBox(), 'Atanan{Enter}');
    expect(await screen.findByText('Sayfa 1 / 2')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await screen.findByText('Sayfa 2 / 2');
    await user.selectOptions(statusSelect(), 'Atandı');
    expect(await screen.findByText('Sayfa 1 / 2')).toBeInTheDocument();
  });

  it('AC-5: an earlier search that answers late never replaces the latest result', async () => {
    let release!: () => void;
    const late = new Promise<void>((resolve) => (release = resolve));
    let lateAnswered = false;
    server.use(
      heldResponse(assignedSummaries(3), (query) =>
        query.get('search') === 'talep 1' ? late.then(() => void (lateAnswered = true)) : undefined,
      ),
    );
    const { user } = renderApp('/bana-atananlar', { user: staff });
    await screen.findByRole('table', { name: 'Bana Atanan İşler' });

    await user.type(searchBox(), 'talep 1{Enter}');
    await user.clear(searchBox());
    await user.type(searchBox(), 'talep 2{Enter}');
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000002']);

    release();
    await waitFor(() => expect(lateAnswered).toBe(true));
    await act(() => new Promise((resolve) => setTimeout(resolve, 50)));

    expect(shownNumbers()).toEqual(['TLP-2026-000002']);
    expect(searchBox()).toHaveValue('talep 2');
  });

  it('AC-4: the filtered list pages 20 at a time, and a filtered list that shrinks shows its last page with rows', async () => {
    let rows = [
      ...assignedSummaries(21).map((r) => ({ ...r, status: 'inProgress' as const })),
      ...mixed.slice(0, 1),
    ];
    server.use(assignedToMeResponse(() => rows));
    const { user, queryClient } = renderApp('/bana-atananlar?durum=inProgress', { user: staff });
    await screen.findByText('21 talep bulundu');
    expect(bodyRows()).toHaveLength(20);

    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await screen.findByText('Sayfa 2 / 2');
    expect(bodyRows()).toHaveLength(1);

    rows = rows.slice(1);
    await act(() => queryClient.invalidateQueries());

    await screen.findByText('20 talep bulundu');
    expect(bodyRows()).toHaveLength(20);
    expect(screen.queryByText(/Sayfa 2 \/ 1/)).not.toBeInTheDocument();
  });

  it('AC-6: the status and search are in the address, the page number is not; the address opened on its own brings them', async () => {
    const asked: URLSearchParams[] = [];
    server.use(assignedToMeResponse(() => mixed, asked));
    renderApp(`/bana-atananlar?durum=completed&ara=${encodeURIComponent('IŞIK')}`, { user: staff });

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(statusSelect()).toHaveValue('completed');
    expect(searchBox()).toHaveValue('IŞIK');
    expect(shownNumbers()).toEqual(['TLP-2026-000004']);
    expect(asked.map((q) => Object.fromEntries(q))).toEqual([
      { page: '1', status: 'completed', search: 'IŞIK' },
    ]);
  });

  it('AC-6: a status the list does not offer or an unknown one opens with "Tümü", a 101-character search with its first 100', async () => {
    for (const status of ['pendingApproval', 'Completed']) {
      const asked: URLSearchParams[] = [];
      server.use(assignedToMeResponse(() => mixed, asked));
      const { unmount } = renderApp(
        `/bana-atananlar?durum=${status}&ara=${encodeURIComponent('ğ'.repeat(101))}`,
        { user: staff },
      );

      expect(await screen.findByText('Aramanızla eşleşen talep yok')).toBeInTheDocument();
      expect(screen.queryByRole('alert')).not.toBeInTheDocument();
      expect(statusSelect()).toHaveValue('');
      expect(searchBox()).toHaveValue('ğ'.repeat(100));
      expect(lastAsked(asked)).toEqual({ page: '1', search: 'ğ'.repeat(100) });
      unmount();
    }
  });

  it('AC-6 (G2): back from the detail, the list is read again; a request started there leaves the "Atandı" list', async () => {
    const rows = [row(2, 'Monitör titriyor'), row(1, 'Fare çalışmıyor')];
    let detail: RequestDetail = requestDetail({
      number: 'TLP-2026-000002',
      status: 'assigned',
      assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
      canStartWork: true,
    });
    server.use(
      assignedToMeResponse(() => rows),
      http.get(requestUrl, () => HttpResponse.json(detail)),
      http.post(changeStatusUrl, () => {
        rows[0] = { ...rows[0]!, status: 'inProgress' };
        detail = {
          ...detail,
          status: 'inProgress',
          version: detail.version + 1,
          canStartWork: false,
          canComplete: true,
        };
        return HttpResponse.json(detail);
      }),
    );
    const { user, router } = renderApp('/bana-atananlar', { user: staff });
    await screen.findByRole('table', { name: 'Bana Atanan İşler' });
    await user.selectOptions(statusSelect(), 'Atandı');
    await screen.findByText('2 talep bulundu');
    await user.click(screen.getByRole('link', { name: 'TLP-2026-000002' }));
    await user.click(
      await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
        name: 'İşleme al',
      }),
    );
    await screen.findByText('Talep işleme alındı');

    await act(() => router.navigate(-1));

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000001']);
    expect(statusSelect()).toHaveValue('assigned');
    expect(router.state.location.search).toBe('?durum=assigned');
  });

  it('AC-7: without a match it says so, and "Filtreleri temizle" brings back the whole list', async () => {
    server.use(assignedToMeResponse(() => mixed));
    const { user, router } = renderApp(
      `/bana-atananlar?durum=closed&ara=${encodeURIComponent('yazıcı')}`,
      { user: staff },
    );

    expect(await screen.findByText('Aramanızla eşleşen talep yok')).toBeInTheDocument();
    expect(screen.getByText('0 talep bulundu')).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Filtreleri temizle' }));

    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(statusSelect()).toHaveValue('');
    expect(searchBox()).toHaveValue('');
    expect(router.state.location.search).toBe('');
    expect(table()).toHaveFocus();
  });

  it('AC-7: a user with nothing assigned sees "Size atanmış talep yok", even with filters', async () => {
    server.use(assignedToMeResponse(() => []));
    renderApp(`/bana-atananlar?durum=completed&ara=${encodeURIComponent('yazıcı')}`, {
      user: userWith(['ItUnitManager'], 'Mert Yönetici'),
    });

    expect(await screen.findByText('Size atanmış talep yok')).toBeInTheDocument();
    expect(screen.queryByText('Aramanızla eşleşen talep yok')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Filtreleri temizle' })).not.toBeInTheDocument();
  });

  it('AC-10: while a filter loads, the previous list stays on screen and the result line says it is loading', async () => {
    let release!: () => void;
    const held = new Promise<void>((resolve) => (release = resolve));
    server.use(heldResponse(mixed, (query) => (query.has('status') ? held : undefined)));
    const { user } = renderApp('/bana-atananlar', { user: staff });
    await screen.findByText('6 talep bulundu');

    await user.selectOptions(statusSelect(), 'Tamamlandı');

    expect(await screen.findByText('Atanan işler yükleniyor')).toBeVisible();
    expect(table()).toHaveAttribute('aria-busy', 'true');
    expect(shownNumbers()).toHaveLength(6);

    release();

    expect(await screen.findByText('2 talep bulundu')).toBeInTheDocument();
    expect(table()).toHaveAttribute('aria-busy', 'false');
  });

  it('AC-10: a filter that fails shows the Turkish error, and retry loads with the same status and search', async () => {
    const asked: URLSearchParams[] = [];
    server.use(heldResponse(mixed, (query) => (query.has('status') ? 'fail' : undefined)));
    const { user } = renderApp('/bana-atananlar', { user: staff });
    await screen.findByText('6 talep bulundu');

    await user.selectOptions(statusSelect(), 'Tamamlandı');
    await user.type(searchBox(), 'ışık{Enter}');
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Atanan işler alınamadı. Sunucuya şu anda ulaşılamıyor.');

    server.use(assignedToMeResponse(() => mixed, asked));
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1', status: 'completed', search: 'ışık' });
  });

  it('AC-10: the search and the status have visible labels; search, filter, "Filtreleri temizle" and the list work by keyboard alone', async () => {
    server.use(assignedToMeResponse(() => mixed));
    const { user, router } = renderApp('/bana-atananlar', { user: staff });
    await screen.findByRole('table', { name: 'Bana Atanan İşler' });

    expect(screen.getByText('Ara', { selector: 'label' })).toBeVisible();
    expect(screen.getByText('Durum', { selector: 'label' })).toBeVisible();

    searchBox().focus();
    await user.keyboard('bulunmayan{Enter}');
    await user.tab();
    expect(statusSelect()).toHaveFocus();

    const clear = await screen.findByRole('button', { name: 'Filtreleri temizle' });
    await user.tab();
    expect(clear).toHaveFocus();
    await user.keyboard('{Enter}');

    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(table()).toHaveFocus();
    await user.tab();
    expect(screen.getByRole('link', { name: 'TLP-2026-000006' })).toHaveFocus();
    await user.keyboard('{Enter}');
    expect(router.state.location.pathname).toBe('/talepler/TLP-2026-000006');
  });
});

describe('spec 0030 (B-23)', () => {
  it("CB-2 (spec 0030): a keyboard page change shows the list's top below the header", async () => {
    server.use(assignedToMeResponse(() => assignedSummaries(21)));
    const { user } = renderApp('/bana-atananlar', { user: staff });
    const list = await screen.findByRole('table', { name: 'Bana Atanan İşler' });
    const scrolled = hiddenListTop(list);

    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByText('Sayfa 2 / 2')).toBeInTheDocument();
    expect(scrolled).toHaveBeenCalledExactlyOnceWith({ block: 'start' });
    expect(list).toHaveFocus();
  });
});
