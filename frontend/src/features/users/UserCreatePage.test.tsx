import { screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it, vi } from 'vitest';
import { renderApp } from '@/test/renderApp';
import {
  adminUser,
  createdUser,
  server,
  userDetail,
  userSummaries,
  usersResponse,
  usersUrl,
  userUrl,
} from '@/test/server';
import { expectUsable, expectWaiting } from '@/test/waiting';

const path = '/yonetim/kullanicilar/yeni';
const password = createdUser().initialPassword;

function problem(status: number, body: object) {
  return HttpResponse.json(
    { status, ...body },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  );
}

/** Answers creates with <paramref name="answer"/> (default: 201) and records each body sent. */
function createServer(answer?: (body: Record<string, unknown>) => Response | Promise<Response>) {
  const sent: Record<string, unknown>[] = [];
  server.use(
    http.post(usersUrl, async ({ request }) => {
      const body = (await request.json()) as Record<string, unknown>;
      sent.push(body);
      return (answer?.(body) ?? HttpResponse.json(createdUser(), { status: 201 })) as Response;
    }),
  );
  return sent;
}

async function openPage() {
  const view = renderApp(path, { user: adminUser });
  await screen.findByRole('heading', { level: 1, name: 'Yeni Kullanıcı' });
  // the departments arrive before a choice is made
  await screen.findByRole('option', { name: 'Finans' });
  return view;
}

type View = Awaited<ReturnType<typeof openPage>>;

// Long values are pasted, not typed: typing 254 characters one by one takes about 4 s against vitest's
// 5 s timeout (spec 0006 VERIFY F-2).
async function enter(user: View['user'], field: HTMLElement, value: string) {
  await user.click(field);
  await user.paste(value);
}

// an e-mail field drops leading and trailing spaces from its value, as browsers do; the server trims too
async function fill(user: View['user'], email = '  Yeni.Kisi@demo.local ') {
  await user.type(screen.getByLabelText(/Ad soyad/), 'Yeni Kişi');
  await enter(user, screen.getByLabelText(/E-posta/), email);
  await user.selectOptions(screen.getByLabelText(/Departman/), 'Finans');
  await user.click(screen.getByRole('checkbox', { name: 'Talep Sahibi' }));
  await user.click(screen.getByRole('checkbox', { name: 'Sistem Yöneticisi' }));
}

const submit = () => screen.getByRole('button', { name: /Oluştur/ });

function expectValuesKept() {
  expect(screen.getByLabelText(/Ad soyad/)).toHaveValue('Yeni Kişi');
  expect(screen.getByLabelText(/E-posta/)).toHaveValue('Yeni.Kisi@demo.local');
  expect(screen.getByLabelText(/Departman/)).toHaveValue('d-3');
  expect(screen.getByRole('checkbox', { name: 'Talep Sahibi' })).toBeChecked();
  expect(screen.getByRole('checkbox', { name: 'Sistem Yöneticisi' })).toBeChecked();
}

