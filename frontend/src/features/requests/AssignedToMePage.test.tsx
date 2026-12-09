import { act, screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { renderApp } from '@/test/renderApp';
import {
  assignedSummaries,
  assignedToMeResponse,
  assignedToMeUrl,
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
    expect(screen.getByText('3 talep')).toBeInTheDocument();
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

    await screen.findByText('20 talep');
    expect(bodyRows()).toHaveLength(20);
    expect(screen.queryByText(/Sayfa 2 \/ 1/)).not.toBeInTheDocument();
    expect(table()).toHaveFocus();
  });
});
