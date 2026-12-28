import { screen, within } from '@testing-library/react';
import { delay, http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { ChangePasswordInput } from '@/shared/api/client';
import { renderApp } from '@/test/renderApp';
import { passwordUrl, profileUrl, requesterProfile, server, userWith } from '@/test/server';
import { expectWaiting } from '@/test/waiting';

const requester = userWith(['Requester'], 'Talep Sahibi');
const current = () => screen.getByLabelText(/^Mevcut parola/);
const next = () => screen.getByLabelText(/^Yeni parola(?! \(tekrar\))/);
const confirmation = () => screen.getByLabelText(/^Yeni parola \(tekrar\)/);
const submit = () => screen.getByRole('button', { name: 'Parolayı değiştir' });

function validationProblem(code: string, errors: Record<string, string[]>) {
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

/** Records each POST body and answers with `answer`. */
function passwordAnswers(
  answer: () => Response | Promise<Response>,
  bodies: ChangePasswordInput[] = [],
) {
  server.use(
    http.post(passwordUrl, async ({ request }) => {
      bodies.push((await request.json()) as ChangePasswordInput);
      return answer();
    }),
  );
  return bodies;
}

async function fill(
  user: ReturnType<typeof renderApp>['user'],
  values = { current: 'Demo.2026!', next: 'yepyeni-parola', confirmation: 'yepyeni-parola' },
) {
  if (values.current) await user.type(current(), values.current);
  if (values.next) await user.type(next(), values.next);
  if (values.confirmation) await user.type(confirmation(), values.confirmation);
}

describe('ProfilePage (spec 0007)', () => {
  it('AC-3: shows the account read only, with the Turkish role name', async () => {
    renderApp('/profil', { user: requester });

    expect(screen.getByRole('heading', { level: 1, name: 'Profil' })).toBeInTheDocument();
    const account = (await screen.findByText('talep.sahibi@demo.local')).closest('dl')!;
    const rows = within(account);
    expect(rows.getByText('Talep Sahibi')).toBeInTheDocument();
    expect(rows.getByText('Muhasebe')).toBeInTheDocument();
    expect(rows.getByText('Standart Kullanıcı (Talep Sahibi)')).toBeInTheDocument();
    expect(within(account).queryByRole('textbox')).not.toBeInTheDocument();
    expect(within(account).queryByRole('button')).not.toBeInTheDocument();
  });

  it('AC-3: shows the current record each time the page opens (G1)', async () => {
    const first = renderApp('/profil', { user: requester });
    expect(await screen.findByText('Talep Sahibi', { selector: 'dd' })).toBeInTheDocument();
    first.unmount();

    server.use(
      http.get(profileUrl, () => HttpResponse.json({ ...requesterProfile, fullName: 'Yeni Ad' })),
    );
    renderApp('/profil', { user: requester });
    expect(await screen.findByText('Yeni Ad', { selector: 'dd' })).toBeInTheDocument();
  });

  it('AC-9: while loading a status shows; on failure a Turkish error and "Tekrar dene" that works', async () => {
    let calls = 0;
    server.use(
      http.get(profileUrl, async () => {
        calls += 1;
        await delay(50);
        return calls === 1 ? HttpResponse.error() : HttpResponse.json(requesterProfile);
      }),
    );
    const { user } = renderApp('/profil', { user: requester });

    expect(screen.getByRole('status', { name: 'Hesap bilgileri yükleniyor' })).toBeInTheDocument();
    expect(
      await screen.findByText('Hesap bilgileri alınamadı. Sunucuya şu anda ulaşılamıyor.'),
    ).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Tekrar dene' }));
    expect(await screen.findByText('talep.sahibi@demo.local')).toBeInTheDocument();
  });

  it('AC-4: a successful change says so, announced, and empties every field', async () => {
    const bodies = passwordAnswers(() => new HttpResponse(null, { status: 204 }));
    const { user } = renderApp('/profil', { user: requester });

    await fill(user);
    await user.click(submit());

    expect(await screen.findByText('Parolanız değiştirildi.')).toBeInTheDocument();
    expect(screen.getByText('Parolanız değiştirildi.').closest('[role="status"]')).not.toBeNull();
    expect(bodies).toEqual([
      {
        currentPassword: 'Demo.2026!',
        newPassword: 'yepyeni-parola',
        newPasswordConfirmation: 'yepyeni-parola',
      },
    ]);
    expect(current()).toHaveValue('');
    expect(next()).toHaveValue('');
    expect(confirmation()).toHaveValue('');
  });

  it('AC-5: field rules stop the form before any request, with Turkish messages under the fields', async () => {
    const bodies = passwordAnswers(() => new HttpResponse(null, { status: 204 }));
    const { user } = renderApp('/profil', { user: requester });

    await user.click(submit());
    expect(within(current().parentElement!).getByRole('alert')).toHaveTextContent(
      'Bu alan zorunludur.',
    );

    await fill(user, { current: 'Demo.2026!', next: 'kisa', confirmation: 'baska' });
    await user.click(submit());
    expect(await screen.findByText('En az 10 karakter olmalıdır.')).toBeInTheDocument();
    expect(next()).toHaveAttribute('aria-invalid', 'true');
    expect(next().getAttribute('aria-describedby')).toContain('profile-new-password-error');
    expect(bodies).toHaveLength(0);
    expect(next()).toHaveValue('kisa'); // values stay (R-5a)
  });

  it('AC-5: a server rule ("same as current") shows under its field and keeps the values', async () => {
    passwordAnswers(() =>
      validationProblem('same_password', {
        newPassword: ['Yeni parola mevcut paroladan farklı olmalıdır.'],
      }),
    );
    const { user } = renderApp('/profil', { user: requester });

    await fill(user);
    await user.click(submit());

    expect(
      await screen.findByText('Yeni parola mevcut paroladan farklı olmalıdır.'),
    ).toBeInTheDocument();
    expect(current()).toHaveValue('Demo.2026!');
    expect(next()).toHaveFocus();
  });

  it.each([
    ['wrong_current_password', 'Mevcut parola hatalı.'],
    ['account_locked', 'Hesap geçici olarak kilitlendi. 15 dakika sonra tekrar deneyin.'],
  ])(
    'AC-6: %s empties only the current password and puts focus there (R-5a)',
    async (code, message) => {
      passwordAnswers(() => validationProblem(code, { currentPassword: [message] }));
      const { user } = renderApp('/profil', { user: requester });

      await fill(user);
      await user.click(submit());

      expect(await screen.findByText(message)).toBeInTheDocument();
      expect(current()).toHaveValue('');
      expect(current()).toHaveFocus();
      expect(next()).toHaveValue('yepyeni-parola');
      expect(confirmation()).toHaveValue('yepyeni-parola');
    },
  );

  it('AC-9: while sending the button is disabled and a double click sends one request', async () => {
    let release = () => {};
    const hold = new Promise<void>((resolve) => (release = resolve));
    const bodies = passwordAnswers(async () => {
      await hold; // B-43: no timing
      return new HttpResponse(null, { status: 204 });
    });
    const { user } = renderApp('/profil', { user: requester });

    await fill(user);
    await user.dblClick(submit());

    expectWaiting(screen.getByRole('button', { name: 'Parola değiştiriliyor…' })); // CB-1 (spec 0026)
    release();
    expect(await screen.findByText('Parolanız değiştirildi.')).toBeInTheDocument();
    expect(bodies).toHaveLength(1);
  });

  it('AC-9: a network error shows a Turkish message, keeps the values and can be sent again', async () => {
    let calls = 0;
    passwordAnswers(() => {
      calls += 1;
      return calls === 1 ? HttpResponse.error() : new HttpResponse(null, { status: 204 });
    });
    const { user } = renderApp('/profil', { user: requester });

    await fill(user);
    await user.click(submit());

    expect(
      await screen.findByText(
        'Parola değiştirilemedi. Sunucuya ulaşılamadı; lütfen tekrar deneyin.',
      ),
    ).toBeInTheDocument();
    expect(current()).toHaveValue('Demo.2026!');
    expect(next()).toHaveValue('yepyeni-parola');

    await user.click(submit());
    expect(await screen.findByText('Parolanız değiştirildi.')).toBeInTheDocument();
  });

  it('AC-9: a server error (500) shows the general message, keeps the values and can be sent again', async () => {
    // Review round 1, F-3: a problem response that is not a 400 is never read as field errors.
    let calls = 0;
    passwordAnswers(() => {
      calls += 1;
      return calls === 1
        ? HttpResponse.json(
            { status: 500, title: 'Beklenmeyen hata', errors: { newPassword: ['sızmamalı'] } },
            { status: 500, headers: { 'Content-Type': 'application/problem+json' } },
          )
        : new HttpResponse(null, { status: 204 });
    });
    const { user } = renderApp('/profil', { user: requester });

    await fill(user);
    await user.click(submit());

    expect(
      await screen.findByText(
        'Parola değiştirilemedi. Sunucuya ulaşılamadı; lütfen tekrar deneyin.',
      ),
    ).toBeInTheDocument();
    expect(screen.queryByText('sızmamalı')).not.toBeInTheDocument();
    expect(current()).toHaveValue('Demo.2026!');
    expect(next()).toHaveValue('yepyeni-parola');
    expect(confirmation()).toHaveValue('yepyeni-parola');

    await user.click(submit());
    expect(await screen.findByText('Parolanız değiştirildi.')).toBeInTheDocument();
  });

  it('AC-9: a refusal naming no field of the form shows the general message, never nothing', async () => {
    // Review round 1, I-5.
    passwordAnswers(() => validationProblem('validation_failed', { body: ['Geçersiz gövde.'] }));
    const { user } = renderApp('/profil', { user: requester });

    await fill(user);
    await user.click(submit());

    expect(
      await screen.findByText(
        'Parola değiştirilemedi. Sunucuya ulaşılamadı; lütfen tekrar deneyin.',
      ),
    ).toBeInTheDocument();
    expect(current()).toHaveValue('Demo.2026!');
  });

  it('AC-10: keyboard only — labelled fields, password-manager hints, Enter sends', async () => {
    const bodies = passwordAnswers(() => new HttpResponse(null, { status: 204 }));
    const { user } = renderApp('/profil', { user: requester });

    expect(current()).toHaveAttribute('autocomplete', 'current-password');
    expect(next()).toHaveAttribute('autocomplete', 'new-password');
    expect(confirmation()).toHaveAttribute('autocomplete', 'new-password');
    for (const field of [current(), next(), confirmation()]) {
      expect(field).toHaveAttribute('type', 'password');
      expect(field).toHaveAttribute('aria-required', 'true');
    }

    current().focus();
    await user.keyboard('Demo.2026!');
    await user.tab();
    expect(next()).toHaveFocus();
    await user.keyboard('yepyeni-parola');
    await user.tab();
    expect(confirmation()).toHaveFocus();
    await user.keyboard('yepyeni-parola{Enter}');

    expect(await screen.findByText('Parolanız değiştirildi.')).toBeInTheDocument();
    expect(bodies).toHaveLength(1);
  });
});
