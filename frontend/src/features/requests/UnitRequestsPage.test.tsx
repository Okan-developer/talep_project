import { act, screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { renderApp } from '@/test/renderApp';
import {
  server,
  unitRequestsResponse,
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
    expect(screen.getByText('BT Yazılım · 2 talep')).toBeInTheDocument();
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

    await screen.findByText('BT Yazılım · 20 talep');
    expect(bodyRows()).toHaveLength(20);
    expect(screen.queryByText(/Sayfa 2 \/ 1/)).not.toBeInTheDocument();
    expect(table()).toHaveFocus();
  });
});
