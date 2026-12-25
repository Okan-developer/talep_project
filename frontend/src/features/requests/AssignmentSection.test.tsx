import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { delay, http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { AssignableStaff, RequestDetail } from '@/shared/api/client';
import { gate } from '@/test/gate';
import { renderApp } from '@/test/renderApp';
import {
  assignableStaffUrl,
  assignmentUrl,
  requestDetail,
  requestUrl,
  server,
  userWith,
} from '@/test/server';

const path = '/talepler/TLP-2026-000001';
const manager = userWith(['ItUnitManager'], 'Mert Yönetici');
const ayse: AssignableStaff = { id: 'u-ayse', fullName: 'Ayşe Yılmaz', email: 'ayse@demo.local' };
const bora: AssignableStaff = { id: 'u-bora', fullName: 'Bora Kaya', email: 'bora@demo.local' };

/**
 * A server holding one request the manager may assign. The assignment answers with the request assigned,
 * unless `answer` says otherwise; every call is counted.
 */
function scene(
  options: {
    detail?: Partial<RequestDetail>;
    staff?: AssignableStaff[] | 'error';
    answer?: (body: { assigneeId: string; version: number }) => Response | undefined;
    /** The answer waits until this settles, so a second press surely comes in meanwhile (no timing; B-43). */
    hold?: Promise<void>;
  } = {},
) {
  const calls = { detail: 0, staff: 0, assign: [] as { assigneeId: string; version: number }[] };
  let current = requestDetail({ canAssign: true, ...options.detail });
  server.use(
    http.get(assignableStaffUrl, () => {
      calls.staff += 1;
      return options.staff === 'error'
        ? new HttpResponse(null, { status: 503 })
        : HttpResponse.json(options.staff ?? [ayse, bora]);
    }),
    http.get(requestUrl, () => {
      calls.detail += 1;
      return HttpResponse.json(current);
    }),
    http.post(assignmentUrl, async ({ request }) => {
      const body = (await request.json()) as { assigneeId: string; version: number };
      calls.assign.push(body);
      if (options.hold) await options.hold;
      const custom = options.answer?.(body);
      if (custom) return custom;
      const person = [ayse, bora].find((p) => p.id === body.assigneeId)!;
      current = {
        ...current,
        status: 'assigned',
        version: current.version + 1,
        assignee: { id: person.id, name: person.fullName },
        history: [
          ...current.history,
          {
            occurredAt: '2026-12-01T09:00:00Z',
            kind: current.assignee ? 'reassigned' : 'assigned',
            actorName: 'Mert Yönetici',
            status: 'assigned',
            assigneeName: person.fullName,
            previousAssigneeName: current.assignee?.name ?? null,
          },
        ],
      };
      return HttpResponse.json(current);
    }),
  );
  return calls;
}

const section = () => screen.getByRole('region', { name: 'Atama' });
const value = (label: string) => screen.getByText(label, { selector: 'dt' }).nextElementSibling;
const problem = (status: number, body: object) =>
  HttpResponse.json(body, { status, headers: { 'Content-Type': 'application/problem+json' } });

describe('AssignmentSection (spec 0010)', () => {
  it('AC-3: the manager picks a staff member and assigns; the detail shows them and "Talep atandı" takes the focus', async () => {
    const calls = scene();
    const { user } = renderApp(path, { user: manager });
    const staff = await within(
      await screen.findByRole('region', { name: 'Atama' }),
    ).findByLabelText('Personel');
    expect(value('Atanan')).toHaveTextContent('—');
    expect(
      within(staff)
        .getAllByRole('option')
        .map((o) => o.textContent),
    ).toEqual(['Personel seçin', 'Ayşe Yılmaz (ayse@demo.local)', 'Bora Kaya (bora@demo.local)']);
    const assign = within(section()).getByRole('button', { name: 'Ata' });
    expect(assign).toBeDisabled();

    await user.selectOptions(staff, 'u-ayse');
    await user.click(assign);

    const note = await within(section()).findByRole('status');
    expect(note).toHaveTextContent('Talep atandı');
    expect(note).toHaveFocus();
    expect(calls.assign).toEqual([{ assigneeId: 'u-ayse', version: 7 }]);
    expect(value('Atanan')).toHaveTextContent('Ayşe Yılmaz');
    expect(value('Durum')).toHaveTextContent('Atandı');
    expect(screen.getByRole('region', { name: 'Geçmiş' })).toHaveTextContent('Atandı: Ayşe Yılmaz');
  });

  it('AC-4: an assigned request offers "Yeniden ata"; the current assignee cannot be picked again', async () => {
    const calls = scene({
      detail: { status: 'assigned', assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' } },
    });
    const { user } = renderApp(path, { user: manager });
    const staff = await within(
      await screen.findByRole('region', { name: 'Atama' }),
    ).findByLabelText('Personel');

    expect(within(staff).getByRole('option', { name: /Ayşe Yılmaz/ })).toBeDisabled();
    expect(within(staff).getByRole('option', { name: /Ayşe Yılmaz/ })).toHaveTextContent(
      'şu an atanan',
    );
    await user.selectOptions(staff, 'u-bora');
    await user.click(within(section()).getByRole('button', { name: 'Yeniden ata' }));

    await within(section()).findByText('Talep atandı');
    expect(calls.assign).toEqual([{ assigneeId: 'u-bora', version: 7 }]);
    expect(screen.getByRole('region', { name: 'Geçmiş' })).toHaveTextContent(
      'Yeniden atandı: Ayşe Yılmaz → Bora Kaya',
    );
  });

  it('AC-3: a unit without active staff says so and offers no assignment', async () => {
    scene({ staff: [] });
    renderApp(path, { user: manager });

    expect(
      await within(await screen.findByRole('region', { name: 'Atama' })).findByText(
        'Bu birimde atanabilecek personel yok',
      ),
    ).toBeInTheDocument();
    expect(within(section()).queryByRole('button')).not.toBeInTheDocument();
  });

  it('AC-4 / AC-7: without canAssign there is no "Atama" part; the requester still sees the assignee', async () => {
    scene({
      detail: {
        canAssign: false,
        status: 'assigned',
        assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
      },
    });
    renderApp(path, { user: userWith(['Requester'], 'Rana Talep') });

    await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' });
    expect(value('Atanan')).toHaveTextContent('Ayşe Yılmaz');
    expect(screen.queryByRole('region', { name: 'Atama' })).not.toBeInTheDocument();
  });

  it('AC-8: a request changed meanwhile: the message takes the focus and the screen shows the current assignee', async () => {
    // someone else assigned it to Ayşe after this screen was read
    let changed = false;
    const calls = scene({
      answer: () => {
        changed = true;
        return problem(409, {
          status: 409,
          title: 'Talep değişti',
          detail: 'Talep bu arada değişti. Güncel hâli gösteriliyor.',
          code: 'request_changed',
        });
      },
    });
    server.use(
      http.get(requestUrl, () => {
        if (!changed) return undefined;
        calls.detail += 1;
        return HttpResponse.json(
          requestDetail({
            canAssign: true,
            status: 'assigned',
            version: 8,
            assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
          }),
        );
      }),
    );
    const { user } = renderApp(path, { user: manager });
    const staff = await within(
      await screen.findByRole('region', { name: 'Atama' }),
    ).findByLabelText('Personel');
    const readsBefore = calls.detail;

    await user.selectOptions(staff, 'u-bora');
    await user.click(within(section()).getByRole('button', { name: 'Ata' }));

    const alert = await within(section()).findByRole('alert');
    expect(alert).toHaveTextContent('Talep bu arada değişti. Güncel hâli gösteriliyor.');
    expect(alert).toHaveFocus();
    await waitFor(() => expect(calls.detail).toBeGreaterThan(readsBefore));
    await waitFor(() => expect(value('Atanan')).toHaveTextContent('Ayşe Yılmaz'));
    expect(value('Durum')).toHaveTextContent('Atandı');
    expect(alert).toBeInTheDocument();
  });

  it('AC-5 (G2): a person no longer assignable is refused with the server’s message, and the staff list is read again', async () => {
    const calls = scene({
      answer: () =>
        problem(400, {
          status: 400,
          title: 'Geçersiz istek',
          errors: { assigneeId: ['Seçilen kişi bu talebe atanamaz.'] },
        }),
    });
    const { user } = renderApp(path, { user: manager });
    const staff = await within(
      await screen.findByRole('region', { name: 'Atama' }),
    ).findByLabelText('Personel');
    const listsBefore = calls.staff;

    await user.selectOptions(staff, 'u-bora');
    await user.click(within(section()).getByRole('button', { name: 'Ata' }));

    expect(await within(section()).findByRole('alert')).toHaveTextContent(
      'Seçilen kişi bu talebe atanamaz.',
    );
    await waitFor(() => expect(calls.staff).toBeGreaterThan(listsBefore));
  });

  it('a request the user no longer sees: the server’s message, and the detail says "Talep bulunamadı" (review 1 L-2)', async () => {
    let hidden = false;
    scene({
      answer: () => {
        hidden = true;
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
        hidden
          ? problem(404, { status: 404, title: 'Talep bulunamadı', detail: 'Talep bulunamadı.' })
          : undefined,
      ),
    );
    const { user } = renderApp(path, { user: manager });
    const staff = await within(
      await screen.findByRole('region', { name: 'Atama' }),
    ).findByLabelText('Personel');

    await user.selectOptions(staff, 'u-ayse');
    await user.click(within(section()).getByRole('button', { name: 'Ata' }));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Talep bulunamadı' }),
    ).toBeInTheDocument();
    expect(
      screen.queryByText('Talep atanamadı. Sunucuya şu anda ulaşılamıyor.'),
    ).not.toBeInTheDocument();
    // the note that had the focus went with the page: the heading takes it (review 2 L-1)
    expect(screen.getByRole('heading', { level: 1, name: 'Talep bulunamadı' })).toHaveFocus();
  });

  it('a staff list refused with 404 reads the request again, and the detail says "Talep bulunamadı" (review 2 I-1)', async () => {
    let hidden = false;
    scene();
    server.use(
      http.get(assignableStaffUrl, () => {
        hidden = true;
        return problem(404, {
          status: 404,
          title: 'Talep bulunamadı',
          detail: 'Talep bulunamadı.',
        });
      }),
      http.get(requestUrl, () =>
        hidden
          ? problem(404, { status: 404, title: 'Talep bulunamadı', detail: 'Talep bulunamadı.' })
          : undefined,
      ),
    );
    renderApp(path, { user: manager });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Talep bulunamadı' }),
    ).toBeInTheDocument();
    expect(
      screen.queryByText('Personel listesi alınamadı. Sunucuya şu anda ulaşılamıyor.'),
    ).not.toBeInTheDocument();
  });

  it('AC-10: unreachable server: a Turkish error whose retry button takes the focus and sends again', async () => {
    let down = true;
    const calls = scene({ answer: () => (down ? HttpResponse.error() : undefined) });
    const { user } = renderApp(path, { user: manager });
    const staff = await within(
      await screen.findByRole('region', { name: 'Atama' }),
    ).findByLabelText('Personel');

    await user.selectOptions(staff, 'u-ayse');
    await user.click(within(section()).getByRole('button', { name: 'Ata' }));

    expect(await within(section()).findByRole('alert')).toHaveTextContent(
      'Talep atanamadı. Sunucuya şu anda ulaşılamıyor.',
    );
    const retry = within(section()).getByRole('button', { name: 'Tekrar dene' });
    expect(retry).toHaveFocus();

    down = false;
    await user.keyboard('{Enter}');
    expect(await within(section()).findByText('Talep atandı')).toHaveFocus();
    expect(calls.assign.map((c) => c.assigneeId)).toEqual(['u-ayse', 'u-ayse']);
  });

  it('CB-3 (spec 0025): a retry keeps the focus while it runs', async () => {
    let down = true;
    const held = gate();
    const calls = scene({
      hold: held.hold,
      answer: () => (down ? HttpResponse.error() : undefined),
    });
    const { user } = renderApp(path, { user: manager });
    const staff = await within(
      await screen.findByRole('region', { name: 'Atama' }),
    ).findByLabelText('Personel');
    await user.selectOptions(staff, 'u-ayse');
    await user.click(within(section()).getByRole('button', { name: 'Ata' }));
    expect(await within(section()).findByRole('alert')).toHaveTextContent(
      'Talep atanamadı. Sunucuya şu anda ulaşılamıyor.',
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

    expect(await within(section()).findByText('Talep atandı')).toHaveFocus();
    expect(calls.assign.map((c) => c.assigneeId)).toEqual(['u-ayse', 'u-ayse']);
  });

  it('AC-10: while sending, the button waits and a second press sends nothing', async () => {
    let release = () => {};
    const hold = new Promise<void>((resolve) => (release = resolve));
    const calls = scene({ hold });
    const { user } = renderApp(path, { user: manager });
    const staff = await within(
      await screen.findByRole('region', { name: 'Atama' }),
    ).findByLabelText('Personel');
    await user.selectOptions(staff, 'u-ayse');

    await user.dblClick(within(section()).getByRole('button', { name: 'Ata' }));
    const waiting = within(section()).getByRole('button', { name: 'Atanıyor…' });
    // spec 0025, CB-1: the pressed button keeps the focus, marked unavailable, while its request runs
    expect(waiting).toHaveAttribute('aria-disabled', 'true');
    expect(waiting).not.toBeDisabled(); // a disabled button would drop the focus
    expect(waiting).toHaveFocus();
    release();

    await within(section()).findByText('Talep atandı');
    expect(calls.assign).toHaveLength(1);
  });

  it('G4 (spec 0025): while sending, submitting the form another way sends nothing', async () => {
    let release = () => {};
    const hold = new Promise<void>((resolve) => (release = resolve));
    const calls = scene({ hold });
    const { user } = renderApp(path, { user: manager });
    const staff = await within(
      await screen.findByRole('region', { name: 'Atama' }),
    ).findByLabelText('Personel');
    await user.selectOptions(staff, 'u-ayse');
    await user.click(within(section()).getByRole('button', { name: 'Ata' }));
    await within(section()).findByRole('button', { name: 'Atanıyor…' });

    // not through the waiting button: an implicit submit of the form itself
    fireEvent.submit(staff.closest('form')!);
    release();

    await within(section()).findByText('Talep atandı');
    expect(calls.assign).toHaveLength(1);
  });

  it('AC-10: the staff list loads with a Turkish status, and its error can be retried', async () => {
    let down = true;
    scene();
    server.use(
      http.get(assignableStaffUrl, async () => {
        await delay(20);
        return down ? new HttpResponse(null, { status: 503 }) : undefined;
      }),
    );
    const { user } = renderApp(path, { user: manager });

    const region = await screen.findByRole('region', { name: 'Atama' });
    expect(
      within(region).getByRole('status', { name: 'Personel listesi yükleniyor' }),
    ).toBeInTheDocument();
    expect(
      await within(region).findByText('Personel listesi alınamadı. Sunucuya şu anda ulaşılamıyor.'),
    ).toBeInTheDocument();

    down = false;
    await user.click(within(region).getByRole('button', { name: 'Tekrar dene' }));

    const staff = await within(region).findByLabelText('Personel');
    expect(within(staff).getByRole('option', { name: /Bora Kaya/ })).toBeInTheDocument();
  });

  it('AC-10: assigning works by keyboard alone', async () => {
    const calls = scene();
    const { user } = renderApp(path, { user: manager });
    const staff = await within(
      await screen.findByRole('region', { name: 'Atama' }),
    ).findByLabelText('Personel');

    // the native select is keyboard-operable by the browser itself (spec 0004, AC-15); jsdom does not
    // move its value with arrow keys, so the choice is made on the focused control
    await user.tab();
    while (document.activeElement !== staff) await user.tab();
    await user.selectOptions(staff, 'u-ayse');
    expect(staff).toHaveFocus();
    await user.tab();
    expect(within(section()).getByRole('button', { name: 'Ata' })).toHaveFocus();
    await user.keyboard('{Enter}');

    expect(await within(section()).findByText('Talep atandı')).toHaveFocus();
    expect(calls.assign).toEqual([{ assigneeId: 'u-ayse', version: 7 }]);
  });
});
