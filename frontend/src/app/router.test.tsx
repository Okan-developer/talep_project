import { act, screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { navItems } from '@/app/navigation';
import { screens } from '@/app/router';
import { expireSession } from '@/shared/auth/session';
import { allMenuUser, renderApp } from '@/test/renderApp';
import {
  assignedSummaries,
  assignedToMeResponse,
  forwardedRequestsResponse,
  healthyStatus,
  loginUrl,
  myRequestsResponse,
  pendingUserWith,
  refreshFails,
  refreshUrl,
  server,
  sessionFor,
  statusUrl,
  summaries,
  unitRequestsResponse,
  unitSummaries,
  unreadCountUrl,
  userWith,
} from '@/test/server';

describe('routing (spec 0001 AC-2)', () => {
  // spec 0004 replaced the placeholders of "Taleplerim" and "Yeni Talep Oluştur" with their screens
  it.each(
    navItems
      .filter((item) => item.path !== '/' && !(item.path in screens))
      .map((item) => [item.label]),
  )('menu item "%s" opens its "Bu ekran hazırlanıyor" page and is highlighted', async (label) => {
    const { user } = renderApp('/');

    await user.click(screen.getByRole('link', { name: label }));

    expect(screen.getByRole('heading', { level: 1, name: label })).toBeInTheDocument();
    expect(screen.getByText('Bu ekran hazırlanıyor')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: label })).toHaveAttribute('aria-current', 'page');
    expect(screen.getByRole('link', { name: 'Genel Bakış' })).not.toHaveAttribute('aria-current');
  });

  it.each([['Taleplerim'], ['Yeni Talep Oluştur'], ['Profil']])(
    'menu item "%s" opens its own screen (spec 0004, 0007) and is highlighted',
    async (label) => {
      const { user } = renderApp('/');

      await user.click(screen.getByRole('link', { name: label }));

      expect(screen.getByRole('heading', { level: 1, name: label })).toBeInTheDocument();
      expect(screen.queryByText('Bu ekran hazırlanıyor')).not.toBeInTheDocument();
      expect(screen.getByRole('link', { name: label })).toHaveAttribute('aria-current', 'page');
      expect(screen.getByRole('link', { name: 'Genel Bakış' })).not.toHaveAttribute('aria-current');
    },
  );

  it.each([
    ['Sistem Yöneticisi', ['Admin']],
    ['Talep Sahibi', ['Requester']],
  ])('spec 0007, AC-1: the old Ayarlar address shows "Sayfa bulunamadı" for %s', (name, roles) => {
    renderApp('/ayarlar', { user: userWith(roles, name) });

    expect(screen.getByRole('heading', { level: 1, name: 'Sayfa bulunamadı' })).toBeInTheDocument();
  });

  it('spec 0009, AC-6: the "Taleplerim" menu item brings the status back to "Tümü" and the search to empty', async () => {
    const asked: URLSearchParams[] = [];
    server.use(myRequestsResponse(summaries(3), asked));
    const { user, router } = renderApp('/taleplerim?durum=completed&ara=Talep%201');
    expect(await screen.findByText('Aramanızla eşleşen talep yok')).toBeInTheDocument();

    await user.click(screen.getByRole('link', { name: 'Taleplerim' }));

    expect(await screen.findByText('3 talep bulundu')).toBeInTheDocument();
    expect(router.state.location.search).toBe('');
    expect(screen.getByRole('combobox', { name: 'Durum' })).toHaveValue('');
    expect(screen.getByRole('searchbox', { name: 'Ara' })).toHaveValue('');
    expect(Object.fromEntries(asked.at(-1)!)).toEqual({ page: '1' });
  });

  it('spec 0009, AC-6: back after the menu item shows the search of the address in the search box (review 0009 round 1, M-2)', async () => {
    server.use(myRequestsResponse(summaries(3)));
    const { user, router } = renderApp('/taleplerim');
    const searchBox = await screen.findByRole('searchbox', { name: 'Ara' });
    await user.type(searchBox, 'Talep 1{Enter}');
    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    await user.click(screen.getByRole('link', { name: 'Taleplerim' }));
    expect(await screen.findByText('3 talep bulundu')).toBeInTheDocument();
    expect(screen.getByRole('searchbox', { name: 'Ara' })).toHaveValue('');

    await act(() => router.navigate(-1));

    expect(await screen.findByText('1 talep bulundu')).toBeInTheDocument();
    expect(router.state.location.search).toBe('?ara=Talep+1');
    expect(screen.getByRole('searchbox', { name: 'Ara' })).toHaveValue('Talep 1');
  });

  it('AC-3 (spec 0022): "Sayfa bulunamadı" has one heading, its description and the way back', () => {
    renderApp('/boyle-bir-sayfa-yok');

    expect(screen.getByRole('heading', { level: 1, name: 'Sayfa bulunamadı' })).toBeInTheDocument();
    expect(screen.getAllByRole('heading', { name: 'Sayfa bulunamadı' })).toHaveLength(1);
    expect(screen.getByText(/Aradığınız sayfa/)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Genel Bakış’a dön' })).toBeInTheDocument();
  });

  it('an unknown address shows "Sayfa bulunamadı" with a way back to Genel Bakış', async () => {
    const { user, router } = renderApp('/boyle-bir-sayfa-yok');

    expect(screen.getByRole('heading', { level: 1, name: 'Sayfa bulunamadı' })).toBeInTheDocument();
    await user.click(screen.getByRole('link', { name: 'Genel Bakış’a dön' }));

    expect(router.state.location.pathname).toBe('/');
    expect(screen.getByRole('heading', { level: 1, name: 'Genel Bakış' })).toBeInTheDocument();
  });
});

