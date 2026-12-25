import { screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { RequestDetail } from '@/shared/api/client';
import { gate } from '@/test/gate';
import { renderApp } from '@/test/renderApp';
import {
  changeStatusUrl,
  releaseUrl,
  requestDetail,
  requestUrl,
  server,
  userWith,
} from '@/test/server';

const path = '/talepler/TLP-2026-000001';
const ayse = userWith(['SoftwareStaff'], 'Ayşe Yılmaz');
const assigned: Partial<RequestDetail> = {
  status: 'assigned',
  assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
  canStartWork: true,
};

type Body = { status: 'inProgress' | 'completed'; version: number; resolutionNote?: string };

/**
 * A server holding one request assigned to the user. A status change answers with the request moved on, unless
 * `answer` says otherwise; every call is counted.
 */
function scene(
  options: {
    detail?: Partial<RequestDetail>;
    answer?: (body: Body) => Response | undefined;
    /** The answer waits until this settles, so a second press surely comes in meanwhile (no timing; B-43). */
    hold?: Promise<void>;
  } = {},
) {
  const calls = { detail: 0, change: [] as Body[] };
  let current = requestDetail({ ...assigned, ...options.detail });
  const set = (next: RequestDetail) => {
    current = next;
  };
  server.use(
    http.get(requestUrl, () => {
      calls.detail += 1;
      return HttpResponse.json(current);
    }),
    http.post(changeStatusUrl, async ({ request }) => {
      const body = (await request.json()) as Body;
      calls.change.push(body);
      if (options.hold) await options.hold;
      const custom = options.answer?.(body);
      if (custom) return custom;
      current = {
        ...current,
        status: body.status,
        version: current.version + 1,
        canStartWork: false,
        canComplete: body.status === 'inProgress',
        history: [
          ...current.history,
          {
            occurredAt:
              body.status === 'inProgress' ? '2026-12-01T09:00:00Z' : '2026-12-01T10:00:00Z',
            kind: body.status === 'inProgress' ? 'started' : 'completed',
            actorName: 'Ayşe Yılmaz',
            status: body.status,
            assigneeName: null,
            previousAssigneeName: null,
          },
        ],
      };
      return HttpResponse.json(current);
    }),
  );
  return { calls, set };
}

const section = () => screen.getByRole('region', { name: 'İşlem' });
const value = (label: string) => screen.getByText(label, { selector: 'dt' }).nextElementSibling;
const problem = (status: number, body: object) =>
  HttpResponse.json(body, { status, headers: { 'Content-Type': 'application/problem+json' } });

describe('WorkSection (spec 0011)', () => {
  it('AC-3: the assignee starts the work; the detail says "İşlemde" and "Talep işleme alındı" takes the focus', async () => {
    const { calls } = scene();
    const { user } = renderApp(path, { user: ayse });
    const start = await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole(
      'button',
      { name: 'İşleme al' },
    );

    await user.click(start);

    const note = await within(section()).findByText('Talep işleme alındı');
    expect(note).toHaveFocus();
    expect(note.closest('[role="status"]')).not.toBeNull();
    expect(value('Durum')).toHaveTextContent('İşlemde');
    expect(screen.getByText('İşleme alındı')).toBeInTheDocument();
    expect(calls.change).toEqual([{ status: 'inProgress', version: 7 }]);
    expect(within(section()).getByRole('button', { name: 'Tamamla' })).toBeInTheDocument();
    expect(within(section()).queryByRole('button', { name: 'İşleme al' })).not.toBeInTheDocument();
  });

  it('AC-4: "Tamamla" asks first; on confirmation the dialog closes, the request is "Tamamlandı" and the note takes the focus', async () => {
    const { calls } = scene({
      detail: { status: 'inProgress', canStartWork: false, canComplete: true },
    });
    const { user } = renderApp(path, { user: ayse });
    await user.click(
      await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
        name: 'Tamamla',
      }),
    );

    const dialog = await screen.findByRole('alertdialog', { name: 'Talebi tamamla' });
    expect(dialog).toHaveTextContent(
      'Talebi tamamlamak istediğinize emin misiniz? Bu işlem geri alınamaz.',
    );
    await user.click(within(dialog).getByRole('button', { name: 'Tamamla' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(await within(section()).findByText('Talep tamamlandı')).toHaveFocus();
    expect(value('Durum')).toHaveTextContent('Tamamlandı');
    expect(calls.change).toEqual([{ status: 'completed', version: 7 }]);
    // no further step, the section stays for its note (G2)
    expect(within(section()).queryByRole('button')).not.toBeInTheDocument();
  });

  it('AC-4: cancelling or Esc changes nothing and the focus returns to "Tamamla"', async () => {
    const { calls } = scene({
      detail: { status: 'inProgress', canStartWork: false, canComplete: true },
    });
    const { user } = renderApp(path, { user: ayse });
    const complete = await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole(
      'button',
      { name: 'Tamamla' },
    );

    await user.click(complete);
    await user.click(
      within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Vazgeç' }),
    );
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(complete).toHaveFocus();

    await user.click(complete);
    await screen.findByRole('alertdialog');
    await user.keyboard('{Escape}');
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(complete).toHaveFocus();

    expect(calls.change).toHaveLength(0);
    expect(value('Durum')).toHaveTextContent('İşlemde');
  });

  it('AC-7: without canStartWork or canComplete there is no "İşlem" part', async () => {
    scene({ detail: { canStartWork: false } });
    renderApp(path, { user: userWith(['Requester'], 'Rana Talep') });
    expect(await screen.findByText('Ayşe Yılmaz', { selector: 'dd' })).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'İşlem' })).not.toBeInTheDocument();
  });

  it('AC-7 (G1): a manager assigned to the request sees the "Atama" and the "İşlem" parts together', async () => {
    scene({ detail: { canAssign: true } });
    server.use(http.get('*/api/requests/:number/assignable-staff', () => HttpResponse.json([])));
    renderApp(path, { user: userWith(['ItUnitManager', 'SoftwareStaff'], 'Mert Yönetici') });

    expect(await screen.findByRole('region', { name: 'Atama' })).toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'İşlem' })).toBeInTheDocument();
  });

  it('AC-7 (G1): a manager who reassigns their own request to someone else no longer sees the "İşlem" part (review 1 M-1)', async () => {
    const bora = { id: 'u-bora', fullName: 'Bora Kaya', email: 'bora@example.com' };
    const { set } = scene({
      detail: { canAssign: true, assignee: { id: 'u-mert', name: 'Mert Yönetici' } },
    });
    server.use(
      http.get('*/api/requests/:number/assignable-staff', () => HttpResponse.json([bora])),
      http.post('*/api/requests/:number/assignment', () => {
        const next = requestDetail({
          status: 'assigned',
          version: 9,
          canAssign: true,
          assignee: { id: 'u-bora', name: 'Bora Kaya' },
        });
        set(next);
        return HttpResponse.json(next);
      }),
    );
    const { user } = renderApp(path, {
      user: userWith(['ItUnitManager', 'SoftwareStaff'], 'Mert Yönetici'),
    });
    await user.click(
      await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
        name: 'İşleme al',
      }),
    );
    await within(section()).findByText('Talep işleme alındı');

    const assignment = screen.getByRole('region', { name: 'Atama' });
    await user.selectOptions(await within(assignment).findByLabelText('Personel'), 'u-bora');
    await user.click(within(assignment).getByRole('button', { name: 'Yeniden ata' }));

    await within(assignment).findByText('Talep atandı');
    expect(screen.queryByRole('region', { name: 'İşlem' })).not.toBeInTheDocument();
  });

  it('AC-8: a request changed meanwhile: the message takes the focus and the screen shows the current status', async () => {
    const { set } = scene({
      answer: () => {
        set(
          requestDetail({
            ...assigned,
            status: 'inProgress',
            canStartWork: false,
            canComplete: true,
          }),
        );
        return problem(409, {
          status: 409,
          title: 'Talep değişti',
          detail: 'Talep bu arada değişti. Güncel hâli gösteriliyor.',
          code: 'request_changed',
        });
      },
    });
    const { user } = renderApp(path, { user: ayse });
    await user.click(
      await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
        name: 'İşleme al',
      }),
    );

    const message = await within(section()).findByText(
      'Talep bu arada değişti. Güncel hâli gösteriliyor.',
    );
    expect(message).toHaveFocus();
    expect(message.closest('[role="alert"]')).not.toBeNull();
    await waitFor(() => expect(value('Durum')).toHaveTextContent('İşlemde'));
    expect(within(section()).getByRole('button', { name: 'Tamamla' })).toBeInTheDocument();
  });

  it('AC-8: reassigned meanwhile: the request is read again and "Talep bulunamadı" takes the focus', async () => {
    let gone = false;
    scene({
      answer: () => {
        gone = true;
        return problem(404, {
          status: 404,
          title: 'Talep bulunamadı',
          detail: 'Talep bulunamadı.',
          code: 'request_not_found',
        });
      },
    });
    server.use(
      http.get(requestUrl, () =>
        gone
          ? problem(404, { status: 404, title: 'Talep bulunamadı', detail: 'Talep bulunamadı.' })
          : undefined,
      ),
    );
    const { user } = renderApp(path, { user: ayse });
    await user.click(
      await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
        name: 'İşleme al',
      }),
    );

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Talep bulunamadı' }),
    ).toHaveFocus();
  });

  it('AC-9: unreachable server: a Turkish error whose retry button takes the focus and sends again', async () => {
    let down = true;
    const { calls } = scene({ answer: () => (down ? HttpResponse.error() : undefined) });
    const { user } = renderApp(path, { user: ayse });
    await user.click(
      await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
        name: 'İşleme al',
      }),
    );

    expect(await within(section()).findByRole('alert')).toHaveTextContent(
      'İşlem yapılamadı. Sunucuya şu anda ulaşılamıyor.',
    );
    const retry = within(section()).getByRole('button', { name: 'Tekrar dene' });
    expect(retry).toHaveFocus();

    down = false;
    await user.keyboard('{Enter}');
    expect(await within(section()).findByText('Talep işleme alındı')).toHaveFocus();
    expect(calls.change.map((c) => c.status)).toEqual(['inProgress', 'inProgress']);
  });

  it('CB-3 (spec 0025): a retry keeps the focus while it runs', async () => {
    let down = true;
    const held = gate();
    const { calls } = scene({
      hold: held.hold,
      answer: () => (down ? HttpResponse.error() : undefined),
    });
    const { user } = renderApp(path, { user: ayse });
    await user.click(
      await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
        name: 'İşleme al',
      }),
    );
    expect(await within(section()).findByRole('alert')).toHaveTextContent(
      'İşlem yapılamadı. Sunucuya şu anda ulaşılamıyor.',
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

    expect(await within(section()).findByText('Talep işleme alındı')).toHaveFocus();
    expect(calls.change.map((c) => c.status)).toEqual(['inProgress', 'inProgress']);
  });

  // B-43: a step may end before the page draws the moved request: for that moment the detail on screen still offers
  // the step. A second press then must not send the old version again (same window as spec 0020 fix-1).
  it('B-43: once started, no "İşleme al" is offered even while the detail still offers it', async () => {
    const { calls } = scene({
      answer: () =>
        HttpResponse.json(requestDetail({ ...assigned, status: 'inProgress', version: 8 })),
    });
    const { user } = renderApp(path, { user: ayse });
    await user.click(
      await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
        name: 'İşleme al',
      }),
    );

    expect(await within(section()).findByText('Talep işleme alındı')).toBeInTheDocument();
    expect(within(section()).queryByRole('button', { name: 'İşleme al' })).not.toBeInTheDocument();
    expect(calls.change).toEqual([{ status: 'inProgress', version: 7 }]);
  });

  it('B-43: once completed, no "Tamamla" is offered even while the detail still offers it', async () => {
    const { calls } = scene({
      detail: { status: 'inProgress', canStartWork: false, canComplete: true },
      answer: () =>
        HttpResponse.json(
          requestDetail({
            ...assigned,
            status: 'completed',
            version: 8,
            canStartWork: false,
            canComplete: true,
          }),
        ),
    });
    const { user } = renderApp(path, { user: ayse });
    await user.click(
      await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
        name: 'Tamamla',
      }),
    );
    await user.click(
      within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Tamamla' }),
    );

    expect(await within(section()).findByText('Talep tamamlandı')).toBeInTheDocument();
    expect(within(section()).queryByRole('button', { name: 'Tamamla' })).not.toBeInTheDocument();
    expect(calls.change).toEqual([{ status: 'completed', version: 7 }]);
  });

  it('AC-9: while sending, the button waits and a second press sends nothing', async () => {
    let release = () => {};
    const hold = new Promise<void>((resolve) => (release = resolve));
    const { calls } = scene({ hold });
    const { user } = renderApp(path, { user: ayse });
    const start = await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole(
      'button',
      { name: 'İşleme al' },
    );

    await user.dblClick(start);
    const waiting = within(section()).getByRole('button', { name: 'İşleme alınıyor…' });
    // spec 0025, CB-1: the pressed button keeps the focus, marked unavailable, while its request runs
    expect(waiting).toHaveAttribute('aria-disabled', 'true');
    expect(waiting).not.toBeDisabled(); // a disabled button would drop the focus
    expect(waiting).toHaveFocus();
    release();

    await within(section()).findByText('Talep işleme alındı');
    expect(calls.change).toHaveLength(1);
  });

  it('AC-4 / AC-9: after confirming, "Tamamla" waits as "Tamamlanıyor…" and sends once (review 1 L-2)', async () => {
    let release = () => {};
    const hold = new Promise<void>((resolve) => (release = resolve));
    const { calls } = scene({
      detail: { status: 'inProgress', canStartWork: false, canComplete: true },
      hold,
    });
    const { user } = renderApp(path, { user: ayse });
    await user.click(
      await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
        name: 'Tamamla',
      }),
    );
    await user.click(
      within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Tamamla' }),
    );

    const waiting = await within(section()).findByRole('button', { name: 'Tamamlanıyor…' });
    // spec 0025, CB-2: the dialog gone, the focus is back on the waiting button, marked unavailable
    expect(waiting).toHaveAttribute('aria-disabled', 'true');
    expect(waiting).not.toBeDisabled(); // a disabled button would drop the focus
    await waitFor(() => expect(waiting).toHaveFocus());
    // PB-1: pressing it sends nothing and opens no dialog
    await user.click(waiting);
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    release();
    await within(section()).findByText('Talep tamamlandı');
    expect(calls.change).toEqual([{ status: 'completed', version: 7 }]);
  });

  it('AC-9: both steps and the dialog work by keyboard alone; the focus stays inside the dialog', async () => {
    const { calls } = scene();
    const { user } = renderApp(path, { user: ayse });
    const start = await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole(
      'button',
      { name: 'İşleme al' },
    );
    start.focus();
    await user.keyboard('{Enter}');
    await within(section()).findByText('Talep işleme alındı');

    const complete = within(section()).getByRole('button', { name: 'Tamamla' });
    complete.focus();
    await user.keyboard('{Enter}');
    const dialog = await screen.findByRole('alertdialog');
    for (let i = 0; i < 4; i++) {
      await user.tab();
      expect(dialog).toContainElement(document.activeElement as HTMLElement);
    }

    within(dialog).getByRole('button', { name: 'Tamamla' }).focus();
    await user.keyboard('{Enter}');
    expect(await within(section()).findByText('Talep tamamlandı')).toHaveFocus();
    expect(calls.change.map((c) => c.status)).toEqual(['inProgress', 'completed']);
  });

  describe('resolution note (spec 0012, AC-7)', () => {
    const inProgress = { status: 'inProgress' as const, canStartWork: false, canComplete: true };
    const openDialog = async (user: ReturnType<typeof renderApp>['user']) => {
      await user.click(
        await within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
          name: 'Tamamla',
        }),
      );
      return screen.findByRole('alertdialog', { name: 'Talebi tamamla' });
    };

    it('a note written in the dialog goes with the completion and shows as "Çözüm notu"', async () => {
      const { calls } = scene({
        detail: inProgress,
        answer: (body) =>
          HttpResponse.json(
            requestDetail({
              ...assigned,
              status: 'completed',
              version: 8,
              comments: [
                {
                  createdAt: '2026-12-01T10:00:00Z',
                  authorName: 'Ayşe Yılmaz',
                  kind: 'resolutionNote',
                  body: body.resolutionNote?.trim() ?? '',
                },
              ],
            }),
          ),
      });
      const { user } = renderApp(path, { user: ayse });
      const dialog = await openDialog(user);
      const note = within(dialog).getByLabelText('Çözüm notu (isteğe bağlı)');
      expect(within(dialog).getByText('0 / 2000')).toBeInTheDocument();

      await user.type(note, 'Toner değiştirildi.');
      expect(within(dialog).getByText('19 / 2000')).toBeInTheDocument();
      await user.click(within(dialog).getByRole('button', { name: 'Tamamla' }));

      expect(await within(section()).findByText('Talep tamamlandı')).toHaveFocus();
      expect(calls.change).toEqual([
        { status: 'completed', version: 7, resolutionNote: 'Toner değiştirildi.' },
      ]);
      const comments = screen.getByRole('region', { name: 'Yorumlar' });
      expect(within(comments).getByRole('listitem')).toHaveTextContent('Çözüm notu');
      expect(within(comments).getByRole('listitem')).toHaveTextContent('Toner değiştirildi.');
    });

    it('a blank note is no note: the completion goes without one', async () => {
      const { calls } = scene({ detail: inProgress });
      const { user } = renderApp(path, { user: ayse });
      const dialog = await openDialog(user);
      await user.type(within(dialog).getByLabelText('Çözüm notu (isteğe bağlı)'), '   ');
      await user.click(within(dialog).getByRole('button', { name: 'Tamamla' }));

      await within(section()).findByText('Talep tamamlandı');
      expect(calls.change).toEqual([{ status: 'completed', version: 7 }]);
    });

    it('over 2000 characters the dialog stays open with the error, sends nothing, and goes once shortened', async () => {
      const { calls } = scene({ detail: inProgress });
      const { user } = renderApp(path, { user: ayse });
      const dialog = await openDialog(user);
      const note = within(dialog).getByLabelText('Çözüm notu (isteğe bağlı)');
      await user.click(note);
      await user.paste('a'.repeat(2001));
      await user.click(within(dialog).getByRole('button', { name: 'Tamamla' }));

      const error = within(dialog).getByText('Çözüm notu en fazla 2000 karakter olabilir.');
      expect(error.closest('[role="alert"]')).not.toBeNull();
      expect(note).toHaveFocus();
      expect(note).toHaveAttribute('aria-invalid', 'true');
      expect(screen.getByRole('alertdialog')).toBeInTheDocument();
      expect(calls.change).toHaveLength(0);

      await user.keyboard('{Backspace}');
      expect(
        within(dialog).queryByText('Çözüm notu en fazla 2000 karakter olabilir.'),
      ).not.toBeInTheDocument();
      await user.click(within(dialog).getByRole('button', { name: 'Tamamla' }));
      await within(section()).findByText('Talep tamamlandı');
      expect(calls.change).toEqual([
        { status: 'completed', version: 7, resolutionNote: 'a'.repeat(2000) },
      ]);
    });

    it('unreachable server: the retry sends the note again', async () => {
      let down = true;
      const { calls } = scene({
        detail: inProgress,
        answer: () => (down ? HttpResponse.error() : undefined),
      });
      const { user } = renderApp(path, { user: ayse });
      const dialog = await openDialog(user);
      await user.type(within(dialog).getByLabelText('Çözüm notu (isteğe bağlı)'), 'Not');
      await user.click(within(dialog).getByRole('button', { name: 'Tamamla' }));

      const retry = await within(section()).findByRole('button', { name: 'Tekrar dene' });
      down = false;
      await user.click(retry);
      await within(section()).findByText('Talep tamamlandı');
      expect(calls.change.map((c) => c.resolutionNote)).toEqual(['Not', 'Not']);
    });
  });
});

