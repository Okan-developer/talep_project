import { notifyManager } from '@tanstack/react-query';
import { act, fireEvent, screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it, vi } from 'vitest';
import { renderApp } from '@/test/renderApp';
import { hiddenListTop } from '@/test/scroll';
import {
  adminUser,
  server,
  userDetail,
  userSummaries,
  usersResponse,
  usersUrl,
  userUrl,
  userWith,
} from '@/test/server';
import { SEARCH_DELAY_MS } from './UsersPage';

const table = () => screen.getByRole('table', { name: 'Kullanıcı Yönetimi' });
const bodyRows = () => within(table()).getAllByRole('row').slice(1);
const last = (asked: URLSearchParams[]) => Object.fromEntries(asked.at(-1)!.entries());

describe('UsersPage (spec 0005)', () => {
  it('AC-2: lists users with name, e-mail, department, Turkish role names and status', async () => {
    server.use(
      usersResponse([
        {
          ...userSummaries(1)[0]!,
          fullName: 'Çağla Er',
          email: 'cagla@demo.local',
          departmentName: 'Finans',
          roles: ['ItUnitManager', 'Requester'],
          isActive: false,
        },
      ]),
    );
    renderApp('/yonetim/kullanicilar', { user: adminUser });

    await screen.findByRole('table', { name: 'Kullanıcı Yönetimi' });
    expect(
      within(table())
        .getAllByRole('columnheader')
        .map((h) => h.textContent),
    ).toEqual(['Ad soyad', 'E-posta', 'Departman', 'Roller', 'Durum']);
    expect(
      within(bodyRows()[0]!)
        .getAllByRole('cell')
        .map((c) => c.textContent),
    ).toEqual([
      'Çağla Er',
      'cagla@demo.local',
      'Finans',
      'Talep Sahibi, BT Birim Yöneticisi',
      'Pasif',
    ]);
  });

  it('AC-2: 21 users are 20 on the first page and 1 on the second; exactly 20 have no next page', async () => {
    server.use(usersResponse(userSummaries(21)));
    const { user, unmount } = renderApp('/yonetim/kullanicilar', { user: adminUser });

    await screen.findByRole('table', { name: 'Kullanıcı Yönetimi' });
    expect(bodyRows()).toHaveLength(20);
    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    expect(await screen.findByRole('link', { name: 'Kullanıcı 21' })).toBeInTheDocument();
    expect(bodyRows()).toHaveLength(1);
    expect(screen.getByRole('navigation', { name: 'Sayfalar' })).toHaveTextContent('Sayfa 2 / 2');
    unmount();

    server.use(usersResponse(userSummaries(20)));
    renderApp('/yonetim/kullanicilar', { user: adminUser });
    await screen.findByRole('table', { name: 'Kullanıcı Yönetimi' });
    expect(bodyRows()).toHaveLength(20);
    expect(screen.queryByRole('navigation', { name: 'Sayfalar' })).not.toBeInTheDocument();
  });

  it('AC-3: the search (trimmed) and the filters are sent together and send the list back to page 1', async () => {
    const asked: URLSearchParams[] = [];
    server.use(usersResponse(userSummaries(25), asked));
    const { user } = renderApp('/yonetim/kullanicilar', { user: adminUser });
    await screen.findByRole('table', { name: 'Kullanıcı Yönetimi' });
    await user.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
    await waitFor(() => expect(last(asked)).toEqual({ page: '2' }));

    await user.selectOptions(screen.getByLabelText('Departman'), 'Muhasebe');
    await user.selectOptions(screen.getByLabelText('Roller'), 'Birim Yöneticisi');
    await user.selectOptions(screen.getByLabelText('Durum'), 'Aktif');
    await user.type(screen.getByLabelText('Ara'), '  İSMAİL ');

    await waitFor(() =>
      expect(last(asked)).toEqual({
        page: '1',
        search: 'İSMAİL',
        departmentId: 'd-2',
        role: 'DepartmentManager',
        status: 'active',
      }),
    );
  });

  it('CB-2 (spec 0028): a NUL in the address or the box is left out of the search, so the screen never shows an error', async () => {
    const asked: URLSearchParams[] = [];
    server.use(usersResponse(userSummaries(3), asked));
    const { user } = renderApp('/yonetim/kullanicilar?ara=d%00isk', { user: adminUser });

    await screen.findByRole('table', { name: 'Kullanıcı Yönetimi' });
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(screen.getByLabelText('Ara')).toHaveValue('disk');
    expect(last(asked)).toEqual({ page: '1', search: 'disk' });

    await user.clear(screen.getByLabelText('Ara'));
    await user.click(screen.getByLabelText('Ara'));
    await user.paste('mon\u0000itör');

    await waitFor(() => expect(last(asked)).toEqual({ page: '1', search: 'monitör' }));
    expect(asked.every((query) => !(query.get('search') ?? '').includes('\u0000'))).toBe(true);
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('AC-3: without results it says so, and "Filtreleri temizle" goes back to the full list', async () => {
    const asked: URLSearchParams[] = [];
    server.use(
      http.get(usersUrl, ({ request }) => {
        const query = new URL(request.url).searchParams;
        asked.push(query);
        const rows = query.has('search') ? [] : userSummaries(3);
        return HttpResponse.json({ items: rows, page: 1, pageSize: 20, totalCount: rows.length });
      }),
    );
    const { user } = renderApp('/yonetim/kullanicilar?ara=yok&durum=inactive', { user: adminUser });

    expect(await screen.findByText('Aramanıza uyan kullanıcı yok')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Filtreleri temizle' }));

    expect(await screen.findByRole('link', { name: 'Kullanıcı 03' })).toBeInTheDocument();
    expect(last(asked)).toEqual({ page: '1' });
    expect(screen.getByLabelText('Ara')).toHaveValue('');
    expect(screen.getByLabelText('Durum')).toHaveValue('');
  });

  it('AC-10: shows loading, then a Turkish error whose retry recovers', async () => {
    server.use(http.get(usersUrl, () => HttpResponse.error()));
    const { user } = renderApp('/yonetim/kullanicilar', { user: adminUser });

    expect(screen.getByRole('status', { name: 'Kullanıcılar yükleniyor' })).toBeInTheDocument();
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Kullanıcılar alınamadı. Sunucuya şu anda ulaşılamıyor.');

    server.use(usersResponse(userSummaries(1)));
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));
    expect(await screen.findByRole('link', { name: 'Kullanıcı 01' })).toBeInTheDocument();
  });

  it('AC-11: the filters have visible labels, and a user is opened with the keyboard alone', async () => {
    server.use(
      usersResponse(userSummaries(1)),
      http.get(userUrl, () =>
        HttpResponse.json(userDetail({ id: 'u-01', fullName: 'Kullanıcı 01' })),
      ),
    );
    const { user, router } = renderApp('/yonetim/kullanicilar?rol=Requester', { user: adminUser });
    const link = await screen.findByRole('link', { name: 'Kullanıcı 01' });

    for (const label of ['Ara', 'Departman', 'Roller', 'Durum'])
      expect(screen.getByLabelText(label)).toBeVisible();
    screen.getByLabelText('Durum').focus();
    await user.tab();
    expect(link).toHaveFocus();
    await user.keyboard('{Enter}');

    expect(router.state.location.pathname).toBe('/yonetim/kullanicilar/u-01');
    expect(router.state.location.search).toBe('?rol=Requester');
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Kullanıcı 01' }),
    ).toBeInTheDocument();
  });

  it('spec 0006, AC-1: the Sistem Yöneticisi sees "Yeni Kullanıcı" on the list', async () => {
    renderApp('/yonetim/kullanicilar', { user: adminUser });

    expect(await screen.findByRole('link', { name: 'Yeni Kullanıcı' })).toHaveAttribute(
      'href',
      '/yonetim/kullanicilar/yeni',
    );
  });

  it.each([
    [['Requester']],
    [['DepartmentManager']],
    [['SoftwareStaff']],
    [['SystemStaff']],
    [['ItUnitManager']],
  ])('spec 0006, AC-1: %s does not see "Yeni Kullanıcı"', (roles) => {
    renderApp('/yonetim/kullanicilar', { user: userWith(roles) });

    expect(
      screen.getByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkiniz yok' }),
    ).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Yeni Kullanıcı' })).not.toBeInTheDocument();
  });

  it('AC-1: a role without Kullanıcı Yönetimi sees "yetki yok" on a user’s page too', () => {
    renderApp('/yonetim/kullanicilar/u-1', { user: userWith(['ItUnitManager']) });

    expect(
      screen.getByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkiniz yok' }),
    ).toBeInTheDocument();
  });
});