async function signIn(user: ReturnType<typeof renderApp>['user']) {
  await user.type(screen.getByLabelText('E-posta'), 'admin@demo.local');
  await user.type(screen.getByLabelText('Parola'), 'Demo.2026!');
  await user.click(screen.getByRole('button', { name: 'Giriş yap' }));
}

describe('sign-in routing (spec 0002, R-8 / R-11)', () => {
  it('AC-10: a signed-out visitor is sent to the login screen and returns to the address after login', async () => {
    server.use(http.post(loginUrl, () => HttpResponse.json(sessionFor(allMenuUser))));
    const { user, router } = renderApp('/raporlar', { user: null });

    expect(await screen.findByRole('heading', { level: 1, name: 'Giriş yap' })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/giris');
    expect(router.state.location.search).toBe('?returnTo=%2Fraporlar');

    await signIn(user);

    expect(await screen.findByRole('heading', { level: 1, name: 'Raporlar' })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/raporlar');
  });

  it('AC-10: while the session is restored a full-page loader shows, then the page — no login flash', async () => {
    let release!: () => void;
    const gate = new Promise<void>((resolve) => (release = resolve));
    server.use(
      http.post(refreshUrl, async () => {
        await gate;
        return HttpResponse.json(sessionFor(allMenuUser));
      }),
    );
    renderApp('/raporlar', { user: null });

    expect(screen.getByRole('status', { name: 'Oturum yükleniyor' })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Giriş yap' })).not.toBeInTheDocument();
    release();

    expect(await screen.findByRole('heading', { level: 1, name: 'Raporlar' })).toBeInTheDocument();
  });

  it('AC-10: when the session cannot be refreshed the user lands on login with the notice, then returns after login', async () => {
    server.use(
      http.get(statusUrl, () => new HttpResponse(null, { status: 401 })),
      refreshFails(),
    );
    const { user, router } = renderApp('/');

    expect(
      await screen.findByText('Oturumunuz sona erdi. Lütfen tekrar giriş yapın.'),
    ).toHaveAttribute('role', 'status');
    expect(router.state.location.pathname).toBe('/giris');

    server.use(
      http.get(statusUrl, () => HttpResponse.json(healthyStatus)),
      http.post(loginUrl, () => HttpResponse.json(sessionFor(allMenuUser))),
    );
    await signIn(user);

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Genel Bakış' }),
    ).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/');
  });

  it('AC-10: a session that ends on a deeper page brings the user back to that page after login', async () => {
    server.use(http.post(loginUrl, () => HttpResponse.json(sessionFor(allMenuUser))));
    const { user, router } = renderApp('/raporlar');
    expect(screen.getByRole('heading', { level: 1, name: 'Raporlar' })).toBeInTheDocument();

    act(() => expireSession());

    expect(await screen.findByRole('status')).toHaveTextContent('Oturumunuz sona erdi.');
    expect(router.state.location.search).toBe('?returnTo=%2Fraporlar');
    await signIn(user);
    expect(await screen.findByRole('heading', { level: 1, name: 'Raporlar' })).toBeInTheDocument();
  });

  it('a signed-in user opening the login address goes on to Genel Bakış', async () => {
    const { router } = renderApp('/giris');

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Genel Bakış' }),
    ).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/');
  });

  it('AC-15: an address missing from the user’s menu shows "yetki yok" with a way back; the menu keeps working', async () => {
    const { user, router } = renderApp('/yonetim/kullanicilar', {
      user: userWith(['SoftwareStaff'], 'BT Yazılım Personeli'),
    });

    expect(
      screen.getByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkiniz yok' }),
    ).toBeInTheDocument();
    expect(screen.queryByText('Bu ekran hazırlanıyor')).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Kullanıcı Yönetimi' })).not.toBeInTheDocument();

    await user.click(screen.getByRole('link', { name: 'Bana Atanan İşler' }));
    expect(
      screen.getByRole('heading', { level: 1, name: 'Bana Atanan İşler' }),
    ).toBeInTheDocument();

    await router.navigate('/yonetim/kategoriler'); // spec 0007: '/ayarlar' is no page any more
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkiniz yok' }),
    ).toBeInTheDocument();
    await user.click(screen.getByRole('link', { name: 'Genel Bakış’a dön' }));
    expect(router.state.location.pathname).toBe('/');
  });
});

