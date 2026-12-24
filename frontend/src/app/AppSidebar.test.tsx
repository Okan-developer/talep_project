import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { setMedia } from '@/test/media';
import { renderApp } from '@/test/renderApp';
import {
  adminUser,
  requestDetail,
  requestUrl,
  server,
  userDetail,
  userUrl,
  userWith,
} from '@/test/server';

const expectedMenu = [
  'Genel Bakış',
  'Taleplerim',
  'Yeni Talep Oluştur',
  'Onay Bekleyenler',
  'Birim Talepleri',
  'Bana Atanan İşler',
  'Tüm Talepler',
  'Raporlar',
  'Kullanıcı Yönetimi',
  'Kategori Yönetimi',
  'Onay Akışı Yönetimi',
  'Profil',
];

function menuLinks() {
  return within(screen.getByRole('navigation', { name: 'Ana menü' })).getAllByRole('link');
}

describe('AppSidebar (spec 0001 AC-1, AC-9)', () => {
  it('shows the 12 menu items in order with Turkish names and icons, Genel Bakış active by default', async () => {
    renderApp('/');

    const links = menuLinks();
    expect(links.map((link) => link.textContent)).toEqual(expectedMenu);
    for (const link of links) {
      expect(link.querySelector('svg')).not.toBeNull();
    }
    expect(screen.getByRole('link', { name: 'Genel Bakış' })).toHaveAttribute(
      'aria-current',
      'page',
    );
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Genel Bakış' }),
    ).toBeInTheDocument();
  });

  it('collapses to icons on desktop, keeps an accessible name per icon, and remembers it after reload', async () => {
    const first = renderApp('/');
    await first.user.click(screen.getByRole('button', { name: 'Menüyü daralt' }));

    expect(screen.getByRole('complementary')).toHaveAttribute('data-collapsed', 'true');
    expect(menuLinks().map((link) => link.textContent)).toEqual(expectedMenu); // names still exposed
    for (const label of within(screen.getByRole('navigation')).getAllByText(/.+/)) {
      expect(label).toHaveClass('sr-only');
    }
    expect(screen.getByRole('button', { name: 'Menüyü genişlet' })).toHaveAttribute(
      'aria-expanded',
      'false',
    );

    first.unmount();
    renderApp('/');
    expect(screen.getByRole('complementary')).toHaveAttribute('data-collapsed', 'true');
  });

  it('below 768 px the menu is a drawer that closes on selection and on Escape', async () => {
    setMedia({ mobile: true });
    const { user, router } = renderApp('/');

    expect(screen.queryByRole('navigation', { name: 'Ana menü' })).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Menüyü aç' }));
    const drawer = screen.getByRole('dialog', { name: 'Ana menü' });
    await user.click(within(drawer).getByRole('link', { name: 'Raporlar' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/raporlar');

    await user.click(screen.getByRole('button', { name: 'Menüyü aç' }));
    expect(screen.getByRole('dialog')).toBeInTheDocument();
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });
});

describe('role-based menu (spec 0002, R-11 / AC-14)', () => {
  // spec 0007, R-1 / AC-1: Profil, last, for every role; Ayarlar for none
  const everyone = ['Genel Bakış', 'Taleplerim', 'Yeni Talep Oluştur', 'Profil'];
  const unitManager = [
    'Onay Bekleyenler',
    'Birim Talepleri',
    'Bana Atanan İşler',
    'Tüm Talepler',
    'Raporlar',
  ];
  const table: [name: string, roles: string[], extra: string[]][] = [
    ['Talep Sahibi', ['Requester'], []],
    ['Birim Yöneticisi', ['DepartmentManager'], ['Onay Bekleyenler']],
    // spec 0018, R-2: staff see Birim Talepleri for their unit's forwarded requests
    ['BT Yazılım Personeli', ['SoftwareStaff'], ['Birim Talepleri', 'Bana Atanan İşler']],
    ['BT Sistem Personeli', ['SystemStaff'], ['Birim Talepleri', 'Bana Atanan İşler']],
    ['BT Yazılım Birim Yöneticisi', ['ItUnitManager'], unitManager],
    ['BT Sistem Birim Yöneticisi', ['ItUnitManager'], unitManager],
    [
      'Sistem Yöneticisi',
      ['Admin'],
      [
        'Onay Bekleyenler',
        'Birim Talepleri',
        'Tüm Talepler',
        'Raporlar',
        'Kullanıcı Yönetimi',
        'Kategori Yönetimi',
        'Onay Akışı Yönetimi',
      ],
    ],
  ];

  it.each(table)('%s sees exactly the R-11 items, in the spec 0001 order', (name, roles, extra) => {
    renderApp('/', { user: userWith(roles, name) });

    const expected = expectedMenu.filter((item) => everyone.includes(item) || extra.includes(item));
    expect(menuLinks().map((link) => link.textContent)).toEqual(expected);
    expect(menuLinks().at(-1)).toHaveTextContent('Profil');
    expect(screen.queryByRole('link', { name: 'Ayarlar' })).not.toBeInTheDocument();
  });

  it('a user with two roles sees the union of both', () => {
    renderApp('/', { user: userWith(['DepartmentManager', 'SoftwareStaff'], 'İki Rollü') });

    expect(menuLinks().map((link) => link.textContent)).toEqual([
      'Genel Bakış',
      'Taleplerim',
      'Yeni Talep Oluştur',
      'Onay Bekleyenler',
      'Birim Talepleri',
      'Bana Atanan İşler',
      'Profil',
    ]);
  });
});

describe('the section of a subpage (spec 0022)', () => {
  const selected = 'bg-sidebar-accent';

  function expectOnlySelected(label: string, current: 'page' | 'true') {
    for (const link of menuLinks()) {
      if (link.textContent === label) {
        expect(link).toHaveAttribute('aria-current', current);
        expect(link).toHaveClass(selected);
      } else {
        expect(link).not.toHaveAttribute('aria-current');
        expect(link).not.toHaveClass(selected);
      }
    }
  }

  function expectNoneSelected() {
    for (const link of menuLinks()) {
      expect(link).not.toHaveAttribute('aria-current');
      expect(link).not.toHaveClass(selected);
    }
  }

  it('AC-1: a user management subpage keeps Kullanıcı Yönetimi selected as the current location', async () => {
    server.use(http.get(userUrl, () => HttpResponse.json(userDetail())));
    const list = renderApp('/yonetim/kullanicilar', { user: adminUser });
    expectOnlySelected('Kullanıcı Yönetimi', 'page');
    list.unmount();

    const create = renderApp('/yonetim/kullanicilar/yeni', { user: adminUser });
    expectOnlySelected('Kullanıcı Yönetimi', 'true');
    create.unmount();

    const edit = renderApp('/yonetim/kullanicilar/u-1', { user: adminUser });
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Ayşe Yılmaz' }),
    ).toBeInTheDocument();
    expectOnlySelected('Kullanıcı Yönetimi', 'true');
    edit.unmount();

    server.use(
      http.get(userUrl, () =>
        HttpResponse.json(
          { status: 404, code: 'user_not_found', detail: 'Kullanıcı bulunamadı.' },
          { status: 404, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    );
    renderApp('/yonetim/kullanicilar/abc', { user: adminUser });
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Kullanıcı bulunamadı' }),
    ).toBeInTheDocument();
    expectOnlySelected('Kullanıcı Yönetimi', 'true');
  });

  it('AC-1: the mobile drawer shows the same section selected', async () => {
    setMedia({ mobile: true });
    const { user } = renderApp('/yonetim/kullanicilar/yeni', { user: adminUser });

    await user.click(screen.getByRole('button', { name: 'Menüyü aç' }));
    const drawer = screen.getByRole('dialog', { name: 'Ana menü' });

    const item = within(drawer).getByRole('link', { name: 'Kullanıcı Yönetimi' });
    expect(item).toHaveAttribute('aria-current', 'true');
    expect(item).toHaveClass(selected);
    expect(
      within(drawer)
        .getAllByRole('link')
        .filter((link) => link.hasAttribute('aria-current')),
    ).toEqual([item]);
  });

  it('AC-2: Yeni Talep Oluştur selects only itself; a request detail and Bildirimler select no item', async () => {
    server.use(http.get(requestUrl, () => HttpResponse.json(requestDetail())));
    const create = renderApp('/talepler/yeni');
    expectOnlySelected('Yeni Talep Oluştur', 'page');
    create.unmount();

    const detail = renderApp('/talepler/TLP-2026-000001');
    expect(await screen.findByRole('heading', { level: 1 })).toBeInTheDocument();
    expectNoneSelected();
    detail.unmount();

    renderApp('/bildirimler');
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Bildirimler' }),
    ).toBeInTheDocument();
    expectNoneSelected();
  });
});