describe('UsersPage regressions (B-26)', () => {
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

  it('a filter chosen while a search waits to apply is kept, and the search applies with it', async () => {
    const asked: URLSearchParams[] = [];
    server.use(usersResponse(userSummaries(3), asked));
    const { router } = renderApp('/yonetim/kullanicilar', { user: adminUser });
    await screen.findByRole('table', { name: 'Kullanıcı Yönetimi' });

    await duringSearchDelay(
      () => {
        fireEvent.change(screen.getByLabelText('Ara'), { target: { value: 'ali' } });
        fireEvent.change(screen.getByLabelText('Durum'), { target: { value: 'active' } });
      },
      // the filter applied at once, the search still waits
      () => expect(router.state.location.search).toBe('?durum=active'),
    );

    expect([...new URLSearchParams(router.state.location.search)]).toEqual([
      ['durum', 'active'],
      ['ara', 'ali'],
    ]);
    expect(screen.getByLabelText('Durum')).toHaveValue('active');
    await waitFor(() =>
      expect(last(asked)).toEqual({ page: '1', search: 'ali', status: 'active' }),
    );
  });

  it('a page change while a search waits to apply keeps the search, which then goes back to page 1', async () => {
    const asked: URLSearchParams[] = [];
    server.use(usersResponse(userSummaries(25), asked));
    const { router } = renderApp('/yonetim/kullanicilar', { user: adminUser });
    await screen.findByRole('table', { name: 'Kullanıcı Yönetimi' });

    await duringSearchDelay(
      () => {
        fireEvent.change(screen.getByLabelText('Ara'), { target: { value: 'ali' } });
        fireEvent.click(screen.getByRole('button', { name: 'Sonraki sayfa' }));
      },
      // the page changed at once, the search still waits
      () => expect(router.state.location.search).toBe('?sayfa=2'),
    );

    expect([...new URLSearchParams(router.state.location.search)]).toEqual([['ara', 'ali']]);
    expect(screen.getByLabelText('Ara')).toHaveValue('ali');
    await waitFor(() => expect(last(asked)).toEqual({ page: '1', search: 'ali' }));
  });

  it('the menu clicked while a search waits to apply opens the list without filters', async () => {
    const asked: URLSearchParams[] = [];
    server.use(usersResponse(userSummaries(3), asked));
    const { router } = renderApp('/yonetim/kullanicilar?durum=active', { user: adminUser });
    await screen.findByRole('table', { name: 'Kullanıcı Yönetimi' });

    await duringSearchDelay(
      () => {
        fireEvent.change(screen.getByLabelText('Ara'), { target: { value: 'ali' } });
        fireEvent.click(screen.getByRole('link', { name: 'Kullanıcı Yönetimi' }));
      },
      () => expect(router.state.location.search).toBe(''),
    );

    expect(router.state.location.search).toBe('');
    expect(screen.getByLabelText('Durum')).toHaveValue('');
    expect(screen.getByLabelText('Ara')).toHaveValue('');
    await waitFor(() => expect(last(asked)).toEqual({ page: '1' }));
  });
});

describe('spec 0030 (B-23)', () => {
  it("CB-2 (spec 0030): a keyboard page change shows the list's top below the header", async () => {
    server.use(usersResponse(userSummaries(21)));
    const { user } = renderApp('/yonetim/kullanicilar', { user: adminUser });
    const list = await screen.findByRole('table', { name: 'Kullanıcı Yönetimi' });
    const scrolled = hiddenListTop(list);

    screen.getByRole('button', { name: 'Sonraki sayfa' }).focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByText('Sayfa 2 / 2')).toBeInTheDocument();
    expect(scrolled).toHaveBeenCalledExactlyOnceWith({ block: 'start' });
    expect(list).toHaveFocus();
  });
});