describe('user creation routing (spec 0006, R-1)', () => {
  it.each([
    ['Talep Sahibi', ['Requester']],
    ['Birim Yöneticisi', ['DepartmentManager']],
    ['BT Yazılım Personeli', ['SoftwareStaff']],
    ['BT Sistem Personeli', ['SystemStaff']],
    ['BT Yazılım Birim Yöneticisi', ['ItUnitManager']],
  ])('AC-1: %s opening the create address sees "yetki yok"', (name, roles) => {
    renderApp('/yonetim/kullanicilar/yeni', { user: userWith(roles, name) });

    expect(
      screen.getByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkiniz yok' }),
    ).toBeInTheDocument();
    expect(screen.queryByLabelText(/E-posta/)).not.toBeInTheDocument();
  });

  it('AC-1: the Sistem Yöneticisi opening the create address sees the form, not a user’s page', async () => {
    renderApp('/yonetim/kullanicilar/yeni', { user: userWith(['Admin']) });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Yeni Kullanıcı' }),
    ).toBeInTheDocument();
    expect(screen.getByLabelText(/E-posta/)).not.toHaveAttribute('readonly');
  });
});

describe('initial password routing (spec 0006, R-6)', () => {
  const pendingAdmin = pendingUserWith(['Admin', 'Requester'], 'Yeni Yönetici');

  it.each([
    ['/'],
    ['/taleplerim'],
    ['/talepler/yeni'],
    ['/profil'],
    ['/yonetim/kullanicilar'],
    ['/yonetim/kullanicilar/yeni'],
    ['/boyle-bir-sayfa-yok'],
  ])(
    'AC-6 / AC-12: a user who must change the password and opens %s lands on "Parolanızı değiştirin"',
    async (path) => {
      const { router } = renderApp(path, { user: pendingAdmin });

      expect(
        await screen.findByRole('heading', { level: 1, name: 'Parolanızı değiştirin' }),
      ).toBeInTheDocument();
      expect(router.state.location.pathname).toBe('/parola-degistir');
      expect(screen.queryByRole('link', { name: 'Kullanıcı Yönetimi' })).not.toBeInTheDocument();
    },
  );

  it('spec 0015, AC-6: the password screen has no notification bell, and the count is not asked', async () => {
    let asked = 0;
    server.use(
      http.get(unreadCountUrl, () => {
        asked++;
        return HttpResponse.json({ count: 3 });
      }),
    );
    renderApp('/parola-degistir', { user: pendingAdmin });

    await screen.findByRole('heading', { level: 1, name: 'Parolanızı değiştirin' });
    expect(screen.queryByRole('button', { name: /^Bildirimler/ })).not.toBeInTheDocument();
    expect(asked).toBe(0);
  });

  it('AC-6: signing in with the initial password goes to the screen, whatever the return address', async () => {
    server.use(http.post(loginUrl, () => HttpResponse.json(sessionFor(pendingAdmin))));
    const { user, router } = renderApp('/raporlar', { user: null });

    await screen.findByRole('heading', { level: 1, name: 'Giriş yap' });
    await signIn(user);

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Parolanızı değiştirin' }),
    ).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/parola-degistir');
  });

  it('AC-7: a user without the duty who opens the screen goes to Genel Bakış', async () => {
    const { router } = renderApp('/parola-degistir', {
      user: userWith(['Requester'], 'Talep Sahibi'),
    });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Genel Bakış' }),
    ).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/');
  });
});

