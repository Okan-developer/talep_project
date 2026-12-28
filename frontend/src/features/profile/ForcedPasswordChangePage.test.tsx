import { screen, waitFor } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { ChangePasswordInput } from '@/shared/api/client';
import { renderApp } from '@/test/renderApp';
import {
  logoutUrl,
  passwordUrl,
  pendingUserWith,
  refreshFails,
  refreshReturns,
  server,
  userWith,
} from '@/test/server';
import { expectWaiting } from '@/test/waiting';

const pending = pendingUserWith(['Requester'], 'Yeni Kişi');
const changedUser = userWith(['Requester'], 'Yeni Kişi');
const INITIAL = 'Ab3dEf5hJk7mNp9q';
const current = () => screen.getByLabelText(/^Mevcut parola/);
const next = () => screen.getByLabelText(/^Yeni parola(?! \(tekrar\))/);
const confirmation = () => screen.getByLabelText(/^Yeni parola \(tekrar\)/);
const submit = () => screen.getByRole('button', { name: 'Parolayı değiştir' });
const waitForFocus = (element: HTMLElement) => waitFor(() => expect(element).toHaveFocus());

function problem(code: string, errors: Record<string, string[]>) {
  return HttpResponse.json(
    {
      status: 400,
      title: 'Geçersiz istek',
      detail: 'İstekteki bilgiler doğrulanamadı.',
      code,
      errors,
    },
    { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
  );
}

async function fill(
  user: ReturnType<typeof renderApp>['user'],
  nextPassword = 'kendi-yeni-parolam',
) {
  await user.type(current(), INITIAL);
  await user.type(next(), nextPassword);
  await user.type(confirmation(), nextPassword);
}

describe('ForcedPasswordChangePage (spec 0006, R-6)', () => {
  it('AC-6 / AC-11: shows the screen without the menu, with focus on the first field', async () => {
    renderApp('/parola-degistir', { user: pending });

    expect(
      screen.getByRole('heading', { level: 1, name: 'Parolanızı değiştirin' }),
    ).toBeInTheDocument();
    expect(
      screen.getByText('Hesabınız için verilen ilk parolayı değiştirmeniz gerekiyor.'),
    ).toBeInTheDocument();
    expect(screen.queryByRole('navigation')).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Taleplerim' })).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Çıkış yap' })).toBeInTheDocument();
    await waitForFocus(current());
  });

  it('AC-7: a change refreshes the session and goes to the home page with the role menu', async () => {
    const bodies: ChangePasswordInput[] = [];
    server.use(
      http.post(passwordUrl, async ({ request }) => {
        bodies.push((await request.json()) as ChangePasswordInput);
        return new HttpResponse(null, { status: 204 });
      }),
      refreshReturns(changedUser),
    );
    const { user, router } = renderApp('/parola-degistir', { user: pending });

    await fill(user);
    await user.click(submit());

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Genel Bakış' }),
    ).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/');
    expect(screen.getByRole('link', { name: 'Taleplerim' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Kullanıcı Yönetimi' })).not.toBeInTheDocument();
    expect(bodies).toEqual([
      {
        currentPassword: INITIAL,
        newPassword: 'kendi-yeni-parolam',
        newPasswordConfirmation: 'kendi-yeni-parolam',
      },
    ]);
  });

  it('AC-7: when the session cannot be refreshed after the change, the login screen says the session ended', async () => {
    server.use(
      http.post(passwordUrl, () => new HttpResponse(null, { status: 204 })),
      refreshFails(),
    );
    const { user, router } = renderApp('/parola-degistir', { user: pending });

    await fill(user);
    await user.click(submit());

    expect(await screen.findByRole('heading', { level: 1, name: 'Giriş yap' })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/giris');
  });

  it('AC-7: spec 0007 rules apply — client rules stop the form before any request', async () => {
    let calls = 0;
    server.use(
      http.post(passwordUrl, () => {
        calls += 1;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp('/parola-degistir', { user: pending });

    await user.type(current(), INITIAL);
    await user.type(next(), '123456789');
    await user.type(confirmation(), '123456780');
    await user.click(submit());

    expect(await screen.findByText('En az 10 karakter olmalıdır.')).toBeInTheDocument();
    expect(screen.getByText('Yeni parola ile tekrarı aynı değil.')).toBeInTheDocument();
    expect(calls).toBe(0);
  });

  it('AC-7: a new password equal to the initial one shows the server rule under its field', async () => {
    server.use(
      http.post(passwordUrl, () =>
        problem('same_password', {
          newPassword: ['Yeni parola mevcut paroladan farklı olmalıdır.'],
        }),
      ),
    );
    const { user } = renderApp('/parola-degistir', { user: pending });

    await fill(user, INITIAL);
    await user.click(submit());

    expect(
      await screen.findByText('Yeni parola mevcut paroladan farklı olmalıdır.'),
    ).toBeInTheDocument();
    expect(next()).toHaveValue(INITIAL);
  });

  it('AC-7 / AC-9: a wrong initial password or a lock empties only that field and focuses it', async () => {
    const answers = [
      problem('wrong_current_password', { currentPassword: ['Mevcut parola hatalı.'] }),
      problem('account_locked', {
        currentPassword: ['Hesap geçici olarak kilitlendi. 15 dakika sonra tekrar deneyin.'],
      }),
    ];
    server.use(http.post(passwordUrl, () => answers.shift()!));
    const { user } = renderApp('/parola-degistir', { user: pending });

    await fill(user);
    await user.click(submit());

    expect(await screen.findByText('Mevcut parola hatalı.')).toBeInTheDocument();
    expect(current()).toHaveValue('');
    expect(current()).toHaveFocus();
    expect(current()).toHaveAttribute('aria-invalid', 'true');
    expect(next()).toHaveValue('kendi-yeni-parolam');

    await user.type(current(), INITIAL);
    await user.click(submit());
    expect(
      await screen.findByText('Hesap geçici olarak kilitlendi. 15 dakika sonra tekrar deneyin.'),
    ).toBeInTheDocument();
    expect(current()).toHaveFocus();
  });

  it('AC-9: while sending the button is disabled and a double click sends one request; a server error keeps the values', async () => {
    let calls = 0;
    let release = () => {};
    const hold = new Promise<void>((resolve) => (release = resolve));
    server.use(
      http.post(passwordUrl, async () => {
        calls += 1;
        await hold; // B-43: no timing
        return new HttpResponse(null, { status: 500 });
      }),
    );
    const { user } = renderApp('/parola-degistir', { user: pending });

    await fill(user);
    await user.dblClick(submit());

    expectWaiting(screen.getByRole('button', { name: 'Parola değiştiriliyor…' })); // CB-1 (spec 0026)
    release();
    expect(
      await screen.findByText(
        'Parola değiştirilemedi. Sunucuya ulaşılamadı; lütfen tekrar deneyin.',
      ),
    ).toBeInTheDocument();
    expect(calls).toBe(1);
    expect(current()).toHaveValue(INITIAL);
    expect(next()).toHaveValue('kendi-yeni-parolam');
  });

  it('AC-6: "Çıkış yap" ends the session and shows the login screen', async () => {
    let loggedOut = false;
    server.use(
      http.post(logoutUrl, () => {
        loggedOut = true;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user, router } = renderApp('/parola-degistir', { user: pending });

    await user.click(screen.getByRole('button', { name: 'Çıkış yap' }));

    expect(await screen.findByRole('heading', { level: 1, name: 'Giriş yap' })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/giris');
    expect(loggedOut).toBe(true);
  });

  it('AC-11: keyboard only — labelled fields, the hint is described, Enter sends', async () => {
    server.use(
      http.post(passwordUrl, () => new HttpResponse(null, { status: 204 })),
      refreshReturns(changedUser),
    );
    const { user } = renderApp('/parola-degistir', { user: pending });

    await waitForFocus(current());
    expect(next()).toHaveAccessibleDescription('En az 10, en fazla 128 karakter.');
    await user.keyboard(INITIAL);
    await user.tab();
    expect(next()).toHaveFocus();
    await user.keyboard('kendi-yeni-parolam');
    await user.tab();
    expect(confirmation()).toHaveFocus();
    await user.keyboard('kendi-yeni-parolam{Enter}');

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Genel Bakış' }),
    ).toBeInTheDocument();
  });
});