describe('the release (spec 0023)', () => {
  const releasable: Partial<RequestDetail> = { ...assigned, canRelease: true };

  /** A server holding one request the user may release; a release answers with the request back at its unit. */
  function releaseScene(
    options: { answer?: () => Response | undefined; hold?: Promise<void> } = {},
  ) {
    const calls = { release: [] as { version: number }[] };
    let current = requestDetail(releasable);
    server.use(
      http.get(requestUrl, () => HttpResponse.json(current)),
      http.post(releaseUrl, async ({ request }) => {
        calls.release.push((await request.json()) as { version: number });
        if (options.hold) await options.hold;
        const custom = options.answer?.();
        if (custom) return custom;
        current = {
          ...current,
          status: 'forwardedToUnit',
          assignee: null,
          version: current.version + 1,
          canStartWork: false,
          canRelease: false,
          canClaim: true,
          history: [
            ...current.history,
            {
              occurredAt: '2026-12-01T09:00:00Z',
              kind: 'released',
              actorName: 'Ayşe Yılmaz',
              status: 'forwardedToUnit',
              assigneeName: null,
              previousAssigneeName: null,
            },
          ],
        };
        return HttpResponse.json(current);
      }),
    );
    return calls;
  }

  const releaseButton = async () =>
    within(await screen.findByRole('region', { name: 'İşlem' })).findByRole('button', {
      name: 'Bırak',
    });

  it('AC-7: Bırak shows only with canRelease', async () => {
    releaseScene();
    const first = renderApp(path, { user: ayse });
    const region = await screen.findByRole('region', { name: 'İşlem' });
    expect(within(region).getByRole('button', { name: 'İşleme al' })).toBeInTheDocument();
    expect(within(region).getByRole('button', { name: 'Bırak' })).toBeInTheDocument();
    first.unmount();

    scene(); // assigned, may start the work, may not release
    renderApp(path, { user: ayse });
    const without = await screen.findByRole('region', { name: 'İşlem' });
    expect(within(without).getByRole('button', { name: 'İşleme al' })).toBeInTheDocument();
    expect(within(without).queryByRole('button', { name: 'Bırak' })).not.toBeInTheDocument();
  });

  it('AC-7: Vazgeç and Esc send nothing and return the focus to Bırak', async () => {
    const calls = releaseScene();
    const { user } = renderApp(path, { user: ayse });
    const release = await releaseButton();

    await user.click(release);
    const dialog = await screen.findByRole('alertdialog', { name: 'Talebi bırak' });
    expect(dialog).toHaveTextContent(
      'Talep birime geri döner ve atanmamış olur. Birimin personeli talebi üstlenebilir, yönetici atayabilir.',
    );
    await user.click(within(dialog).getByRole('button', { name: 'Vazgeç' }));
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(release).toHaveFocus();

    await user.click(release);
    await screen.findByRole('alertdialog');
    await user.keyboard('{Escape}');
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(release).toHaveFocus();

    expect(calls.release).toHaveLength(0);
    expect(value('Durum')).toHaveTextContent('Atandı');
  });

  it('AC-7: a release announces its result with the focus on it and sends once', async () => {
    let letGo = () => {};
    const hold = new Promise<void>((resolve) => (letGo = resolve));
    const calls = releaseScene({ hold });
    const { user } = renderApp(path, { user: ayse });

    await user.click(await releaseButton());
    const dialog = await screen.findByRole('alertdialog', { name: 'Talebi bırak' });
    await user.click(within(dialog).getByRole('button', { name: 'Bırak' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    const waiting = within(section()).getByRole('button', { name: 'Bırakılıyor…' });
    // spec 0025, CB-2: the focus is back on the waiting button, marked unavailable
    expect(waiting).toHaveAttribute('aria-disabled', 'true');
    expect(waiting).not.toBeDisabled(); // a disabled button would drop the focus
    await waitFor(() => expect(waiting).toHaveFocus());
    // review r1 L-1: the other step waits too, under its own name
    expect(within(section()).getByRole('button', { name: 'İşleme al' })).toHaveAttribute(
      'aria-disabled',
      'true',
    );
    await user.click(waiting);
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    letGo();

    const note = await within(section()).findByText('Talebi bıraktınız. Talep birime geri döndü.');
    expect(note).toHaveFocus();
    expect(note).toHaveAttribute('role', 'status');
    expect(calls.release).toEqual([{ version: 7 }]);
    expect(within(section()).queryByRole('button')).not.toBeInTheDocument();
  });

  it('AC-7: a refusal is an alert; an unreachable server offers Tekrar dene', async () => {
    let answer: 'down' | 'refuse' = 'down';
    const calls = releaseScene({
      answer: () =>
        answer === 'down'
          ? HttpResponse.error()
          : problem(409, {
              status: 409,
              code: 'request_changed',
              detail: 'Talep bu arada değişti. Güncel hâli gösteriliyor.',
            }),
    });
    const { user } = renderApp(path, { user: ayse });
    await user.click(await releaseButton());
    await user.click(
      within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Bırak' }),
    );

    expect(await within(section()).findByRole('alert')).toHaveTextContent(
      'İşlem yapılamadı. Sunucuya şu anda ulaşılamıyor.',
    );
    const retry = within(section()).getByRole('button', { name: 'Tekrar dene' });
    expect(retry).toHaveFocus();

    answer = 'refuse';
    await user.keyboard('{Enter}');

    const alert = await within(section()).findByText(
      'Talep bu arada değişti. Güncel hâli gösteriliyor.',
    );
    expect(alert).toHaveAttribute('role', 'alert');
    expect(alert).toHaveFocus();
    expect(calls.release).toHaveLength(2);
  });
});
