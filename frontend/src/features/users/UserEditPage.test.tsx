import { screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { UserDetail } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { renderApp } from '@/test/renderApp';
import {
  activateUrl,
  adminUser,
  deactivateUrl,
  server,
  userDetail,
  userSummaries,
  usersResponse,
  userUrl,
} from '@/test/server';
import { expectUsable, expectWaiting } from '@/test/waiting';

const path = '/yonetim/kullanicilar/u-1';

function problem(status: number, body: object) {
  return HttpResponse.json(
    { status, ...body },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  );
}

/** Serves the user and records each write body. */
function userServer(
  user: UserDetail = userDetail(),
  answer?: (body: Record<string, unknown>) => Response,
) {
  const writes: Record<string, unknown>[] = [];
  server.use(
    http.get(userUrl, () => HttpResponse.json(user)),
    http.put(userUrl, async ({ request }) => {
      const body = (await request.json()) as Record<string, unknown>;
      writes.push(body);
      return (
        answer?.(body) ??
        HttpResponse.json({
          ...user,
          fullName: String(body.fullName).trim(),
          departmentId: String(body.departmentId),
          departmentName: 'Finans',
          roles: body.roles as string[],
          version: 'v2',
        })
      );
    }),
  );
  return writes;
}

async function openPage() {
  const view = renderApp(path, { user: adminUser });
  await screen.findByRole('heading', { level: 1, name: 'Ayşe Yılmaz' });
  return view;
}

describe('UserEditPage (spec 0005)', () => {
  it('AC-4: a saved edit says "Kullanıcı güncellendi"; the e-mail cannot be edited', async () => {
    const writes = userServer();
    const { user } = await openPage();

    const email = screen.getByLabelText('E-posta');
    expect(email).toHaveValue('ayse@demo.local');
    expect(email).toHaveAttribute('readonly');
    expect(email).toHaveAccessibleDescription('E-posta değiştirilemez.');

    await user.clear(screen.getByLabelText(/Ad soyad/));
    await user.type(screen.getByLabelText(/Ad soyad/), 'Ayşe Demir');
    await user.selectOptions(screen.getByLabelText(/Departman/), 'Finans');
    await user.click(screen.getByRole('checkbox', { name: 'BT Birim Yöneticisi' }));
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    expect(await screen.findByRole('status')).toHaveTextContent('Kullanıcı güncellendi');
    expect(writes).toEqual([
      {
        fullName: 'Ayşe Demir',
        departmentId: 'd-3',
        roles: ['Requester', 'ItUnitManager'],
        version: 'v1',
      },
    ]);
    expect(screen.getByRole('heading', { level: 1, name: 'Ayşe Demir' })).toBeInTheDocument();
    expect(screen.getByRole('checkbox', { name: 'BT Birim Yöneticisi' })).toBeChecked();
  });

  it.each([
    ['', 'Bu alan zorunludur.'],
    ['   ', 'Bu alan zorunludur.'],
    ['A', 'En az 2 karakter olmalıdır.'],
    ['a'.repeat(101), 'En fazla 100 karakter olabilir.'],
  ])(
    'AC-5: the name "%s" shows its Turkish error by the field and sends nothing',
    async (name, message) => {
      const writes = userServer();
      const { user } = await openPage();

      await user.clear(screen.getByLabelText(/Ad soyad/));
      if (name) await user.type(screen.getByLabelText(/Ad soyad/), name);
      await user.click(screen.getByRole('button', { name: 'Kaydet' }));

      const field = screen.getByLabelText(/Ad soyad/);
      expect(await screen.findByText(message)).toHaveAttribute('role', 'alert');
      expect(field).toHaveAccessibleDescription(message);
      expect(field).toHaveValue(name);
      expect(writes).toEqual([]);
    },
  );

  it('AC-5: no role is refused by the roles, and nothing is sent', async () => {
    const writes = userServer();
    const { user } = await openPage();

    await user.click(screen.getByRole('checkbox', { name: 'Talep Sahibi' }));
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    const group = screen.getByRole('group', { name: /Roller/ });
    expect(await within(group).findByRole('alert')).toHaveTextContent('En az bir rol seçin.');
    expect(group).toHaveAccessibleDescription('En az bir rol seçin.');
    expect(writes).toEqual([]);
  });

  it('AC-5: a field error from the server shows by its field and keeps the values', async () => {
    userServer(userDetail(), () =>
      problem(400, {
        code: 'validation_failed',
        errors: { departmentId: ['Geçerli bir seçim yapın.'] },
      }),
    );
    const { user } = await openPage();

    await user.clear(screen.getByLabelText(/Ad soyad/));
    await user.type(screen.getByLabelText(/Ad soyad/), 'Ayşe Demir');
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    expect(await screen.findByText('Geçerli bir seçim yapın.')).toBeInTheDocument();
    expect(screen.getByLabelText(/Departman/)).toHaveAccessibleDescription(
      'Geçerli bir seçim yapın.',
    );
    expect(screen.getByLabelText(/Ad soyad/)).toHaveValue('Ayşe Demir');
  });

  it.each([
    ['AC-12', 409, 'Bu kullanıcı siz düzenlerken değiştirildi. Sayfayı yenileyip tekrar deneyin.'],
    ['AC-8', 409, 'Sistemde en az bir aktif Sistem Yöneticisi kalmalıdır.'],
    ['M-1', 403, 'Bu işlem için yetkiniz yok.'],
  ])(
    '%s: a refused save shows the server message and keeps the entered values',
    async (_, status, message) => {
      userServer(userDetail({ roles: ['Admin'] }), () =>
        problem(status, { code: 'x', detail: message }),
      );
      const { user } = await openPage();

      await user.click(screen.getByRole('checkbox', { name: 'Sistem Yöneticisi' }));
      await user.click(screen.getByRole('checkbox', { name: 'Talep Sahibi' }));
      await user.clear(screen.getByLabelText(/Ad soyad/));
      await user.type(screen.getByLabelText(/Ad soyad/), 'Ayşe Kaya');
      await user.click(screen.getByRole('button', { name: 'Kaydet' }));

      expect(await screen.findByRole('alert')).toHaveTextContent(message);
      expect(screen.getByLabelText(/Ad soyad/)).toHaveValue('Ayşe Kaya');
      expect(screen.getByRole('checkbox', { name: 'Sistem Yöneticisi' })).not.toBeChecked();
      expect(screen.getByRole('checkbox', { name: 'Talep Sahibi' })).toBeChecked();
    },
  );

  it('AC-10: while saving the button waits and a double click saves once; a server error keeps the values', async () => {
    let release!: () => void;
    const gate = new Promise<void>((resolve) => (release = resolve));
    let puts = 0;
    server.use(
      http.get(userUrl, () => HttpResponse.json(userDetail())),
      http.put(userUrl, async () => {
        puts += 1;
        await gate;
        return new HttpResponse(null, { status: 500 });
      }),
    );
    const { user } = await openPage();
    await user.clear(screen.getByLabelText(/Ad soyad/));
    await user.type(screen.getByLabelText(/Ad soyad/), 'Ayşe Demir');

    await user.dblClick(screen.getByRole('button', { name: 'Kaydet' }));
    expectWaiting(await screen.findByRole('button', { name: 'Kaydediliyor…' })); // CB-1 (spec 0026)
    release();

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Kullanıcı kaydedilemedi. Lütfen tekrar deneyin.',
    );
    expect(puts).toBe(1);
    expect(screen.getByLabelText(/Ad soyad/)).toHaveValue('Ayşe Demir');
  });

  it('AC-12: reopening a user shows the server’s current values and saves with their version, not a cached one', async () => {
    let current = userDetail();
    const versions: unknown[] = [];
    server.use(
      usersResponse([{ ...userSummaries(1)[0]!, id: 'u-1', fullName: 'Ayşe Yılmaz' }]),
      http.get(userUrl, () => HttpResponse.json(current)),
      http.put(userUrl, async ({ request }) => {
        const body = (await request.json()) as { version: string };
        versions.push(body.version);
        return HttpResponse.json({ ...current, version: 'v3' });
      }),
    );
    const { user } = await openPage();
    await user.click(screen.getByRole('link', { name: 'Kullanıcı listesine dön' }));

    // another administrator changes the user meanwhile
    current = userDetail({ fullName: 'Ayşe Demir', version: 'v2' });
    await user.click(await screen.findByRole('link', { name: 'Ayşe Yılmaz' }));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Ayşe Demir' }),
    ).toBeInTheDocument();
    expect(screen.getByLabelText(/Ad soyad/)).toHaveValue('Ayşe Demir');
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));
    await screen.findByText('Kullanıcı güncellendi');
    expect(versions).toEqual(['v2']);
  });

  it('AC-12: after its own save the page writes with the new version: a second save and a deactivation', async () => {
    const writes = userServer();
    const deactivations: unknown[] = [];
    server.use(
      http.post(deactivateUrl, async ({ request }) => {
        deactivations.push(await request.json());
        return HttpResponse.json(userDetail({ isActive: false, version: 'v3' }));
      }),
    );
    const { user } = await openPage();

    await user.click(screen.getByRole('button', { name: 'Kaydet' }));
    await screen.findByText('Kullanıcı güncellendi');
    await user.type(screen.getByLabelText(/Ad soyad/), 'x');
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));
    await waitFor(() => expect(writes).toHaveLength(2));
    await user.click(screen.getByRole('button', { name: 'Pasifleştir' }));
    await user.click(
      within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Pasifleştir' }),
    );

    await screen.findByText('Kullanıcı pasifleştirildi');
    expect(writes.map((w) => w.version)).toEqual(['v1', 'v2']);
    expect(deactivations).toEqual([{ version: 'v2' }]);
  });

  it('AC-10: shows loading, then a Turkish error whose retry recovers', async () => {
    server.use(http.get(userUrl, () => HttpResponse.error()));
    const { user } = renderApp(path, { user: adminUser });

    expect(screen.getByRole('status', { name: 'Kullanıcı yükleniyor' })).toBeInTheDocument();
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Kullanıcı alınamadı. Sunucuya şu anda ulaşılamıyor.');

    server.use(http.get(userUrl, () => HttpResponse.json(userDetail())));
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Ayşe Yılmaz' }),
    ).toBeInTheDocument();
  });

  it('AC-10: an unknown user says "Kullanıcı bulunamadı" with a way back to the list', async () => {
    server.use(
      http.get(userUrl, () =>
        problem(404, { code: 'user_not_found', detail: 'Kullanıcı bulunamadı.' }),
      ),
    );
    const { user, router } = renderApp('/yonetim/kullanicilar/abc?rol=Admin', { user: adminUser });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Kullanıcı bulunamadı' }),
    ).toBeInTheDocument();
    await user.click(screen.getByRole('link', { name: 'Kullanıcı listesine dön' }));

    expect(router.state.location.pathname).toBe('/yonetim/kullanicilar');
    expect(router.state.location.search).toBe('?rol=Admin');
  });

  it('AC-3 (spec 0022): "Kullanıcı bulunamadı" has one heading, its description and the way back', async () => {
    server.use(
      http.get(userUrl, () =>
        problem(404, { code: 'user_not_found', detail: 'Kullanıcı bulunamadı.' }),
      ),
    );
    renderApp('/yonetim/kullanicilar/abc', { user: adminUser });

    await screen.findByRole('heading', { level: 1, name: 'Kullanıcı bulunamadı' });
    expect(screen.getAllByRole('heading', { name: 'Kullanıcı bulunamadı' })).toHaveLength(1);
    expect(screen.getByText(tr.users.edit.notFoundDescription)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Kullanıcı listesine dön' })).toBeInTheDocument();
  });

  it('AC-7 / AC-11: "Vazgeç" changes nothing; the dialog takes the focus, Esc closes it, the focus returns', async () => {
    let posts = 0;
    userServer();
    server.use(http.post(deactivateUrl, () => ((posts += 1), HttpResponse.json(userDetail()))));
    const { user } = await openPage();
    const trigger = screen.getByRole('button', { name: 'Pasifleştir' });

    await user.click(trigger);
    const dialog = await screen.findByRole('alertdialog', { name: 'Kullanıcıyı pasifleştir' });
    expect(dialog).toHaveTextContent('Ayşe Yılmaz pasifleştirilsin mi?');
    expect(dialog).toContainElement(document.activeElement as HTMLElement);
    await user.tab();
    await user.tab();
    await user.tab();
    expect(dialog).toContainElement(document.activeElement as HTMLElement);
    await user.click(within(dialog).getByRole('button', { name: 'Vazgeç' }));
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(trigger).toHaveFocus();

    await user.keyboard('{Enter}');
    expect(await screen.findByRole('alertdialog')).toBeInTheDocument();
    await user.keyboard('{Escape}');
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(trigger).toHaveFocus();
    expect(posts).toBe(0);
    expect(screen.getByRole('heading', { level: 2 })).toHaveTextContent('Durum: Aktif');
  });

  it('AC-7 / AC-10: confirming deactivates with the opened version, once, and offers "Etkinleştir"', async () => {
    let release!: () => void;
    const gate = new Promise<void>((resolve) => (release = resolve));
    const bodies: unknown[] = [];
    userServer();
    server.use(
      http.post(deactivateUrl, async ({ request }) => {
        bodies.push(await request.json());
        await gate;
        return HttpResponse.json(userDetail({ isActive: false, version: 'v2' }));
      }),
    );
    const { user } = await openPage();

    await user.click(screen.getByRole('button', { name: 'Pasifleştir' }));
    const dialog = await screen.findByRole('alertdialog');
    await user.dblClick(within(dialog).getByRole('button', { name: 'Pasifleştir' }));
    expectWaiting(within(dialog).getByRole('button', { name: 'İşleniyor…' })); // CB-3 (spec 0026)
    expectWaiting(within(dialog).getByRole('button', { name: 'Vazgeç' }), { focused: false });
    await user.keyboard('{Escape}'); // G2: the dialog stays while it works
    await user.click(within(dialog).getByRole('button', { name: 'Vazgeç' }));
    expect(screen.getByRole('alertdialog')).toBeInTheDocument();
    release();

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(bodies).toEqual([{ version: 'v1' }]);
    expect(screen.getByRole('status')).toHaveTextContent('Kullanıcı pasifleştirildi');
    expect(screen.getByRole('heading', { level: 2 })).toHaveTextContent('Durum: Pasif');
    expect(screen.getByRole('button', { name: 'Etkinleştir' })).toHaveFocus();
  });

  it('AC-8: a refused deactivation shows the message inside the dialog and changes nothing', async () => {
    userServer();
    server.use(
      http.post(deactivateUrl, () =>
        problem(409, {
          code: 'cannot_deactivate_self',
          detail: 'Kendi hesabınızı pasifleştiremezsiniz.',
        }),
      ),
    );
    const { user } = await openPage();

    await user.click(screen.getByRole('button', { name: 'Pasifleştir' }));
    const dialog = await screen.findByRole('alertdialog');
    await user.click(within(dialog).getByRole('button', { name: 'Pasifleştir' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent(
      'Kendi hesabınızı pasifleştiremezsiniz.',
    );
    expectUsable(within(dialog).getByRole('button', { name: 'Pasifleştir' }));
  });

  it('AC-7: a deactivated user is reactivated through the same dialog', async () => {
    const bodies: unknown[] = [];
    userServer(userDetail({ isActive: false }));
    server.use(
      http.post(activateUrl, async ({ request }) => {
        bodies.push(await request.json());
        return HttpResponse.json(userDetail({ isActive: true, version: 'v2' }));
      }),
    );
    const { user } = await openPage();

    await user.click(screen.getByRole('button', { name: 'Etkinleştir' }));
    const dialog = await screen.findByRole('alertdialog', { name: 'Kullanıcıyı etkinleştir' });
    await user.click(within(dialog).getByRole('button', { name: 'Etkinleştir' }));

    expect(await screen.findByText('Kullanıcı etkinleştirildi')).toBeInTheDocument();
    expect(bodies).toEqual([{ version: 'v1' }]);
    expect(screen.getByRole('heading', { level: 2 })).toHaveTextContent('Durum: Aktif');
  });
});
