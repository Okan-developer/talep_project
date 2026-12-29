import { act, screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { RequestDetail, UnitAssigneeChoice, UnitRequestSummary } from '@/shared/api/client';
import { renderApp } from '@/test/renderApp';
import { hiddenListTop } from '@/test/scroll';
import {
  assignableStaffUrl,
  assignmentUrl,
  forwardedRequestsResponse,
  requestDetail,
  requestUrl,
  server,
  unitRequestsResponse,
  unitPageBody,
  unitRequestsUrl,
  unitSummaries,
  userWith,
} from '@/test/server';

const manager = userWith(['ItUnitManager'], 'Mert Yönetici');
const table = () => screen.getByRole('table', { name: 'Birim Talepleri' });
const bodyRows = () => within(table()).getAllByRole('row').slice(1);

describe('UnitRequestsPage (spec 0010)', () => {
  it('AC-1: lists the unit’s requests with their columns, newest first; an unassigned one shows "—"', async () => {
    const rows = unitSummaries(2);
    rows[0] = { ...rows[0]!, status: 'assigned', assigneeName: 'Ayşe Yılmaz', priority: 'high' };
    server.use(unitRequestsResponse(() => rows));
    renderApp('/birim-talepleri', { user: manager });

    await screen.findByRole('table', { name: 'Birim Talepleri' });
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
      'Atanan',
      'Oluşturma tarihi',
    ]);
    const cells = (row: HTMLElement) =>
      within(row)
        .getAllByRole('cell')
        .map((c) => c.textContent);
    expect(cells(bodyRows()[0]!)).toEqual([
      'TLP-2026-000002',
      'Birim talebi 2',
      'Hata Bildirimi',
      'Rana Talep',
      'Yüksek',
      'Atandı',
      'Ayşe Yılmaz',
      '30.11.2026 11:02',
    ]);
    expect(cells(bodyRows()[1]!)[6]).toBe('—');
    expect(screen.getByText('BT Yazılım')).toBeInTheDocument();
    expect(screen.getByText('2 talep bulundu')).toBeInTheDocument();
    expect(within(bodyRows()[0]!).getByRole('link', { name: 'TLP-2026-000002' })).toHaveAttribute(
      'href',
      '/talepler/TLP-2026-000002',
    );
  });

  it('AC-1: 21 requests make two pages; the second has one, and the focus goes to the list', async () => {
    server.use(unitRequestsResponse(() => unitSummaries(21)));
    const { user } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByRole('table', { name: 'Birim Talepleri' });
    expect(bodyRows()).toHaveLength(20);
    expect(screen.getByText('Sayfa 1 / 2')).toBeInTheDocument();

    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');

    await screen.findByText('Sayfa 2 / 2');
    expect(bodyRows()).toHaveLength(1);
    expect(within(bodyRows()[0]!).getByRole('link')).toHaveTextContent('TLP-2026-000001');
    expect(table()).toHaveFocus();
  });

  it('AC-2: a user who manages no IT unit sees "Yönettiğiniz bir BT birimi yok"', async () => {
    server.use(unitRequestsResponse(() => unitSummaries(3), null));
    renderApp('/birim-talepleri', { user: userWith(['Admin']) });

    expect(await screen.findByText('Yönettiğiniz bir BT birimi yok')).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it('AC-2: a manager of a unit without requests sees "Biriminizde henüz talep yok"', async () => {
    server.use(unitRequestsResponse(() => []));
    renderApp('/birim-talepleri', { user: manager });

    expect(await screen.findByText('Biriminizde henüz talep yok')).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it('AC-10: loading is said in Turkish; an error is Turkish and retry loads the list', async () => {
    let fail = true;
    server.use(
      http.get(unitRequestsUrl, () => (fail ? new HttpResponse(null, { status: 503 }) : undefined)),
      unitRequestsResponse(() => unitSummaries(1)),
    );
    const { user } = renderApp('/birim-talepleri', { user: manager });

    expect(screen.getByRole('status', { name: 'Birim talepleri yükleniyor' })).toBeInTheDocument();
    expect(
      await screen.findByText('Birim talepleri alınamadı. Sunucuya şu anda ulaşılamıyor.'),
    ).toBeInTheDocument();

    fail = false;
    await user.click(screen.getByRole('button', { name: 'Tekrar dene' }));
    expect(await screen.findByRole('table', { name: 'Birim Talepleri' })).toBeInTheDocument();
  });

  it('AC-9: a list that shrinks under the open page shows its last page with rows, never "Sayfa 2 / 1"', async () => {
    let rows = unitSummaries(21);
    server.use(unitRequestsResponse(() => rows));
    const { user, queryClient } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByRole('table', { name: 'Birim Talepleri' });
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

/** A unit request of `status`, numbered `n`, with `title`. */
function row(
  n: number,
  title: string,
  status: UnitRequestSummary['status'] = 'forwardedToUnit',
): UnitRequestSummary {
  return { ...unitSummaries(n)[0]!, title, status };
}

/** Unit requests of several statuses and Turkish titles, newest first. */
const mixed: UnitRequestSummary[] = [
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

/**
 * Serves `rows` as the real server does, but first awaits `hold(query)` (a test holds or fails it). Spec 0017:
 * answers with the assignee `choices`. Records each query it was asked in `asked`.
 */
function heldResponse(
  rows: UnitRequestSummary[],
  hold: (query: URLSearchParams) => Promise<void> | 'fail' | undefined,
  choices: () => UnitAssigneeChoice[] = () => [],
  asked: URLSearchParams[] = [],
) {
  return http.get(unitRequestsUrl, async ({ request }) => {
    const query = new URL(request.url).searchParams;
    asked.push(query);
    const held = hold(query);
    if (held === 'fail') return HttpResponse.error();
    if (held) await held;
    return HttpResponse.json(unitPageBody(rows, 'software', query, choices()));
  });
}

describe('UnitRequestsPage status filter and search (spec 0016)', () => {
  it('AC-1: opens with "Tümü" and an empty search; the statuses are "Tümü" and the 9 in dictionary order', async () => {
    const asked: URLSearchParams[] = [];
    server.use(unitRequestsResponse(() => mixed, 'software', asked));
    renderApp('/birim-talepleri', { user: manager });

    await screen.findByRole('table', { name: 'Birim Talepleri' });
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
    server.use(unitRequestsResponse(() => mixed, 'software', asked));
    const { user, router } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByRole('table', { name: 'Birim Talepleri' });

    await user.selectOptions(statusSelect(), 'Birime İletildi');

    expect(await screen.findByText('2 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000003', 'TLP-2026-000001']);
    expect(router.state.location.search).toBe('?durum=forwardedToUnit');
    expect(lastAsked(asked)).toEqual({ page: '1', status: 'forwardedToUnit' });
  });

  it('AC-2 / AC-3: the search finds by a part of the number or the title, is sent trimmed, and takes at most 100 characters', async () => {
    const asked: URLSearchParams[] = [];
    server.use(unitRequestsResponse(() => mixed, 'software', asked));
    const { user } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByRole('table', { name: 'Birim Talepleri' });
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
    server.use(unitRequestsResponse(() => mixed, 'software', asked));
    const { user, router } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByRole('table', { name: 'Birim Talepleri' });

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
    const rows = unitSummaries(25);
    server.use(unitRequestsResponse(() => rows));
    const { user } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByText('25 talep bulundu');
    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await screen.findByText('Sayfa 2 / 2');
    expect(screen.getByText('25 talep bulundu')).toBeInTheDocument();

    await user.type(searchBox(), 'Birim{Enter}');
    expect(await screen.findByText('Sayfa 1 / 2')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await screen.findByText('Sayfa 2 / 2');
    await user.selectOptions(statusSelect(), 'Birime İletildi');
    expect(await screen.findByText('Sayfa 1 / 2')).toBeInTheDocument();
  });

  it('AC-5: an earlier search that answers late never replaces the latest result', async () => {
    let release!: () => void;
    const late = new Promise<void>((resolve) => (release = resolve));
    let lateAnswered = false;
    server.use(
      heldResponse(unitSummaries(3), (query) =>
        query.get('search') === 'talebi 1'
          ? late.then(() => void (lateAnswered = true))
          : undefined,
      ),
    );
    const { user } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByRole('table', { name: 'Birim Talepleri' });

    await user.type(searchBox(), 'talebi 1{Enter}');
    await user.clear(searchBox());
    await user.type(searchBox(), 'talebi 2{Enter}');
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000002']);

    release();
    await waitFor(() => expect(lateAnswered).toBe(true));
    await act(() => new Promise((resolve) => setTimeout(resolve, 50)));

    expect(shownNumbers()).toEqual(['TLP-2026-000002']);
    expect(searchBox()).toHaveValue('talebi 2');
  });

  it('AC-4: the filtered list pages 20 at a time, and a filtered list that shrinks shows its last page with rows', async () => {
    let rows = [
      ...unitSummaries(21).map((r) => ({ ...r, status: 'inProgress' as const })),
      ...mixed.slice(0, 1),
    ];
    server.use(unitRequestsResponse(() => rows));
    const { user, queryClient } = renderApp('/birim-talepleri?durum=inProgress', { user: manager });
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
    server.use(unitRequestsResponse(() => mixed, 'software', asked));
    renderApp(`/birim-talepleri?durum=completed&ara=${encodeURIComponent('IŞIK')}`, {
      user: manager,
    });

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(statusSelect()).toHaveValue('completed');
    expect(searchBox()).toHaveValue('IŞIK');
    expect(shownNumbers()).toEqual(['TLP-2026-000004']);
    expect(asked.map((q) => Object.fromEntries(q))).toEqual([
      { page: '1', status: 'completed', search: 'IŞIK' },
    ]);
  });

  it('AC-6: an unknown status opens with "Tümü", a 101-character search with its first 100, without an error', async () => {
    for (const status of ['unknown', 'Completed']) {
      const asked: URLSearchParams[] = [];
      server.use(unitRequestsResponse(() => mixed, 'software', asked));
      const { unmount } = renderApp(
        `/birim-talepleri?durum=${status}&ara=${encodeURIComponent('ğ'.repeat(101))}`,
        { user: manager },
      );

      expect(await screen.findByText('Aramanızla eşleşen talep yok')).toBeInTheDocument();
      expect(screen.queryByRole('alert')).not.toBeInTheDocument();
      expect(statusSelect()).toHaveValue('');
      expect(searchBox()).toHaveValue('ğ'.repeat(100));
      expect(lastAsked(asked)).toEqual({ page: '1', search: 'ğ'.repeat(100) });
      unmount();
    }
  });

  it('AC-6: back from the detail, the list is read again with its status and search; a request assigned there leaves the "Birime İletildi" list', async () => {
    const rows = [
      row(3, 'Yazıcı kağıt sıkıştı'),
      row(2, 'Monitör titriyor'),
      row(1, 'Fare imleci titriyor'),
    ];
    const asked: URLSearchParams[] = [];
    let detail: RequestDetail = requestDetail({
      number: 'TLP-2026-000002',
      status: 'forwardedToUnit',
      canAssign: true,
    });
    server.use(
      unitRequestsResponse(() => rows, 'software', asked),
      http.get(requestUrl, () => HttpResponse.json(detail)),
      http.get(assignableStaffUrl, () =>
        HttpResponse.json([{ id: 'u-ayse', name: 'Ayşe Yılmaz', email: 'ayse@test.local' }]),
      ),
      http.post(assignmentUrl, () => {
        rows[1] = { ...rows[1]!, status: 'assigned', assigneeName: 'Ayşe Yılmaz' };
        detail = {
          ...detail,
          status: 'assigned',
          version: detail.version + 1,
          assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
        };
        return HttpResponse.json(detail);
      }),
    );
    const { user, router } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByRole('table', { name: 'Birim Talepleri' });
    await user.selectOptions(statusSelect(), 'Birime İletildi');
    await screen.findByText('3 talep bulundu');
    await user.type(searchBox(), 'TİTR');
    await screen.findByText('2 talep bulundu');
    expect(shownNumbers()).toEqual(['TLP-2026-000002', 'TLP-2026-000001']);
    await user.click(screen.getByRole('link', { name: 'TLP-2026-000002' }));
    const assignment = await screen.findByRole('region', { name: 'Atama' });
    await user.selectOptions(
      await within(assignment).findByRole('combobox', { name: 'Personel' }),
      'u-ayse',
    );
    await user.click(within(assignment).getByRole('button', { name: 'Ata' }));
    await screen.findByText('Talep atandı');

    await act(() => router.navigate(-1));

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000001']);
    expect(statusSelect()).toHaveValue('forwardedToUnit');
    expect(searchBox()).toHaveValue('TİTR');
    expect(router.state.location.search).toBe(
      `?durum=forwardedToUnit&ara=${encodeURIComponent('TİTR')}`,
    );
    expect(lastAsked(asked)).toEqual({ page: '1', status: 'forwardedToUnit', search: 'TİTR' });
  });

  it('AC-7: without a match it says so with "0 talep bulundu", and "Filtreleri temizle" brings back the whole list', async () => {
    server.use(unitRequestsResponse(() => mixed));
    const { user, router } = renderApp(
      `/birim-talepleri?durum=closed&ara=${encodeURIComponent('yazıcı')}`,
      { user: manager },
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

  it('AC-7: a unit without requests says "Biriminizde henüz talep yok" even with filters, keeps the filter bar, writes no count', async () => {
    server.use(unitRequestsResponse(() => []));
    renderApp(`/birim-talepleri?durum=completed&ara=${encodeURIComponent('yazıcı')}`, {
      user: manager,
    });

    expect(await screen.findByText('Biriminizde henüz talep yok')).toBeInTheDocument();
    expect(screen.queryByText('Aramanızla eşleşen talep yok')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Filtreleri temizle' })).not.toBeInTheDocument();
    expect(screen.queryByText(/talep bulundu/)).not.toBeInTheDocument();
    expect(statusSelect()).toHaveValue('completed');
    expect(searchBox()).toHaveValue('yazıcı');
  });

  it('AC-7: a user who manages no unit sees "Yönettiğiniz bir BT birimi yok" with filters in the address, and no filter bar or count', async () => {
    server.use(unitRequestsResponse(() => mixed, null));
    renderApp(`/birim-talepleri?durum=completed&ara=${encodeURIComponent('yazıcı')}`, {
      user: userWith(['Admin']),
    });

    expect(await screen.findByText('Yönettiğiniz bir BT birimi yok')).toBeInTheDocument();
    expect(screen.queryByRole('searchbox')).not.toBeInTheDocument();
    expect(screen.queryByRole('combobox', { name: 'Durum' })).not.toBeInTheDocument();
    expect(screen.queryByText(/talep bulundu/)).not.toBeInTheDocument();
  });

  it('AC-10: while a filter loads, the previous list stays on screen and the result line says it is loading', async () => {
    let release!: () => void;
    const held = new Promise<void>((resolve) => (release = resolve));
    server.use(heldResponse(mixed, (query) => (query.has('status') ? held : undefined)));
    const { user } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByText('6 talep bulundu');

    await user.selectOptions(statusSelect(), 'Tamamlandı');

    expect(await screen.findByText('Birim talepleri yükleniyor')).toBeVisible();
    expect(table()).toHaveAttribute('aria-busy', 'true');
    expect(shownNumbers()).toHaveLength(6);

    release();

    expect(await screen.findByText('2 talep bulundu')).toBeInTheDocument();
    expect(table()).toHaveAttribute('aria-busy', 'false');
  });

  it('AC-10: a filter that fails shows the Turkish error with the filter bar kept, and retry loads with the same status and search', async () => {
    const asked: URLSearchParams[] = [];
    server.use(heldResponse(mixed, (query) => (query.has('status') ? 'fail' : undefined)));
    const { user } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByText('6 talep bulundu');

    await user.selectOptions(statusSelect(), 'Tamamlandı');
    await user.type(searchBox(), 'ışık{Enter}');
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Birim talepleri alınamadı. Sunucuya şu anda ulaşılamıyor.');
    expect(statusSelect()).toHaveValue('completed');

    server.use(unitRequestsResponse(() => mixed, 'software', asked));
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1', status: 'completed', search: 'ışık' });
  });

  it('AC-10: the search and the status have visible labels; search, filter, "Filtreleri temizle" and the list work by keyboard alone', async () => {
    server.use(unitRequestsResponse(() => mixed));
    const { user, router } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByRole('table', { name: 'Birim Talepleri' });

    expect(screen.getByText('Ara', { selector: 'label' })).toBeVisible();
    expect(screen.getByText('Durum', { selector: 'label' })).toBeVisible();

    searchBox().focus();
    await user.keyboard('bulunmayan{Enter}');
    await user.tab();
    expect(statusSelect()).toHaveFocus();
    await user.tab();
    expect(screen.getByRole('combobox', { name: 'Atanan' })).toHaveFocus(); // spec 0017: the third field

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

describe('UnitRequestsPage assignee filter (spec 0017)', () => {
  const AYSE_TWIN = '019aa000-0000-7000-8000-0000000000a1';
  const AYSE = '019aa000-0000-7000-8000-0000000000a2';
  const BORA = '019aa000-0000-7000-8000-0000000000b1';
  const CAGLA = '019aa000-0000-7000-8000-0000000000c1';
  const PINAR = '019aa000-0000-7000-8000-0000000000d1';
  const STRANGER = '019aa000-0000-7000-8000-0000000000e1'; // well formed, not a choice

  const choice = (id: string, fullName: string, email: string, canAssign = true) => ({
    id,
    fullName,
    email,
    canAssign,
  });
  const staff: UnitAssigneeChoice[] = [
    choice(AYSE_TWIN, 'Ayşe Yılmaz', 'aaa.ayse@test.local'),
    choice(AYSE, 'Ayşe Yılmaz', 'ayse@test.local'),
    choice(BORA, 'Bora Kaya', 'bora@test.local'),
    choice(CAGLA, 'Çağla Er', 'cagla@test.local'),
    choice(PINAR, 'Pınar Pasif', 'pinar@test.local', false),
  ];

  /** A unit request numbered `n`, assigned to `assigneeName` (or nobody), in `status`. */
  const assigned = (
    n: number,
    title: string,
    assigneeName: string | null,
    status: UnitRequestSummary['status'] = assigneeName ? 'assigned' : 'forwardedToUnit',
  ): UnitRequestSummary => ({ ...row(n, title, status), assigneeName });

  const work = [
    assigned(6, 'Yazıcı kağıt sıkıştı', 'Bora Kaya'),
    assigned(5, 'Monitör titriyor', null),
    assigned(4, 'Fare imleci titriyor', 'Bora Kaya', 'inProgress'),
    assigned(3, 'Klavye tuşu basmıyor', 'Pınar Pasif'),
    assigned(2, 'Sunucu yavaş', null, 'completed'),
    assigned(1, 'Ekran titriyor', 'Çağla Er'),
  ];

  const assigneeSelect = () => screen.getByRole('combobox', { name: 'Atanan' });
  const optionTexts = () =>
    within(assigneeSelect())
      .getAllByRole('option')
      .map((o) => o.textContent);

  it('AC-1: opens with "Tümü"; the choices are "Tümü", "Atanmamış" and the people in the server’s order, the e-mail only for the same name', async () => {
    const asked: URLSearchParams[] = [];
    server.use(
      unitRequestsResponse(
        () => work,
        'software',
        asked,
        () => staff,
      ),
    );
    renderApp('/birim-talepleri', { user: manager });

    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(screen.getByText('Atanan', { selector: 'label' })).toBeVisible();
    expect(assigneeSelect()).toHaveValue('');
    expect(optionTexts()).toEqual([
      'Tümü',
      'Atanmamış',
      'Ayşe Yılmaz (aaa.ayse@test.local)',
      'Ayşe Yılmaz (ayse@test.local)',
      'Bora Kaya',
      'Çağla Er',
      'Pınar Pasif (artık atanamaz)',
    ]);
    expect(asked.map((q) => Object.fromEntries(q))).toEqual([{ page: '1' }]);
  });

  it('AC-2: a person lists only their requests at once, from page 1; "Atanmamış" lists those with nobody, in any status', async () => {
    const rows = [
      ...Array.from({ length: 22 }, (_, i) => assigned(30 - i, `Bekleyen ${30 - i}`, null)),
      assigned(2, 'Yazıcı kağıt sıkıştı', 'Bora Kaya'),
      assigned(1, 'Sunucu yavaş', 'Bora Kaya', 'completed'),
    ];
    const asked: URLSearchParams[] = [];
    server.use(
      unitRequestsResponse(
        () => rows,
        'software',
        asked,
        () => staff,
      ),
    );
    const { user, router } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByText('24 talep bulundu');
    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await screen.findByText('Sayfa 2 / 2');

    await user.selectOptions(assigneeSelect(), 'Bora Kaya');

    expect(await screen.findByText('2 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000002', 'TLP-2026-000001']);
    expect(lastAsked(asked)).toEqual({ page: '1', assignee: BORA });
    expect(router.state.location.search).toBe(`?atanan=${BORA}`);
    expect(screen.queryByText(/Sayfa 2/)).not.toBeInTheDocument();

    await user.selectOptions(assigneeSelect(), 'Atanmamış');

    expect(await screen.findByText('22 talep bulundu')).toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1', assignee: 'unassigned' });
    expect(router.state.location.search).toBe('?atanan=unassigned');
  });

  it('AC-2: on page 2, choosing a person who has a page 2 of their own lists their page 1', async () => {
    // VERIFY 0017 round 1, F-1: with more than 20 of the person's requests, only the page reset itself brings page 1
    const rows = Array.from({ length: 44 }, (_, i) =>
      assigned(44 - i, `Talep ${44 - i}`, i % 2 === 0 ? 'Bora Kaya' : null),
    );
    const asked: URLSearchParams[] = [];
    server.use(
      unitRequestsResponse(
        () => rows,
        'software',
        asked,
        () => staff,
      ),
    );
    const { user, router } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByText('44 talep bulundu');
    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await screen.findByText('Sayfa 2 / 3');

    await user.selectOptions(assigneeSelect(), 'Bora Kaya');

    expect(await screen.findByText('22 talep bulundu')).toBeInTheDocument();
    expect(screen.getByText('Sayfa 1 / 2')).toBeInTheDocument();
    expect(shownNumbers()[0]).toBe('TLP-2026-000044');
    expect(lastAsked(asked)).toEqual({ page: '1', assignee: BORA });
    expect(router.state.location.search).toBe(`?atanan=${BORA}`);
  });

  it('AC-3: a person who can no longer be assigned lists their requests; back from the detail where their last one went to someone else, the choice is "Tümü" without an error', async () => {
    const rows = [...work];
    let choices = staff;
    const asked: URLSearchParams[] = [];
    let detail: RequestDetail = requestDetail({
      number: 'TLP-2026-000003',
      status: 'assigned',
      canAssign: true,
      assignee: { id: PINAR, name: 'Pınar Pasif' },
    });
    server.use(
      unitRequestsResponse(
        () => rows,
        'software',
        asked,
        () => choices,
      ),
      http.get(requestUrl, () => HttpResponse.json(detail)),
      http.get(assignableStaffUrl, () =>
        HttpResponse.json([{ id: BORA, name: 'Bora Kaya', email: 'bora@test.local' }]),
      ),
      http.post(assignmentUrl, () => {
        rows[3] = { ...rows[3]!, assigneeName: 'Bora Kaya' };
        choices = staff.filter((c) => c.id !== PINAR);
        detail = {
          ...detail,
          version: detail.version + 1,
          assignee: { id: BORA, name: 'Bora Kaya' },
        };
        return HttpResponse.json(detail);
      }),
    );
    const { user, router } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByText('6 talep bulundu');

    await user.selectOptions(assigneeSelect(), 'Pınar Pasif (artık atanamaz)');
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000003']);

    await user.click(screen.getByRole('link', { name: 'TLP-2026-000003' }));
    const assignment = await screen.findByRole('region', { name: 'Atama' });
    await user.selectOptions(
      await within(assignment).findByRole('combobox', { name: 'Personel' }),
      BORA,
    );
    await user.click(within(assignment).getByRole('button', { name: 'Yeniden ata' }));
    await screen.findByText('Talep atandı');

    await act(() => router.navigate(-1));

    // the person's list is read again and has dropped them; "Tümü" is then shown at once from the cache and read
    // again with the current choices
    await waitFor(() =>
      expect(asked.slice(-2).map((q) => Object.fromEntries(q))).toEqual([
        { page: '1', assignee: PINAR },
        { page: '1' },
      ]),
    );
    await waitFor(() => expect(optionTexts()).not.toContain('Pınar Pasif (artık atanamaz)'));
    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toHaveLength(6);
    expect(assigneeSelect()).toHaveValue('');
    expect(router.state.location.search).toBe('');
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('AC-5: back from the detail, the list is read again with the same assignee, status and search; a request assigned to someone else there leaves the person’s list', async () => {
    // review 0017 round 1, M-2
    const rows = [
      assigned(4, 'Yazıcı kağıt sıkıştı', 'Bora Kaya'),
      assigned(3, 'Monitör titriyor', 'Bora Kaya'),
      assigned(2, 'Fare imleci titriyor', 'Bora Kaya'),
      assigned(1, 'Ekran titriyor', 'Çağla Er'),
    ];
    const asked: URLSearchParams[] = [];
    let detail: RequestDetail = requestDetail({
      number: 'TLP-2026-000002',
      status: 'assigned',
      canAssign: true,
      assignee: { id: BORA, name: 'Bora Kaya' },
    });
    server.use(
      unitRequestsResponse(
        () => rows,
        'software',
        asked,
        () => staff,
      ),
      http.get(requestUrl, () => HttpResponse.json(detail)),
      http.get(assignableStaffUrl, () =>
        HttpResponse.json([{ id: CAGLA, name: 'Çağla Er', email: 'cagla@test.local' }]),
      ),
      http.post(assignmentUrl, () => {
        rows[2] = { ...rows[2]!, assigneeName: 'Çağla Er' };
        detail = {
          ...detail,
          version: detail.version + 1,
          assignee: { id: CAGLA, name: 'Çağla Er' },
        };
        return HttpResponse.json(detail);
      }),
    );
    const { user, router } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByText('4 talep bulundu');
    await user.selectOptions(assigneeSelect(), 'Bora Kaya');
    await screen.findByText('3 talep bulundu');
    await user.selectOptions(statusSelect(), 'assigned');
    await user.type(searchBox(), 'TİTR');
    await screen.findByText('2 talep bulundu');
    expect(shownNumbers()).toEqual(['TLP-2026-000003', 'TLP-2026-000002']);

    await user.click(screen.getByRole('link', { name: 'TLP-2026-000002' }));
    const assignment = await screen.findByRole('region', { name: 'Atama' });
    await user.selectOptions(
      await within(assignment).findByRole('combobox', { name: 'Personel' }),
      CAGLA,
    );
    await user.click(within(assignment).getByRole('button', { name: 'Yeniden ata' }));
    await screen.findByText('Talep atandı');

    await act(() => router.navigate(-1));

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000003']);
    expect(assigneeSelect()).toHaveValue(BORA);
    expect(statusSelect()).toHaveValue('assigned');
    expect(searchBox()).toHaveValue('TİTR');
    expect(Object.fromEntries(new URLSearchParams(router.state.location.search))).toEqual({
      atanan: BORA,
      durum: 'assigned',
      ara: 'TİTR',
    });
    expect(lastAsked(asked)).toEqual({
      page: '1',
      status: 'assigned',
      search: 'TİTR',
      assignee: BORA,
    });
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('AC-4: the assignee, the status and the search apply together; without a match, "Filtreleri temizle" clears all three', async () => {
    const asked: URLSearchParams[] = [];
    server.use(
      unitRequestsResponse(
        () => work,
        'software',
        asked,
        () => staff,
      ),
    );
    const { user, router } = renderApp('/birim-talepleri', { user: manager });
    await screen.findByText('6 talep bulundu');

    await user.selectOptions(assigneeSelect(), 'Bora Kaya');
    await screen.findByText('2 talep bulundu');
    await user.selectOptions(statusSelect(), 'İşlemde');
    await screen.findByText('1 talep bulundu');
    await user.type(searchBox(), 'fare{Enter}');

    await waitFor(() =>
      expect(lastAsked(asked)).toEqual({
        page: '1',
        status: 'inProgress',
        search: 'fare',
        assignee: BORA,
      }),
    );
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000004']);

    await user.selectOptions(assigneeSelect(), 'Çağla Er');

    expect(await screen.findByText('Aramanızla eşleşen talep yok')).toBeInTheDocument();
    expect(screen.getByText('0 talep bulundu')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Filtreleri temizle' }));

    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(assigneeSelect()).toHaveValue('');
    expect(statusSelect()).toHaveValue('');
    expect(searchBox()).toHaveValue('');
    expect(router.state.location.search).toBe('');
    expect(lastAsked(asked)).toEqual({ page: '1' });
  });

  it('AC-5: the assignee is in the address; the address opened on its own brings it, in any letter case', async () => {
    const asked: URLSearchParams[] = [];
    server.use(
      unitRequestsResponse(
        () => work,
        'software',
        asked,
        () => staff,
      ),
    );
    renderApp(`/birim-talepleri?atanan=${BORA.toUpperCase()}&durum=assigned`, { user: manager });

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(assigneeSelect()).toHaveValue(BORA);
    expect(statusSelect()).toHaveValue('assigned');
    expect(shownNumbers()).toEqual(['TLP-2026-000006']);
    expect(asked.map((q) => Object.fromEntries(q))).toEqual([
      { page: '1', status: 'assigned', assignee: BORA },
    ]);
  });

  it('AC-5: a malformed assignee in the address is "Tümü" without an error, and is never sent', async () => {
    for (const value of ['bozuk', 'Unassigned', `${BORA}x`, '']) {
      const asked: URLSearchParams[] = [];
      server.use(
        unitRequestsResponse(
          () => work,
          'software',
          asked,
          () => staff,
        ),
      );
      const { unmount } = renderApp(`/birim-talepleri?atanan=${encodeURIComponent(value)}`, {
        user: manager,
      });

      expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
      expect(assigneeSelect()).toHaveValue('');
      expect(screen.queryByRole('alert')).not.toBeInTheDocument();
      expect(asked.map((q) => Object.fromEntries(q))).toEqual([{ page: '1' }]);
      unmount();
    }
  });

  it('AC-5: a well-formed person who is not a choice is "Tümü": the address loses them and the list is read again, loading meanwhile, never empty', async () => {
    let release!: () => void;
    const held = new Promise<void>((resolve) => (release = resolve));
    const asked: URLSearchParams[] = [];
    server.use(
      heldResponse(
        work,
        (query) => (query.has('assignee') ? undefined : held),
        () => staff,
        asked,
      ),
    );
    const { router } = renderApp(`/birim-talepleri?atanan=${STRANGER}&ara=titr`, {
      user: manager,
    });

    await waitFor(() => expect(router.state.location.search).toBe('?ara=titr'));
    // the screen is checked once "Tümü" is asked for and held: the person's empty answer, kept on screen
    // meanwhile, is never shown as "no match" (review 0017 round 1, M-1)
    await waitFor(() => expect(asked).toHaveLength(2));
    await act(() => new Promise((resolve) => setTimeout(resolve, 50)));
    expect(screen.getByRole('status', { name: 'Birim talepleri yükleniyor' })).toBeInTheDocument();
    expect(screen.queryByText('Aramanızla eşleşen talep yok')).not.toBeInTheDocument();
    expect(screen.queryByText('0 talep bulundu')).not.toBeInTheDocument();
    expect(assigneeSelect()).toHaveValue('');

    release();

    expect(await screen.findByText('3 talep bulundu')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(asked.map((q) => Object.fromEntries(q))).toEqual([
      { page: '1', search: 'titr', assignee: STRANGER },
      { page: '1', search: 'titr' },
    ]);
  });

  it('AC-5 / AC-9: when "Tümü" fails while a person who is not a choice drops, the Turkish error and retry show, never an endless loading', async () => {
    // review 0017 round 2, L-1
    let fail = true;
    const asked: URLSearchParams[] = [];
    server.use(
      heldResponse(
        work,
        (query) => (query.has('assignee') || !fail ? undefined : 'fail'),
        () => staff,
        asked,
      ),
    );
    const { user, router } = renderApp(`/birim-talepleri?atanan=${STRANGER}`, { user: manager });

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Birim talepleri alınamadı. Sunucuya şu anda ulaşılamıyor.');
    expect(
      screen.queryByRole('status', { name: 'Birim talepleri yükleniyor' }),
    ).not.toBeInTheDocument();
    expect(router.state.location.search).toBe('');
    expect(assigneeSelect()).toHaveValue('');

    fail = false;
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));

    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(asked.map((q) => Object.fromEntries(q))).toEqual([
      { page: '1', assignee: STRANGER },
      { page: '1' },
      { page: '1' },
    ]);
  });

  it('AC-5: a person who is a choice again is kept when chosen, even though an older answer kept from before said they were not', async () => {
    // review 0017 round 1, L-1: only a fresh answer decides that a person is not a choice
    let choices = staff.filter((c) => c.id !== BORA);
    const asked: URLSearchParams[] = [];
    server.use(
      unitRequestsResponse(
        () => work,
        'software',
        asked,
        () => choices,
      ),
    );
    const { user, router } = renderApp(`/birim-talepleri?atanan=${BORA}`, { user: manager });
    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    expect(router.state.location.search).toBe('');

    choices = staff;
    await user.selectOptions(statusSelect(), 'assigned');
    await waitFor(() => expect(optionTexts()).toContain('Bora Kaya'));
    await user.selectOptions(statusSelect(), '');
    expect(await screen.findByText('6 talep bulundu')).toBeInTheDocument();
    await waitFor(() => expect(optionTexts()).toContain('Bora Kaya'));

    await user.selectOptions(assigneeSelect(), 'Bora Kaya');

    expect(await screen.findByText('2 talep bulundu')).toBeInTheDocument();
    await waitFor(() => expect(lastAsked(asked)).toEqual({ page: '1', assignee: BORA }));
    expect(router.state.location.search).toBe(`?atanan=${BORA}`);
    expect(assigneeSelect()).toHaveValue(BORA);
    expect(shownNumbers()).toEqual(['TLP-2026-000006', 'TLP-2026-000004']);
  });

  it('AC-6: a unit without requests or staff offers "Tümü" and "Atanmamış", and says "Biriminizde henüz talep yok" whatever is chosen', async () => {
    const asked: URLSearchParams[] = [];
    server.use(unitRequestsResponse(() => [], 'software', asked));
    const { user } = renderApp('/birim-talepleri', { user: manager });
    expect(await screen.findByText('Biriminizde henüz talep yok')).toBeInTheDocument();
    expect(optionTexts()).toEqual(['Tümü', 'Atanmamış']);

    await user.selectOptions(assigneeSelect(), 'Atanmamış');

    await waitFor(() => expect(lastAsked(asked)).toEqual({ page: '1', assignee: 'unassigned' }));
    expect(screen.getByText('Biriminizde henüz talep yok')).toBeInTheDocument();
    expect(screen.queryByText(/talep bulundu/)).not.toBeInTheDocument();
  });

  it('AC-6: a unit without active staff offers only the people who can no longer be assigned', async () => {
    server.use(
      unitRequestsResponse(
        () => work,
        'software',
        [],
        () => staff.filter((c) => !c.canAssign),
      ),
    );
    renderApp('/birim-talepleri', { user: manager });
    await screen.findByText('6 talep bulundu');

    expect(optionTexts()).toEqual(['Tümü', 'Atanmamış', 'Pınar Pasif (artık atanamaz)']);
  });

  it('AC-6: a user who manages no unit sees "Yönettiğiniz bir BT birimi yok" with an assignee in the address, and no assignee choice', async () => {
    server.use(
      unitRequestsResponse(
        () => work,
        null,
        [],
        () => staff,
      ),
    );
    renderApp(`/birim-talepleri?atanan=${BORA}`, { user: userWith(['Admin']) });

    expect(await screen.findByText('Yönettiğiniz bir BT birimi yok')).toBeInTheDocument();
    expect(screen.queryByRole('combobox', { name: 'Atanan' })).not.toBeInTheDocument();
  });

  it('AC-9: while an assignee loads, the previous list and choices stay with the loading line; a failure keeps the last choices, and retry asks again for the same filters', async () => {
    let release!: () => void;
    const held = new Promise<void>((resolve) => (release = resolve));
    let fail = false;
    const asked: URLSearchParams[] = [];
    server.use(
      heldResponse(
        work,
        (query) => (!query.has('assignee') ? undefined : fail ? 'fail' : held),
        () => staff,
        asked,
      ),
    );
    const { user } = renderApp('/birim-talepleri?durum=assigned', { user: manager });
    await screen.findByText('3 talep bulundu');

    await user.selectOptions(assigneeSelect(), 'Bora Kaya');

    expect(await screen.findByText('Birim talepleri yükleniyor')).toBeVisible();
    expect(table()).toHaveAttribute('aria-busy', 'true');
    expect(shownNumbers()).toHaveLength(3);
    expect(optionTexts()).toHaveLength(7);
    release();
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();

    fail = true;
    await user.selectOptions(assigneeSelect(), 'Çağla Er');

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Birim talepleri alınamadı. Sunucuya şu anda ulaşılamıyor.');
    expect(assigneeSelect()).toHaveValue(CAGLA);
    expect(optionTexts()).toHaveLength(7);

    fail = false;
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000001']);
    expect(lastAsked(asked)).toEqual({ page: '1', status: 'assigned', assignee: CAGLA });
  });
});

describe('UnitRequestsPage forwarded view (spec 0018)', () => {
  const staff = userWith(['SoftwareStaff'], 'Ayşe Yılmaz');
  const waiting: UnitRequestSummary[] = [
    row(3, 'İSTANBUL ofisi yazıcısı'),
    row(2, 'Monitör titriyor'),
    row(1, 'Fare çalışmıyor'),
  ];

  it("AC-1: forwarded view lists the unit's waiting requests", async () => {
    server.use(forwardedRequestsResponse(() => unitSummaries(21)));
    const { user } = renderApp('/birim-talepleri', { user: staff });

    await screen.findByRole('table', { name: 'Birim Talepleri' });
    expect(bodyRows()).toHaveLength(20);
    expect(screen.getByText('21 talep bulundu')).toBeInTheDocument();
    expect(screen.queryByText('BT Yazılım')).not.toBeInTheDocument();
    expect(
      within(bodyRows()[0]!)
        .getAllByRole('cell')
        .map((c) => c.textContent),
    ).toEqual([
      'TLP-2026-000021',
      'Birim talebi 21',
      'Hata Bildirimi',
      'Rana Talep',
      'Orta',
      'Birime İletildi',
      '30.11.2026 11:21',
    ]);

    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await screen.findByText('Sayfa 2 / 2');
    expect(shownNumbers()).toEqual(['TLP-2026-000001']);
  });

  it('AC-2: forwarded view: description, no assignee column, no status or assignee choice', async () => {
    server.use(forwardedRequestsResponse(() => waiting));
    renderApp('/birim-talepleri', { user: staff });

    await screen.findByRole('table', { name: 'Birim Talepleri' });
    expect(screen.getByText('Biriminize iletilen, atanmayı bekleyen talepler')).toBeVisible();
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
    expect(searchBox()).toBeVisible();
    expect(screen.queryByRole('combobox', { name: 'Durum' })).not.toBeInTheDocument();
    expect(screen.queryByRole('combobox', { name: 'Atanan' })).not.toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Atama' })).not.toBeInTheDocument();
  });

  it('AC-2: address status and assignee are ignored', async () => {
    server.use(forwardedRequestsResponse(() => waiting));
    renderApp('/birim-talepleri?durum=completed&atanan=019ab000-0000-7000-8000-000000000001', {
      user: staff,
    });

    expect(await screen.findByText('3 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000003', 'TLP-2026-000002', 'TLP-2026-000001']);
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('AC-2: search in the forwarded view', async () => {
    const asked: URLSearchParams[] = [];
    server.use(forwardedRequestsResponse(() => waiting, asked));
    const { user, router } = renderApp('/birim-talepleri', { user: staff });
    await screen.findByText('3 talep bulundu');

    await user.type(searchBox(), '  istanbul {Enter}');

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(shownNumbers()).toEqual(['TLP-2026-000003']);
    expect(lastAsked(asked)).toEqual({ page: '1', search: 'istanbul' });
    expect(router.state.location.search).toBe('?ara=istanbul');
    expect(searchBox()).toHaveAttribute('maxLength', '100');

    await user.click(screen.getByRole('link', { name: 'Birim Talepleri' }));
    expect(await screen.findByText('3 talep bulundu')).toBeInTheDocument();
    expect(searchBox()).toHaveValue('');
  });

  it('AC-3: forwarded view empty', async () => {
    server.use(forwardedRequestsResponse(() => []));
    renderApp(`/birim-talepleri?ara=${encodeURIComponent('yazıcı')}`, { user: staff });

    expect(
      await screen.findByText('Biriminize iletilen, atanmayı bekleyen talep yok'),
    ).toBeInTheDocument();
    expect(searchBox()).toHaveValue('yazıcı');
    expect(screen.queryByText(/talep bulundu/)).not.toBeInTheDocument();
    expect(screen.queryByText('Yönettiğiniz bir BT birimi yok')).not.toBeInTheDocument();
  });

  it('AC-3: forwarded view no match', async () => {
    server.use(forwardedRequestsResponse(() => waiting));
    const { user, router } = renderApp('/birim-talepleri?ara=bulunmayan', { user: staff });

    expect(await screen.findByText('Aramanızla eşleşen talep yok')).toBeInTheDocument();
    expect(screen.getByText('0 talep bulundu')).toBeInTheDocument();
    // B-40: the forwarded view has no status choice (spec 0018, G3), so its hint names the search only
    expect(screen.getByText('Aramayı değiştirin.')).toBeInTheDocument();
    expect(screen.queryByText(/durum seçin/)).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Filtreleri temizle' }));

    expect(await screen.findByText('3 talep bulundu')).toBeInTheDocument();
    expect(router.state.location.search).toBe('');
  });

  it('AC-3: forwarded view error and retry', async () => {
    const asked: URLSearchParams[] = [];
    server.use(
      http.get(unitRequestsUrl, ({ request }) =>
        new URL(request.url).searchParams.has('search') ? HttpResponse.error() : undefined,
      ),
      forwardedRequestsResponse(() => waiting),
    );
    const { user } = renderApp('/birim-talepleri', { user: staff });
    await screen.findByText('3 talep bulundu');

    await user.type(searchBox(), 'fare{Enter}');
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Birim talepleri alınamadı. Sunucuya şu anda ulaşılamıyor.');

    server.resetHandlers(forwardedRequestsResponse(() => waiting, asked));
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(lastAsked(asked)).toEqual({ page: '1', search: 'fare' });
  });

  it('AC-9: forwarded view is keyboard usable and announces the count', async () => {
    server.use(forwardedRequestsResponse(() => waiting));
    const { user, router } = renderApp('/birim-talepleri', { user: staff });
    await screen.findByRole('table', { name: 'Birim Talepleri' });

    expect(screen.getByText('Ara', { selector: 'label' })).toBeVisible();
    expect(screen.getByText('3 talep bulundu')).toHaveAttribute('role', 'status');

    searchBox().focus();
    await user.keyboard('bulunmayan{Enter}');
    const clear = await screen.findByRole('button', { name: 'Filtreleri temizle' });
    await user.tab();
    expect(clear).toHaveFocus();
    await user.keyboard('{Enter}');

    expect(await screen.findByText('3 talep bulundu')).toBeInTheDocument();
    expect(table()).toHaveFocus();
    await user.tab();
    expect(screen.getByRole('link', { name: 'TLP-2026-000003' })).toHaveFocus();
    await user.keyboard('{Enter}');
    expect(router.state.location.pathname).toBe('/talepler/TLP-2026-000003');
  });
});

describe('spec 0030 (B-23)', () => {
  it("CB-2 (spec 0030): a keyboard page change shows the list's top below the header", async () => {
    server.use(unitRequestsResponse(() => unitSummaries(21)));
    const { user } = renderApp('/birim-talepleri', { user: manager });
    const list = await screen.findByRole('table', { name: 'Birim Talepleri' });
    const scrolled = hiddenListTop(list);

    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByText('Sayfa 2 / 2')).toBeInTheDocument();
    expect(scrolled).toHaveBeenCalledExactlyOnceWith({ block: 'start' });
    expect(list).toHaveFocus();
  });
});
