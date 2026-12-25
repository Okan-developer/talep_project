import { screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { RequestComment, RequestDetail } from '@/shared/api/client';
import { gate } from '@/test/gate';
import { renderApp } from '@/test/renderApp';
import { commentsUrl, requestDetail, requestUrl, server, userWith } from '@/test/server';

const path = '/talepler/TLP-2026-000001';
const rana = userWith(['Requester'], 'Rana Talep');
const mert = userWith(['ItUnitManager'], 'Mert Yönetici');

type Body = { body: string; internal: boolean };

const comment = (overrides: Partial<RequestComment> = {}): RequestComment => ({
  createdAt: '2026-12-01T09:00:00Z',
  authorName: 'Rana Talep',
  kind: 'comment',
  body: 'Yazıcı hâlâ çalışmıyor.',
  ...overrides,
});

/**
 * A server holding one request. A comment answers with the request holding it, unless `answer` says otherwise;
 * every call is counted.
 */
function scene(
  options: {
    detail?: Partial<RequestDetail>;
    answer?: (body: Body) => Response | undefined;
    /** The answer waits until this settles, so a second press surely comes in meanwhile (no timing; B-43). */
    hold?: Promise<void>;
    author?: string;
  } = {},
) {
  const calls = { detail: 0, add: [] as Body[] };
  let current = requestDetail(options.detail);
  server.use(
    http.get(requestUrl, () => {
      calls.detail += 1;
      return current ? HttpResponse.json(current) : notFound();
    }),
    http.post(commentsUrl, async ({ request }) => {
      const body = (await request.json()) as Body;
      calls.add.push(body);
      if (options.hold) await options.hold;
      const custom = options.answer?.(body);
      if (custom) return custom;
      current = {
        ...current,
        comments: [
          ...current.comments,
          comment({
            createdAt: '2026-12-01T10:00:00Z',
            authorName: options.author ?? 'Rana Talep',
            kind: body.internal ? 'internalNote' : 'comment',
            body: body.body.trim(),
          }),
        ],
        history: [
          ...current.history,
          {
            occurredAt: '2026-12-01T10:00:00Z',
            kind: body.internal ? 'internalNoteAdded' : 'commentAdded',
            actorName: options.author ?? 'Rana Talep',
            status: current.status,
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

const section = () => screen.getByRole('region', { name: 'Yorumlar' });
const field = () => within(section()).getByLabelText('Yorumunuz');
const problem = (status: number, body: object) =>
  HttpResponse.json(body, { status, headers: { 'Content-Type': 'application/problem+json' } });
const notFound = () =>
  problem(404, {
    status: 404,
    title: 'Talep bulunamadı',
    detail: 'Talep bulunamadı.',
    code: 'request_not_found',
  });

describe('CommentsSection (spec 0012)', () => {
  it('AC-1: with no comment it says "Henüz yorum yok"; a comment sent shows last, "Yorum eklendi" takes the focus and the field empties', async () => {
    const calls = scene();
    const { user } = renderApp(path, { user: rana });
    expect(
      await within(await screen.findByRole('region', { name: 'Yorumlar' })).findByText(
        'Henüz yorum yok',
      ),
    ).toBeInTheDocument();

    await user.type(field(), '  Yazıcı hâlâ çalışmıyor.  ');
    await user.click(within(section()).getByRole('button', { name: 'Gönder' }));

    const note = await within(section()).findByText('Yorum eklendi');
    expect(note).toHaveFocus();
    expect(note.closest('[role="status"]')).not.toBeNull();
    expect(calls.add).toEqual([{ body: '  Yazıcı hâlâ çalışmıyor.  ', internal: false }]);
    const items = within(section()).getAllByRole('listitem');
    expect(items).toHaveLength(1);
    expect(items[0]).toHaveTextContent('Rana Talep');
    expect(items[0]).toHaveTextContent('01.12.2026 13:00');
    expect(items[0]).toHaveTextContent('Yazıcı hâlâ çalışmıyor.');
    expect(field()).toHaveValue('');
    expect(screen.getByRole('region', { name: 'Geçmiş' })).toHaveTextContent('Yorum eklendi');
  });

  it('AC-1 / AC-3 / AC-7: comments read oldest first, with their labels; text is shown as written', async () => {
    scene({
      detail: {
        comments: [
          comment({ body: 'Birinci\nikinci satır <b>kalın</b>' }),
          comment({
            authorName: 'Mert Yönetici',
            kind: 'internalNote',
            body: 'Dış servis bekleniyor.',
            createdAt: '2026-12-01T10:00:00Z',
          }),
          comment({
            authorName: 'Ayşe Yılmaz',
            kind: 'resolutionNote',
            body: 'Toner değiştirildi.',
            createdAt: '2026-12-01T11:00:00Z',
          }),
        ],
      },
    });
    renderApp(path, { user: mert });

    const items = await within(
      await screen.findByRole('region', { name: 'Yorumlar' }),
    ).findAllByRole('listitem');
    expect(items.map((item) => item.querySelector('p:last-child')?.textContent)).toEqual([
      'Birinci\nikinci satır <b>kalın</b>',
      'Dış servis bekleniyor.',
      'Toner değiştirildi.',
    ]);
    expect(items[0]?.querySelector('b')).toBeNull();
    expect(items[0]).not.toHaveTextContent('Dahili not');
    expect(items[1]).toHaveTextContent('Dahili not');
    expect(items[2]).toHaveTextContent('Çözüm notu');
  });

  it('AC-2: "x / 2000" counts as typed; empty and too long are refused here and nothing is sent', async () => {
    const calls = scene();
    const { user } = renderApp(path, { user: rana });
    await screen.findByRole('region', { name: 'Yorumlar' });
    expect(within(section()).getByText('0 / 2000')).toBeInTheDocument();

    await user.type(field(), '   ');
    await user.click(within(section()).getByRole('button', { name: 'Gönder' }));
    const empty = within(section()).getByText('Yorum boş olamaz.');
    expect(empty.closest('[role="alert"]')).not.toBeNull();
    expect(field()).toHaveAttribute('aria-invalid', 'true');
    expect(field().getAttribute('aria-describedby')).toContain(empty.id);
    expect(field()).toHaveFocus();

    await user.clear(field());
    await user.click(field());
    await user.paste('ş'.repeat(2001));
    expect(within(section()).getByText('2001 / 2000')).toBeInTheDocument();
    expect(within(section()).queryByText('Yorum boş olamaz.')).not.toBeInTheDocument(); // typing clears the error
    await user.click(within(section()).getByRole('button', { name: 'Gönder' }));
    expect(
      within(section()).getByText('Yorum en fazla 2000 karakter olabilir.'),
    ).toBeInTheDocument();

    expect(calls.add).toHaveLength(0);
  });

  it('AC-2: a text the server refuses shows its message at the field', async () => {
    scene({
      answer: () =>
        problem(400, {
          status: 400,
          title: 'Geçersiz istek',
          errors: { body: ['Bu alanda kullanılamayan bir karakter var.'] },
          code: 'validation_failed',
        }),
    });
    const { user } = renderApp(path, { user: rana });
    await screen.findByRole('region', { name: 'Yorumlar' });
    await user.type(field(), 'Yorum');
    await user.click(within(section()).getByRole('button', { name: 'Gönder' }));

    expect(
      await within(section()).findByText('Bu alanda kullanılamayan bir karakter var.'),
    ).toBeInTheDocument();
    expect(field()).toHaveFocus();
    expect(field()).toHaveValue('Yorum');
  });

  it('AC-3: only a viewer who may write internal notes gets the choice; ticked, the comment goes as one', async () => {
    const calls = scene({ detail: { canWriteInternalNote: true }, author: 'Mert Yönetici' });
    const { user } = renderApp(path, { user: mert });
    await screen.findByRole('region', { name: 'Yorumlar' });

    await user.type(field(), 'Dış servis bekleniyor.');
    await user.click(within(section()).getByLabelText('Dahili not (yalnızca BT rolleri görür)'));
    await user.click(within(section()).getByRole('button', { name: 'Gönder' }));

    await within(section()).findByText('Yorum eklendi');
    expect(calls.add).toEqual([{ body: 'Dış servis bekleniyor.', internal: true }]);
    expect(within(section()).getByRole('listitem')).toHaveTextContent('Dahili not');
    expect(
      within(section()).getByLabelText('Dahili not (yalnızca BT rolleri görür)'),
    ).not.toBeChecked();
    expect(screen.getByRole('region', { name: 'Geçmiş' })).toHaveTextContent('Dahili not eklendi');
  });

  it('AC-3 / AC-4: without the right there is no internal-note choice', async () => {
    scene();
    renderApp(path, { user: rana });
    await screen.findByRole('region', { name: 'Yorumlar' });
    expect(within(section()).queryByRole('checkbox')).not.toBeInTheDocument();
  });

  it('AC-6: a request closed to comments shows the earlier ones and no form', async () => {
    scene({ detail: { status: 'closed', canComment: false, comments: [comment()] } });
    renderApp(path, { user: rana });

    expect(
      await within(await screen.findByRole('region', { name: 'Yorumlar' })).findByText(
        'Yazıcı hâlâ çalışmıyor.',
      ),
    ).toBeInTheDocument();
    expect(within(section()).queryByLabelText('Yorumunuz')).not.toBeInTheDocument();
    expect(within(section()).queryByRole('button')).not.toBeInTheDocument();
  });

  it('AC-4 / AC-6: a refusal shows the server’s message, which takes the focus, and the request is read again', async () => {
    const calls = scene({
      answer: () =>
        problem(400, {
          status: 400,
          title: 'Yorum yazılamaz',
          detail: 'Bu talebe yorum yazılamaz.',
          code: 'comments_closed',
        }),
    });
    const { user } = renderApp(path, { user: rana });
    await screen.findByRole('region', { name: 'Yorumlar' });
    await user.type(field(), 'Geç kalan yorum');
    await user.click(within(section()).getByRole('button', { name: 'Gönder' }));

    const message = await within(section()).findByText('Bu talebe yorum yazılamaz.');
    expect(message).toHaveFocus();
    expect(message.closest('[role="alert"]')).not.toBeNull();
    await waitFor(() => expect(calls.detail).toBe(2));
  });

  it('AC-9: a request no longer seen: "Talep bulunamadı"', async () => {
    let gone = false;
    scene({
      answer: () => {
        gone = true;
        return notFound();
      },
    });
    server.use(http.get(requestUrl, () => (gone ? notFound() : undefined)));
    const { user } = renderApp(path, { user: rana });
    await screen.findByRole('region', { name: 'Yorumlar' });
    await user.type(field(), 'Yorum');
    await user.click(within(section()).getByRole('button', { name: 'Gönder' }));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Talep bulunamadı' }),
    ).toBeInTheDocument();
  });

  it('AC-9: while sending, the button waits and a second press sends nothing', async () => {
    let release = () => {};
    const hold = new Promise<void>((resolve) => (release = resolve));
    const calls = scene({ hold });
    const { user } = renderApp(path, { user: rana });
    await screen.findByRole('region', { name: 'Yorumlar' });
    await user.type(field(), 'Yorum');

    await user.dblClick(within(section()).getByRole('button', { name: 'Gönder' }));
    const waiting = within(section()).getByRole('button', { name: 'Gönderiliyor…' });
    // spec 0025, CB-1: the pressed button keeps the focus, marked unavailable, while its request runs
    expect(waiting).toHaveAttribute('aria-disabled', 'true');
    expect(waiting).not.toBeDisabled(); // a disabled button would drop the focus
    expect(waiting).toHaveFocus();
    release();

    await within(section()).findByText('Yorum eklendi');
    expect(calls.add).toHaveLength(1);
  });

  it('AC-9: unreachable server: a Turkish error whose retry button takes the focus; the text stays and is sent again', async () => {
    let down = true;
    const calls = scene({ answer: () => (down ? HttpResponse.error() : undefined) });
    const { user } = renderApp(path, { user: rana });
    await screen.findByRole('region', { name: 'Yorumlar' });
    await user.type(field(), 'Yorum');
    await user.click(within(section()).getByRole('button', { name: 'Gönder' }));

    expect(
      await within(section()).findByText('Yorum gönderilemedi. Sunucuya şu anda ulaşılamıyor.'),
    ).toBeInTheDocument();
    const retry = within(section()).getByRole('button', { name: 'Tekrar dene' });
    expect(retry).toHaveFocus();
    expect(field()).toHaveValue('Yorum');

    down = false;
    await user.keyboard('{Enter}');
    expect(await within(section()).findByText('Yorum eklendi')).toHaveFocus();
    expect(calls.add.map((c) => c.body)).toEqual(['Yorum', 'Yorum']);
  });

  it('CB-3 (spec 0025): a retry keeps the focus while it runs', async () => {
    let down = true;
    const held = gate();
    const calls = scene({
      hold: held.hold,
      answer: () => (down ? HttpResponse.error() : undefined),
    });
    const { user } = renderApp(path, { user: rana });
    await screen.findByRole('region', { name: 'Yorumlar' });
    await user.type(field(), 'Yorum');
    await user.click(within(section()).getByRole('button', { name: 'Gönder' }));
    expect(
      await within(section()).findByText('Yorum gönderilemedi. Sunucuya şu anda ulaşılamıyor.'),
    ).toBeInTheDocument();
    const retry = within(section()).getByRole('button', { name: 'Tekrar dene' });
    expect(retry).toHaveFocus();

    down = false;
    held.close();
    await user.keyboard('{Enter}');
    expect(retry).toHaveAttribute('aria-disabled', 'true');
    expect(retry).not.toBeDisabled(); // a disabled button would drop the focus
    expect(retry).toHaveFocus();
    held.open();

    expect(await within(section()).findByText('Yorum eklendi')).toHaveFocus();
    expect(calls.add.map((c) => c.body)).toEqual(['Yorum', 'Yorum']);
  });

  it('AC-9: writing, ticking and sending work by keyboard alone', async () => {
    const calls = scene({ detail: { canWriteInternalNote: true }, author: 'Mert Yönetici' });
    const { user } = renderApp(path, { user: mert });
    await screen.findByRole('region', { name: 'Yorumlar' });

    while (document.activeElement !== field()) await user.tab();
    await user.keyboard('Klavyeyle yazıldı');
    await user.tab();
    expect(within(section()).getByRole('checkbox')).toHaveFocus();
    await user.keyboard(' ');
    await user.tab();
    expect(within(section()).getByRole('button', { name: 'Gönder' })).toHaveFocus();
    await user.keyboard('{Enter}');

    expect(await within(section()).findByText('Yorum eklendi')).toHaveFocus();
    expect(calls.add).toEqual([{ body: 'Klavyeyle yazıldı', internal: true }]);
  });
});