describe('Birim Talepleri routing (spec 0010, AC-2)', () => {
  it('the IT unit manager opens "Birim Talepleri" from the menu', async () => {
    server.use(unitRequestsResponse(() => unitSummaries(1)));
    const { user, router } = renderApp('/', { user: userWith(['ItUnitManager'], 'Mert Yönetici') });

    await user.click(screen.getByRole('link', { name: 'Birim Talepleri' }));

    expect(router.state.location.pathname).toBe('/birim-talepleri');
    expect(screen.getByRole('heading', { level: 1, name: 'Birim Talepleri' })).toBeInTheDocument();
    expect(await screen.findByRole('table', { name: 'Birim Talepleri' })).toBeInTheDocument();
    expect(screen.queryByText('Bu ekran hazırlanıyor')).not.toBeInTheDocument();
  });

  it('spec 0016, AC-6: the "Birim Talepleri" menu item brings the status back to "Tümü" and the search to empty', async () => {
    const asked: URLSearchParams[] = [];
    server.use(unitRequestsResponse(() => unitSummaries(3), 'software', asked));
    const { user, router } = renderApp('/birim-talepleri?durum=completed&ara=Birim%201', {
      user: userWith(['ItUnitManager'], 'Mert Yönetici'),
    });
    expect(await screen.findByText('Aramanızla eşleşen talep yok')).toBeInTheDocument();

    await user.click(screen.getByRole('link', { name: 'Birim Talepleri' }));

    expect(await screen.findByText('3 talep bulundu')).toBeInTheDocument();
    expect(router.state.location.search).toBe('');
    expect(screen.getByRole('combobox', { name: 'Durum' })).toHaveValue('');
    expect(screen.getByRole('searchbox', { name: 'Ara' })).toHaveValue('');
    expect(Object.fromEntries(asked.at(-1)!)).toEqual({ page: '1' });
  });

  it('spec 0017, AC-5: the "Birim Talepleri" menu item brings the assignee back to "Tümü" too', async () => {
    const bora = '019aa000-0000-7000-8000-0000000000b1';
    const asked: URLSearchParams[] = [];
    server.use(
      unitRequestsResponse(
        () => unitSummaries(3),
        'software',
        asked,
        () => [{ id: bora, fullName: 'Bora Kaya', email: 'bora@test.local', canAssign: true }],
      ),
    );
    const { user, router } = renderApp(`/birim-talepleri?atanan=${bora}&durum=completed`, {
      user: userWith(['ItUnitManager'], 'Mert Yönetici'),
    });
    expect(await screen.findByText('Aramanızla eşleşen talep yok')).toBeInTheDocument();
    expect(screen.getByRole('combobox', { name: 'Atanan' })).toHaveValue(bora);

    await user.click(screen.getByRole('link', { name: 'Birim Talepleri' }));

    expect(await screen.findByText('3 talep bulundu')).toBeInTheDocument();
    expect(router.state.location.search).toBe('');
    expect(screen.getByRole('combobox', { name: 'Atanan' })).toHaveValue('');
    expect(Object.fromEntries(asked.at(-1)!)).toEqual({ page: '1' });
  });

  it('spec 0018, AC-1: a staff member opens "Birim Talepleri" from the menu and gets the forwarded view', async () => {
    server.use(forwardedRequestsResponse(() => unitSummaries(2)));
    const { user, router } = renderApp('/', { user: userWith(['SystemStaff'], 'Sena Sistem') });

    await user.click(screen.getByRole('link', { name: 'Birim Talepleri' }));

    expect(router.state.location.pathname).toBe('/birim-talepleri');
    expect(await screen.findByText('2 talep bulundu')).toBeInTheDocument();
    expect(screen.getByText('Biriminize iletilen, atanmayı bekleyen talepler')).toBeVisible();
  });

  // the unit's staff open it since spec 0018 (R-2): the department manager is the other role without it
  it.each([['Requester'], ['DepartmentManager']])(
    'a %s does not see it in the menu, and its address says "yetki yok"',
    async (role) => {
      renderApp('/birim-talepleri', { user: userWith([role]) });

      expect(
        screen.getByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkiniz yok' }),
      ).toBeInTheDocument();
      expect(screen.queryByRole('link', { name: 'Birim Talepleri' })).not.toBeInTheDocument();
    },
  );
});