describe('UserCreatePage (spec 0006)', () => {
  it('AC-2: "Yeni Kullanıcı" on the list opens an empty form', async () => {
    server.use(usersResponse(userSummaries(1)));
    const { user, router } = renderApp('/yonetim/kullanicilar', { user: adminUser });

    await user.click(await screen.findByRole('link', { name: 'Yeni Kullanıcı' }));

    expect(router.state.location.pathname).toBe(path);
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Yeni Kullanıcı' }),
    ).toBeInTheDocument();
    expect(screen.getByLabelText(/Ad soyad/)).toHaveValue('');
    expect(screen.getByLabelText(/E-posta/)).toHaveValue('');
    expect(screen.getByLabelText(/Departman/)).toHaveValue('');
    for (const checkbox of screen.getAllByRole('checkbox')) expect(checkbox).not.toBeChecked();
  });

  it('AC-2 / AC-11: a create shows the result screen with focus on its heading, name, e-mail, password, Kopyala and the warning', async () => {
    const sent = createServer();
    const { user } = await openPage();

    await fill(user);
    await user.click(submit());

    const heading = await screen.findByRole('heading', { level: 1, name: 'Kullanıcı oluşturuldu' });
    expect(heading).toHaveFocus();
    expect(sent).toEqual([
      {
        fullName: 'Yeni Kişi',
        email: 'Yeni.Kisi@demo.local',
        departmentId: 'd-3',
        roles: ['Requester', 'Admin'],
      },
    ]);
    expect(screen.getByText('Yeni Kişi')).toBeInTheDocument();
    expect(screen.getByText('Yeni.Kisi@demo.local')).toBeInTheDocument();
    const shown = screen.getByRole('group', { name: 'İlk parola' });
    expect(shown).toHaveTextContent(password);
    // review 0006, I-2: the name is on the group, never on the `code` element itself
    expect(within(shown).getByText(password)).not.toHaveAttribute('aria-labelledby');
    expect(screen.getByRole('button', { name: 'Kopyala' })).toBeInTheDocument();
    expect(
      screen.getByText(
        'Bu parola bir daha gösterilmeyecek. Kullanıcıya iletmeden sayfadan ayrılmayın.',
      ),
    ).toBeInTheDocument();
  });

  it('AC-2: "Kullanıcıya git" opens the new user’s edit page', async () => {
    createServer();
    server.use(
      http.get(userUrl, () =>
        HttpResponse.json(
          userDetail({ id: 'u-new', fullName: 'Yeni Kişi', email: 'Yeni.Kisi@demo.local' }),
        ),
      ),
    );
    const { user, router } = await openPage();
    await fill(user);
    await user.click(submit());

    await user.click(await screen.findByRole('link', { name: 'Kullanıcıya git' }));

    expect(router.state.location.pathname).toBe('/yonetim/kullanicilar/u-new');
    expect(await screen.findByRole('heading', { level: 1, name: 'Yeni Kişi' })).toBeInTheDocument();
  });

  it('AC-3: after "Listeye dön" the password is nowhere on screen, and the address opens an empty form again', async () => {
    createServer();
    server.use(usersResponse(userSummaries(1)));
    const { user, router } = await openPage();
    await fill(user);
    await user.click(submit());
    await screen.findByRole('heading', { level: 1, name: 'Kullanıcı oluşturuldu' });

    await user.click(screen.getByRole('link', { name: 'Listeye dön' }));
    await screen.findByRole('table', { name: 'Kullanıcı Yönetimi' });
    expect(document.body).not.toHaveTextContent(password);

    await router.navigate(path);
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Yeni Kullanıcı' }),
    ).toBeInTheDocument();
    expect(screen.getByLabelText(/Ad soyad/)).toHaveValue('');
    expect(document.body).not.toHaveTextContent(password);
  });

  it('AC-4 / AC-11: empty fields are refused beside each field, linked to it, and nothing is sent', async () => {
    const sent = createServer();
    const { user } = await openPage();

    await user.click(submit());

    const name = screen.getByLabelText(/Ad soyad/);
    await waitFor(() => expect(name).toHaveAccessibleDescription('Bu alan zorunludur.'));
    expect(name).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByLabelText(/E-posta/)).toHaveAccessibleDescription('Bu alan zorunludur.');
    expect(screen.getByLabelText(/Departman/)).toHaveAccessibleDescription('Bu alan zorunludur.');
    expect(screen.getByRole('group', { name: /Roller/ })).toHaveAccessibleDescription(
      'En az bir rol seçin.',
    );
    expect(sent).toEqual([]);
  });

  it.each([
    ['A', 'En az 2 karakter olmalıdır.'],
    ['   ', 'Bu alan zorunludur.'],
    ['a'.repeat(101), 'En fazla 100 karakter olabilir.'],
  ])('AC-4: the name "%s" is refused', async (value, message) => {
    const sent = createServer();
    const { user } = await openPage();
    await fill(user);

    await user.clear(screen.getByLabelText(/Ad soyad/));
    await enter(user, screen.getByLabelText(/Ad soyad/), value);
    await user.click(submit());

    expect(await screen.findByText(message)).toBeInTheDocument();
    expect(sent).toEqual([]);
  });

  it.each([
    ['Ab', 'Ab'],
    ['ç'.repeat(100), 'ç'.repeat(100)],
  ])(
    'AC-4: a name of 2 or 100 characters (Turkish letters too) is sent',
    async (value, expected) => {
      const sent = createServer();
      const { user } = await openPage();
      await fill(user);

      await user.clear(screen.getByLabelText(/Ad soyad/));
      await enter(user, screen.getByLabelText(/Ad soyad/), value);
      await user.click(submit());

      await screen.findByRole('heading', { level: 1, name: 'Kullanıcı oluşturuldu' });
      expect(sent[0]?.fullName).toBe(expected);
    },
  );

  const local = (n: number) => 'a'.repeat(n);
  // 254 = 64 + 1 + 189: a local part and a domain with dots
  const domain = (n: number) => `${'b'.repeat(n - 6)}.local`;

  it.each([
    ['ahmet.demo.local', 'Geçerli bir e-posta adresi girin.'],
    ['ahmet@demo', 'Geçerli bir e-posta adresi girin.'],
    ['ah met@demo.local', 'Geçerli bir e-posta adresi girin.'],
    ['a@b@demo.local', 'Geçerli bir e-posta adresi girin.'],
    [`${local(64)}@${domain(190)}`, 'En fazla 254 karakter olabilir.'],
  ])('AC-4: the e-mail "%s" is refused', async (value, message) => {
    const sent = createServer();
    const { user } = await openPage();
    await fill(user, value);

    await user.click(submit());

    expect(await screen.findByText(message)).toBeInTheDocument();
    expect(screen.getByLabelText(/E-posta/)).toHaveValue(value);
    expect(sent).toEqual([]);
  });

  it('AC-4: an e-mail of 254 characters is sent', async () => {
    const email = `${local(64)}@${domain(189)}`;
    expect(email).toHaveLength(254);
    const sent = createServer();
    const { user } = await openPage();
    await fill(user, email);

    await user.click(submit());

    await screen.findByRole('heading', { level: 1, name: 'Kullanıcı oluşturuldu' });
    expect(sent[0]?.email).toBe(email);
  });

  it('AC-4: the server’s field errors show beside their fields, the first takes the focus, the values stay', async () => {
    createServer(() =>
      problem(400, {
        title: 'One or more validation errors occurred.',
        errors: {
          fullName: ['En az 2 karakter olmalıdır.'],
          roles: ['Bilinmeyen rol.'],
        },
      }),
    );
    const { user } = await openPage();
    await fill(user);

    await user.click(submit());

    const name = screen.getByLabelText(/Ad soyad/);
    await waitFor(() => expect(name).toHaveAccessibleDescription('En az 2 karakter olmalıdır.'));
    expect(name).toHaveFocus();
    expect(screen.getByRole('group', { name: /Roller/ })).toHaveAccessibleDescription(
      'Bilinmeyen rol.',
    );
    expectValuesKept();
  });

  it('AC-5: a taken e-mail says so beside the e-mail, and the values stay', async () => {
    createServer(() =>
      problem(400, {
        title: 'One or more validation errors occurred.',
        code: 'email_taken',
        errors: { email: ['Bu e-posta adresiyle bir kullanıcı zaten var.'] },
      }),
    );
    const { user } = await openPage();
    await fill(user);

    await user.click(submit());

    const email = screen.getByLabelText(/E-posta/);
    await waitFor(() =>
      expect(email).toHaveAccessibleDescription('Bu e-posta adresiyle bir kullanıcı zaten var.'),
    );
    expect(email).toHaveFocus();
    expect(
      screen.queryByRole('heading', { name: 'Kullanıcı oluşturuldu' }),
    ).not.toBeInTheDocument();
    expectValuesKept();
  });

  it('AC-9: while saving the button cannot be used, and a double click sends one create', async () => {
    let release!: () => void;
    const held = new Promise<void>((resolve) => (release = resolve));
    const sent = createServer(async () => {
      await held;
      return HttpResponse.json(createdUser(), { status: 201 });
    });
    const { user } = await openPage();
    await fill(user);

    await user.dblClick(submit());

    const button = await screen.findByRole('button', { name: 'Oluşturuluyor…' });
    expectWaiting(button); // CB-1 (spec 0026)
    await user.click(button);
    release();
    await screen.findByRole('heading', { level: 1, name: 'Kullanıcı oluşturuldu' });
    expect(sent).toHaveLength(1);
  });

  it.each([
    ['a server error', () => problem(500, { title: 'Internal Server Error' })],
    ['a network error', () => HttpResponse.error()],
  ])('AC-9: on %s a Turkish message shows and the values stay', async (_, answer) => {
    createServer(answer);
    const { user } = await openPage();
    await fill(user);

    await user.click(submit());

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Kullanıcı oluşturulamadı. Sunucuya ulaşılamadı; lütfen tekrar deneyin.',
    );
    expectValuesKept();
    expectUsable(submit());
  });

  it('a refusal (no longer an active Admin) shows the server’s message and the values stay', async () => {
    createServer(() =>
      problem(403, {
        title: 'İşlem yapılamadı',
        detail: 'Bu işlem için yetkiniz yok.',
        code: 'forbidden',
      }),
    );
    const { user } = await openPage();
    await fill(user);

    await user.click(submit());

    expect(await screen.findByRole('alert')).toHaveTextContent('Bu işlem için yetkiniz yok.');
    expectValuesKept();
  });

  it('AC-10: Kopyala puts the password on the clipboard and announces "Parola kopyalandı"', async () => {
    createServer();
    const { user } = await openPage();
    await fill(user);
    await user.click(submit());

    await user.click(await screen.findByRole('button', { name: 'Kopyala' }));

    expect(await screen.findByRole('status')).toHaveTextContent('Parola kopyalandı');
    expect(await navigator.clipboard.readText()).toBe(password);
  });

  it('AC-10: when the clipboard fails it says to copy by hand, and the password stays visible', async () => {
    createServer();
    const { user } = await openPage();
    await fill(user);
    await user.click(submit());
    await screen.findByRole('heading', { level: 1, name: 'Kullanıcı oluşturuldu' });
    vi.spyOn(navigator.clipboard, 'writeText').mockRejectedValue(new Error('denied'));

    await user.click(screen.getByRole('button', { name: 'Kopyala' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Parola kopyalanamadı, elle seçip kopyalayın',
    );
    expect(screen.getByLabelText('İlk parola')).toHaveTextContent(password);
    expect(screen.getByRole('status')).not.toHaveTextContent('Parola kopyalandı');
  });

  it('AC-11: the form and the result screen work with the keyboard alone', async () => {
    createServer();
    const { user } = await openPage();

    for (const label of [/Ad soyad/, /E-posta/, /Departman/])
      expect(screen.getByLabelText(label)).toBeVisible();
    screen.getByLabelText(/Ad soyad/).focus();
    await user.keyboard('Yeni Kişi');
    await user.tab();
    expect(screen.getByLabelText(/E-posta/)).toHaveFocus();
    await user.keyboard('yeni@demo.local');
    await user.tab();
    expect(screen.getByLabelText(/Departman/)).toHaveFocus();
    await user.selectOptions(screen.getByLabelText(/Departman/), 'Finans');
    await user.tab();
    expect(screen.getByRole('checkbox', { name: 'Talep Sahibi' })).toHaveFocus();
    await user.keyboard(' ');
    screen.getByRole('button', { name: 'Oluştur' }).focus();
    await user.keyboard('{Enter}');

    const heading = await screen.findByRole('heading', { level: 1, name: 'Kullanıcı oluşturuldu' });
    expect(heading).toHaveFocus();
    await user.tab();
    expect(screen.getByRole('button', { name: 'Kopyala' })).toHaveFocus();
    await user.keyboard('{Enter}');
    expect(await screen.findByRole('status')).toHaveTextContent('Parola kopyalandı');
    const links = within(document.body).getAllByRole('link', {
      name: /Kullanıcıya git|Listeye dön/,
    });
    expect(links).toHaveLength(2);
  });
});
