import { screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { RequestDetail } from '@/shared/api/client';
import { gate } from '@/test/gate';
import { renderApp } from '@/test/renderApp';
import { claimUrl, requestDetail, requestUrl, server, userWith } from '@/test/server';

const path = '/talepler/TLP-2026-000001';
const ayse = userWith(['SoftwareStaff'], 'Ayşe Yılmaz');

/**
 * A server holding one forwarded, unassigned request the user may claim. A claim answers with the request assigned
 * to the user, unless `answer` says otherwise; every claim body is kept.
 */
function scene(
  options: {
    detail?: Partial<RequestDetail>;
    answer?: () => Response | undefined;
    /** The claim answers only once this settles, so a second press surely comes in meanwhile (no timing). */
    hold?: Promise<void>;
  } = {},
) {
  const calls = { claim: [] as { version: number }[] };
  let current = requestDetail({ canClaim: true, ...options.detail });
  const set = (next: RequestDetail) => {
    current = next;
  };
  server.use(
    http.get(requestUrl, () => HttpResponse.json(current)),
    http.post(claimUrl, async ({ request }) => {
      calls.claim.push((await request.json()) as { version: number });
      if (options.hold) await options.hold;
      const custom = options.answer?.();
      if (custom) return custom;
      current = {
        ...current,
        status: 'assigned',
        version: current.version + 1,
        assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
        canClaim: false,
        canStartWork: true,
        history: [
          ...current.history,
          {
            occurredAt: '2026-12-01T09:00:00Z',
            kind: 'assigned',
            actorName: 'Ayşe Yılmaz',
            status: 'assigned',
            assigneeName: 'Ayşe Yılmaz',
            previousAssigneeName: null,
          },
        ],
      };
      return HttpResponse.json(current);
    }),
  );
  return { calls, set };
}

const section = () => screen.getByRole('region', { name: 'Üstlenme' });
const value = (label: string) => screen.getByText(label, { selector: 'dt' }).nextElementSibling;
const problem = (status: number, body: object) =>
  HttpResponse.json(body, { status, headers: { 'Content-Type': 'application/problem+json' } });

describe('ClaimSection (spec 0020)', () => {
  it('AC-7: claim shown only when canClaim', async () => {
    scene({ detail: { canClaim: false } });
    renderApp(path, { user: ayse });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' }),
    ).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'Üstlenme' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Üstlen' })).not.toBeInTheDocument();
  });

  it('AC-7: claiming sends the version once and shows the assigned detail', async () => {
    let release = () => {};
    const { calls } = scene({ hold: new Promise<void>((resolve) => (release = resolve)) });
    const { user } = renderApp(path, { user: ayse });
    const claim = await within(await screen.findByRole('region', { name: 'Üstlenme' })).findByRole(
      'button',
      { name: 'Üstlen' },
    );

    await user.click(claim);
    const waiting = within(section()).getByRole('button', { name: 'Üstleniliyor…' });
    // spec 0025, CB-1: the pressed button keeps the focus, marked unavailable, while its request runs
    expect(waiting).toHaveAttribute('aria-disabled', 'true');
    expect(waiting).not.toBeDisabled(); // a disabled button would drop the focus
    expect(waiting).toHaveFocus();
    await user.click(waiting);
    release();

    const done = await within(section()).findByText('Talebi üstlendiniz');
    expect(done).toHaveFocus();
    expect(done.closest('[role="status"]')).not.toBeNull();
    expect(calls.claim).toEqual([{ version: 7 }]);
    expect(value('Durum')).toHaveTextContent('Atandı');
    expect(value('Atanan')).toHaveTextContent('Ayşe Yılmaz');
    expect(within(section()).queryByRole('button', { name: 'Üstlen' })).not.toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'İşlem' })).getByRole('button', {
        name: 'İşleme al',
      }),
    ).toBeInTheDocument();
  });

  // The claim may end before the page draws the claimed detail: for that moment the detail on screen still offers the
  // claim. A second press then must not send the old version again (AC-7; found by scripts/check under load).
  it('AC-7: once claimed, no claim button is offered even while the detail still offers it', async () => {
    const { calls } = scene({
      answer: () =>
        HttpResponse.json(
          requestDetail({
            canClaim: true,
            version: 8,
            assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
          }),
        ),
    });
    const { user } = renderApp(path, { user: ayse });
    await user.click(
      await within(await screen.findByRole('region', { name: 'Üstlenme' })).findByRole('button', {
        name: 'Üstlen',
      }),
    );

    expect(await within(section()).findByText('Talebi üstlendiniz')).toBeInTheDocument();
    expect(within(section()).queryByRole('button')).not.toBeInTheDocument();
    expect(calls.claim).toEqual([{ version: 7 }]);
  });

  it('AC-8: a refused claim is announced as an alert', async () => {
    const { set } = scene({
      answer: () => {
        set(requestDetail({ canClaim: true, version: 8, title: 'Yazıcı hâlâ çalışmıyor' }));
        return problem(409, {
          status: 409,
          title: 'Talep değişti',
          detail: 'Talep bu arada değişti. Güncel hâli gösteriliyor.',
          code: 'request_changed',
        });
      },
    });
    const { user } = renderApp(path, { user: ayse });
    await user.click(await screen.findByRole('button', { name: 'Üstlen' }));

    const message = await within(section()).findByText(
      'Talep bu arada değişti. Güncel hâli gösteriliyor.',
    );
    expect(message).toHaveFocus();
    expect(message.closest('[role="alert"]')).not.toBeNull();
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Yazıcı hâlâ çalışmıyor' }),
    ).toBeInTheDocument();
    expect(value('Durum')).toHaveTextContent('Birime İletildi');
  });

  it('AC-8: the claim button is reachable by keyboard by its name', async () => {
    const { calls } = scene();
    const { user } = renderApp(path, { user: ayse });
    const claim = await screen.findByRole('button', { name: 'Üstlen' });

    for (let i = 0; i < 50 && document.activeElement !== claim; i++) await user.tab();
    expect(claim).toHaveFocus();
    await user.keyboard('{Enter}');

    await within(section()).findByText('Talebi üstlendiniz');
    expect(calls.claim).toHaveLength(1);
  });

  it('unreachable server: a Turkish error whose retry button takes the focus and sends again', async () => {
    let down = true;
    const { calls } = scene({ answer: () => (down ? HttpResponse.error() : undefined) });
    const { user } = renderApp(path, { user: ayse });
    await user.click(await screen.findByRole('button', { name: 'Üstlen' }));

    expect(await within(section()).findByRole('alert')).toHaveTextContent(
      'Talep üstlenilemedi. Sunucuya şu anda ulaşılamıyor.',
    );
    const retry = within(section()).getByRole('button', { name: 'Tekrar dene' });
    expect(retry).toHaveFocus();

    down = false;
    await user.keyboard('{Enter}');
    await within(section()).findByText('Talebi üstlendiniz');
    await waitFor(() => expect(calls.claim).toHaveLength(2));
  });

  it('CB-3 (spec 0025): a retry keeps the focus while it runs', async () => {
    let down = true;
    const held = gate();
    const { calls } = scene({
      hold: held.hold,
      answer: () => (down ? HttpResponse.error() : undefined),
    });
    const { user } = renderApp(path, { user: ayse });
    await user.click(await screen.findByRole('button', { name: 'Üstlen' }));
    expect(await within(section()).findByRole('alert')).toHaveTextContent(
      'Talep üstlenilemedi. Sunucuya şu anda ulaşılamıyor.',
    );
    const retry = within(section()).getByRole('button', { name: 'Tekrar dene' });
    expect(retry).toHaveFocus();

    down = false;
    held.close();
    await user.keyboard('{Enter}');
    expect(retry).toHaveAttribute('aria-disabled', 'true');
    expect(retry).not.toBeDisabled(); // a disabled button would drop the focus
    expect(retry).toHaveFocus();
    held.open();

    expect(await within(section()).findByText('Talebi üstlendiniz')).toHaveFocus();
    expect(calls.claim).toHaveLength(2);
  });
});