describe('Bana Atanan İşler routing (spec 0011, AC-2)', () => {
  it('a staff member opens "Bana Atanan İşler" from the menu', async () => {
    server.use(assignedToMeResponse(() => assignedSummaries(1)));
    const { user, router } = renderApp('/', { user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz') });

    await user.click(screen.getByRole('link', { name: 'Bana Atanan İşler' }));

    expect(router.state.location.pathname).toBe('/bana-atananlar');
    expect(
      screen.getByRole('heading', { level: 1, name: 'Bana Atanan İşler' }),
    ).toBeInTheDocument();
    expect(await screen.findByRole('table', { name: 'Bana Atanan İşler' })).toBeInTheDocument();
    expect(screen.queryByText('Bu ekran hazırlanıyor')).not.toBeInTheDocument();
  });

  it('spec 0013, AC-6: the "Bana Atanan İşler" menu item brings the status back to "Tümü" and the search to empty', async () => {
    const asked: URLSearchParams[] = [];
    server.use(assignedToMeResponse(() => assignedSummaries(3), asked));
    const { user, router } = renderApp('/bana-atananlar?durum=completed&ara=Atanan%201', {
      user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz'),
    });
    expect(await screen.findByText('Aramanızla eşleşen talep yok')).toBeInTheDocument();

    await user.click(screen.getByRole('link', { name: 'Bana Atanan İşler' }));

    expect(await screen.findByText('3 talep bulundu')).toBeInTheDocument();
    expect(router.state.location.search).toBe('');
    expect(screen.getByRole('combobox', { name: 'Durum' })).toHaveValue('');
    expect(screen.getByRole('searchbox', { name: 'Ara' })).toHaveValue('');
    expect(Object.fromEntries(asked.at(-1)!)).toEqual({ page: '1' });
  });

  it.each([['Requester'], ['DepartmentManager'], ['Admin']])(
    'a %s does not see it in the menu, and its address says "yetki yok"',
    async (role) => {
      renderApp('/bana-atananlar', { user: userWith([role]) });

      expect(
        screen.getByRole('heading', { level: 1, name: 'Bu sayfayı görüntüleme yetkiniz yok' }),
      ).toBeInTheDocument();
      expect(screen.queryByRole('link', { name: 'Bana Atanan İşler' })).not.toBeInTheDocument();
    },
  );
});
