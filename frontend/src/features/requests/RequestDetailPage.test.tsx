import { act, screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { tr } from '@/shared/i18n/tr';
import { renderApp } from '@/test/renderApp';
import {
  assignableStaffUrl,
  changeStatusUrl,
  claimUrl,
  releaseUrl,
  requestDetail,
  requestNotFoundProblem,
  requestUrl,
  server,
  userWith,
} from '@/test/server';

const path = '/talepler/TLP-2026-000001';

describe('RequestDetailPage (spec 0004)', () => {
  it('AC-12: shows the fields and the "Talep oluşturuldu" history line', async () => {
    server.use(
      http.get(requestUrl, () => HttpResponse.json(requestDetail({ priority: 'critical' }))),
    );
    renderApp(path);

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' }),
    ).toBeInTheDocument();
    const value = (label: string) => screen.getByText(label, { selector: 'dt' }).nextElementSibling;
    expect(value('Talep No')).toHaveTextContent('TLP-2026-000001');
    expect(value('Durum')).toHaveTextContent('Birime İletildi');
    expect(value('BT Birimi')).toHaveTextContent('BT Yazılım');
    expect(value('Kategori')).toHaveTextContent('Hata Bildirimi');
    expect(value('Öncelik')).toHaveTextContent('Kritik');
    expect(value('Oluşturma tarihi')).toHaveTextContent('30.11.2026 14:05');
    expect(screen.getByText('Üçüncü kattaki yazıcı kağıt sıkıştırıyor.')).toBeInTheDocument();

    const history = screen.getByRole('region', { name: 'Geçmiş' });
    const line = within(history).getByRole('listitem');
    expect(line).toHaveTextContent('Talep oluşturuldu');
    expect(line).toHaveTextContent('Ayşe Yılmaz · 30.11.2026 14:05 · Birime İletildi');
  });

  it('AC-12: the description is plain text: line breaks kept, markup shown as typed', async () => {
    server.use(
      http.get(requestUrl, () =>
        HttpResponse.json(requestDetail({ description: 'Birinci satır\n<b>kalın</b> değil' })),
      ),
    );
    renderApp(path);

    const description = await screen.findByText(/Birinci satır/);
    expect(description.textContent).toBe('Birinci satır\n<b>kalın</b> değil');
    expect(description).toHaveClass('whitespace-pre-wrap');
    expect(description.querySelector('b')).toBeNull();
  });

  it('AC-13: a request the server does not show is "Talep bulunamadı" with a way back', async () => {
    server.use(
      http.get(requestUrl, () =>
        HttpResponse.json(requestNotFoundProblem, {
          status: 404,
          headers: { 'Content-Type': 'application/problem+json' },
        }),
      ),
    );
    const { user, router } = renderApp('/talepler/TLP-2026-999999');

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Talep bulunamadı' }),
    ).toBeInTheDocument();
    await user.click(screen.getByRole('link', { name: 'Taleplerim’e dön' }));
    expect(router.state.location.pathname).toBe('/taleplerim');
  });

  it('AC-3 (spec 0022): "Talep bulunamadı" has one heading, its description and the way back', async () => {
    server.use(
      http.get(requestUrl, () =>
        HttpResponse.json(requestNotFoundProblem, {
          status: 404,
          headers: { 'Content-Type': 'application/problem+json' },
        }),
      ),
    );
    renderApp('/talepler/TLP-2026-999999');

    await screen.findByRole('heading', { level: 1, name: 'Talep bulunamadı' });
    expect(screen.getAllByRole('heading', { name: 'Talep bulunamadı' })).toHaveLength(1);
    expect(screen.getByText(tr.requests.detail.notFoundDescription)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Taleplerim’e dön' })).toBeInTheDocument();
  });

  it('AC-4: opened directly (or reloaded) it does not say "Talebiniz oluşturuldu"', async () => {
    server.use(http.get(requestUrl, () => HttpResponse.json(requestDetail())));
    renderApp(path);

    await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' });
    expect(screen.queryByText(/Talebiniz oluşturuldu/)).not.toBeInTheDocument();
  });

  it('AC-4: after creation the note shows once; the address keeps no state that would show it again', async () => {
    server.use(http.get(requestUrl, () => HttpResponse.json(requestDetail())));
    const { router } = renderApp('/');

    await act(() => router.navigate(path, { state: { created: 'TLP-2026-000001' } }));

    expect(await screen.findByText('Talebiniz oluşturuldu: TLP-2026-000001')).toBeInTheDocument();
    expect(router.state.location.state).toBeNull(); // a reload starts from this state
    await act(() => router.navigate('/taleplerim'));
    await act(() => router.navigate(path));
    await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' });
    expect(screen.queryByText(/Talebiniz oluşturuldu/)).not.toBeInTheDocument();
  });

  it('AC-14: shows loading, then a Turkish error whose retry recovers', async () => {
    server.use(http.get(requestUrl, () => HttpResponse.error()));
    const { user } = renderApp(path);

    expect(screen.getByRole('status', { name: 'Talep yükleniyor' })).toBeInTheDocument();
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Talep alınamadı. Sunucuya şu anda ulaşılamıyor.');

    server.use(http.get(requestUrl, () => HttpResponse.json(requestDetail())));
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' }),
    ).toBeInTheDocument();
  });
});

describe('RequestDetailPage, assignment (spec 0010)', () => {
  it('AC-7: the requester sees the assignee and the assignment lines, and no "Atama" part', async () => {
    server.use(
      http.get(requestUrl, () =>
        HttpResponse.json(
          requestDetail({
            status: 'assigned',
            assignee: { id: 'u-bora', name: 'Bora Kaya' },
            history: [
              {
                occurredAt: '2026-11-30T11:05:00Z',
                kind: 'created',
                actorName: 'Rana Talep',
                status: 'forwardedToUnit',
                assigneeName: null,
                previousAssigneeName: null,
              },
              {
                occurredAt: '2026-11-30T12:00:00Z',
                kind: 'assigned',
                actorName: 'Mert Yönetici',
                status: 'assigned',
                assigneeName: 'Ayşe Yılmaz',
                previousAssigneeName: null,
              },
              {
                occurredAt: '2026-11-30T13:00:00Z',
                kind: 'reassigned',
                actorName: 'Mert Yönetici',
                status: 'assigned',
                assigneeName: 'Bora Kaya',
                previousAssigneeName: 'Ayşe Yılmaz',
              },
            ],
          }),
        ),
      ),
    );
    renderApp(path);

    await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' });
    expect(screen.getByText('Atanan', { selector: 'dt' }).nextElementSibling).toHaveTextContent(
      'Bora Kaya',
    );
    const lines = within(screen.getByRole('region', { name: 'Geçmiş' })).getAllByRole('listitem');
    expect(lines[1]).toHaveTextContent('Atandı: Ayşe Yılmaz');
    expect(lines[1]).toHaveTextContent('Mert Yönetici · 30.11.2026 15:00 · Atandı');
    expect(lines[2]).toHaveTextContent('Yeniden atandı: Ayşe Yılmaz → Bora Kaya');
    expect(screen.queryByRole('region', { name: 'Atama' })).not.toBeInTheDocument();
  });

  it('spec 0011, AC-7: the requester sees "İşleme alındı" and "Tamamlandı" lines, and no "İşlem" part', async () => {
    const line = (
      kind: 'started' | 'completed',
      status: 'inProgress' | 'completed',
      at: string,
    ) => ({
      occurredAt: at,
      kind,
      actorName: 'Bora Kaya',
      status,
      assigneeName: null,
      previousAssigneeName: null,
    });
    server.use(
      http.get(requestUrl, () =>
        HttpResponse.json(
          requestDetail({
            status: 'completed',
            assignee: { id: 'u-bora', name: 'Bora Kaya' },
            history: [
              requestDetail().history[0]!,
              line('started', 'inProgress', '2026-12-01T09:00:00Z'),
              line('completed', 'completed', '2026-12-01T10:00:00Z'),
            ],
          }),
        ),
      ),
    );
    renderApp(path);

    await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' });
    const lines = within(screen.getByRole('region', { name: 'Geçmiş' })).getAllByRole('listitem');
    expect(lines[1]).toHaveTextContent('İşleme alındı');
    expect(lines[1]).toHaveTextContent('Bora Kaya · 01.12.2026 12:00 · İşlemde');
    expect(lines[2]).toHaveTextContent('Tamamlandı');
    expect(lines[2]).toHaveTextContent('Bora Kaya · 01.12.2026 13:00 · Tamamlandı');
    expect(screen.queryByRole('region', { name: 'İşlem' })).not.toBeInTheDocument();
  });

  it('spec 0012, AC-1 / AC-3: comment lines read "Yorum eklendi" and "Dahili not eklendi", without the text', async () => {
    const line = (kind: 'commentAdded' | 'internalNoteAdded', actorName: string) => ({
      occurredAt: '2026-12-01T09:00:00Z',
      kind,
      actorName,
      status: 'assigned' as const,
      assigneeName: null,
      previousAssigneeName: null,
    });
    server.use(
      http.get(requestUrl, () =>
        HttpResponse.json(
          requestDetail({
            status: 'assigned',
            history: [
              requestDetail().history[0]!,
              line('commentAdded', 'Rana Talep'),
              line('internalNoteAdded', 'Mert Yönetici'),
            ],
          }),
        ),
      ),
    );
    renderApp(path);

    await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' });
    const lines = within(screen.getByRole('region', { name: 'Geçmiş' })).getAllByRole('listitem');
    expect(lines[1]).toHaveTextContent('Yorum eklendi');
    expect(lines[1]).toHaveTextContent('Rana Talep · 01.12.2026 12:00 · Atandı');
    expect(lines[2]).toHaveTextContent('Dahili not eklendi');
  });
});

describe('RequestDetailPage for the unit staff (spec 0018)', () => {
  it('AC-4: staff on a forwarded request see no Atama or İşlem part', async () => {
    // what the server answers the unit's staff for a forwarded, unassigned request (R-5)
    server.use(
      http.get(requestUrl, () =>
        HttpResponse.json(requestDetail({ canWriteInternalNote: true, canComment: true })),
      ),
    );
    renderApp(path, { user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz') });

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' }),
    ).toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'Yorumlar' })).toBeInTheDocument();
    expect(
      screen.getByRole('checkbox', { name: 'Dahili not (yalnızca BT rolleri görür)' }),
    ).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'Atama' })).not.toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'İşlem' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Ata' })).not.toBeInTheDocument();
  });
});

describe('RequestDetailPage and claiming (spec 0020)', () => {
  it('AC-7: a manager who is staff sees assignment and claim', async () => {
    server.use(
      http.get(requestUrl, () =>
        HttpResponse.json(requestDetail({ canAssign: true, canClaim: true })),
      ),
      http.get(assignableStaffUrl, () => HttpResponse.json([])),
    );
    renderApp(path, { user: userWith(['ItUnitManager', 'SoftwareStaff'], 'Mert Yönetici') });

    expect(await screen.findByRole('region', { name: 'Atama' })).toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'Üstlenme' })).getByRole('button', {
        name: 'Üstlen',
      }),
    ).toBeInTheDocument();
  });

  it('AC-8: a claim lost to someone else shows Talep bulunamadı', async () => {
    let gone = false;
    server.use(
      http.get(requestUrl, () =>
        gone
          ? HttpResponse.json(requestNotFoundProblem, { status: 404 })
          : HttpResponse.json(requestDetail({ canClaim: true })),
      ),
      http.post(claimUrl, () => {
        gone = true;
        return HttpResponse.json(requestNotFoundProblem, { status: 404 });
      }),
    );
    const { user } = renderApp(path, { user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz') });
    await user.click(await screen.findByRole('button', { name: 'Üstlen' }));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Talep bulunamadı' }),
    ).toHaveFocus();
  });

  // Review round 1, L-1: the detail route is not remounted between requests (the notification bell moves to another),
  // and a request read before is shown from the cache at once, with no loading step in between.
  const other = '/talepler/TLP-2026-000002';
  function twoRequests(otherCanClaim: boolean, claim: () => Response) {
    let claimed = false;
    server.use(
      http.get(requestUrl, ({ params }) =>
        params.number === 'TLP-2026-000002'
          ? HttpResponse.json(
              requestDetail({
                number: 'TLP-2026-000002',
                title: 'Ekran titriyor',
                canClaim: otherCanClaim,
              }),
            )
          : HttpResponse.json(
              claimed
                ? requestDetail({
                    status: 'assigned',
                    version: 2,
                    assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
                    canClaim: false,
                  })
                : requestDetail({ canClaim: true }),
            ),
      ),
      http.post(claimUrl, () => {
        const answer = claim();
        claimed = answer.ok;
        return answer;
      }),
    );
  }

  it('L-1: after claiming one request, another request shows no claim part', async () => {
    twoRequests(false, () =>
      HttpResponse.json(
        requestDetail({
          status: 'assigned',
          version: 2,
          assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
          canClaim: false,
        }),
      ),
    );
    const { user, router } = renderApp(other, { user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz') });
    await screen.findByRole('heading', { level: 1, name: 'Ekran titriyor' });
    await act(() => router.navigate(path));
    await user.click(await screen.findByRole('button', { name: 'Üstlen' }));
    expect(await screen.findByText('Talebi üstlendiniz')).toBeInTheDocument();

    await act(() => router.navigate(other));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Ekran titriyor' }),
    ).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'Üstlenme' })).not.toBeInTheDocument();
    expect(screen.queryByText('Talebi üstlendiniz')).not.toBeInTheDocument();
  });

  it('L-1: a failed claim of one request leaves no retry on another', async () => {
    twoRequests(true, () => HttpResponse.error());
    const { user, router } = renderApp(other, { user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz') });
    await screen.findByRole('heading', { level: 1, name: 'Ekran titriyor' });
    await act(() => router.navigate(path));
    await user.click(await screen.findByRole('button', { name: 'Üstlen' }));
    expect(await screen.findByRole('button', { name: 'Tekrar dene' })).toBeInTheDocument();

    await act(() => router.navigate(other));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Ekran titriyor' }),
    ).toBeInTheDocument();
    const part = screen.getByRole('region', { name: 'Üstlenme' });
    expect(within(part).getByRole('button', { name: 'Üstlen' })).toBeInTheDocument();
    expect(within(part).queryByRole('button', { name: 'Tekrar dene' })).not.toBeInTheDocument();
    expect(within(part).queryByRole('alert')).not.toBeInTheDocument();
  });
});

describe('RequestDetailPage and the work steps (B-43)', () => {
  // Review round 1, M-1: the "İşlem" part's note must not carry over to another cached request, where it would hide
  // that request's own step.
  it('after starting one request, another cached request still offers "İşleme al" and shows no note', async () => {
    const mine = { assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' }, status: 'assigned' as const };
    let started = false;
    server.use(
      http.get(requestUrl, ({ params }) =>
        params.number === 'TLP-2026-000002'
          ? HttpResponse.json(
              requestDetail({
                ...mine,
                number: 'TLP-2026-000002',
                title: 'Ekran titriyor',
                canStartWork: true,
              }),
            )
          : HttpResponse.json(
              started
                ? requestDetail({ ...mine, status: 'inProgress', version: 8, canComplete: true })
                : requestDetail({ ...mine, canStartWork: true }),
            ),
      ),
      http.post(changeStatusUrl, () => {
        started = true;
        return HttpResponse.json(
          requestDetail({ ...mine, status: 'inProgress', version: 8, canComplete: true }),
        );
      }),
    );
    const other = '/talepler/TLP-2026-000002';
    const { user, router } = renderApp(other, { user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz') });
    await screen.findByRole('heading', { level: 1, name: 'Ekran titriyor' });
    await act(() => router.navigate(path));
    await user.click(await screen.findByRole('button', { name: 'İşleme al' }));
    expect(await screen.findByText('Talep işleme alındı')).toBeInTheDocument();

    await act(() => router.navigate(other));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Ekran titriyor' }),
    ).toBeInTheDocument();
    const part = screen.getByRole('region', { name: 'İşlem' });
    expect(within(part).getByRole('button', { name: 'İşleme al' })).toBeInTheDocument();
    expect(within(part).queryByText('Talep işleme alındı')).not.toBeInTheDocument();
  });
});

describe('RequestDetailPage and releasing (spec 0023)', () => {
  it('AC-7 (spec 0023): after a release the detail shows Birime İletildi, no assignee, Üstlen and the Bırakıldı line', async () => {
    let current = requestDetail({
      status: 'assigned',
      assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
      canStartWork: true,
      canRelease: true,
    });
    server.use(
      http.get(requestUrl, () => HttpResponse.json(current)),
      http.post(releaseUrl, () => {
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
    const { user } = renderApp(path, { user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz') });
    const work = await screen.findByRole('region', { name: 'İşlem' });

    await user.click(within(work).getByRole('button', { name: 'Bırak' }));
    await user.click(
      within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Bırak' }),
    );

    // the section stays for its note on this request (plan 0023, Risk 2)
    expect(
      await within(screen.getByRole('region', { name: 'İşlem' })).findByText(
        'Talebi bıraktınız. Talep birime geri döndü.',
      ),
    ).toHaveFocus();
    const value = (label: string) => screen.getByText(label, { selector: 'dt' }).nextElementSibling;
    expect(value('Durum')).toHaveTextContent('Birime İletildi');
    expect(value('Atanan')).toHaveTextContent(tr.requests.unassigned);
    expect(
      within(screen.getByRole('region', { name: 'Üstlenme' })).getByRole('button', {
        name: 'Üstlen',
      }),
    ).toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'Geçmiş' })).getByText('Bırakıldı'),
    ).toBeInTheDocument();
  });
});

describe('RequestDetailPage after a release (spec 0023, review r1 L-2)', () => {
  const other = 'TLP-2026-000002';

  /** Request 1 assigned to Ayşe, releasable; request 2 forwarded. A claim takes request 1 back for Ayşe. */
  function releaseServer() {
    let first = requestDetail({
      status: 'assigned',
      assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
      canStartWork: true,
      canRelease: true,
    });
    const back = (version: number): typeof first => ({
      ...first,
      status: 'forwardedToUnit',
      assignee: null,
      version,
      canStartWork: false,
      canRelease: false,
      canClaim: true,
    });
    server.use(
      http.get(requestUrl, ({ params }) =>
        HttpResponse.json(
          params.number === other ? requestDetail({ number: other, title: 'Öbür talep' }) : first,
        ),
      ),
      http.post(releaseUrl, () => {
        first = back(first.version + 1);
        return HttpResponse.json(first);
      }),
      http.post(claimUrl, () => {
        first = {
          ...first,
          status: 'assigned',
          assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' },
          version: first.version + 1,
          canClaim: false,
          canStartWork: true,
          canRelease: true,
        };
        return HttpResponse.json(first);
      }),
    );
  }

  async function releaseFirst(user: ReturnType<typeof renderApp>['user']) {
    const work = await screen.findByRole('region', { name: 'İşlem' });
    await user.click(within(work).getByRole('button', { name: 'Bırak' }));
    await user.click(
      within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Bırak' }),
    );
    await screen.findByText('Talebi bıraktınız. Talep birime geri döndü.');
  }

  it('back on a released request from another one, there is no empty İşlem part', async () => {
    releaseServer();
    const { user, router } = renderApp(path, { user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz') });
    await releaseFirst(user);

    await act(() => router.navigate(`/talepler/${other}`));
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Öbür talep' }),
    ).toBeInTheDocument();
    await act(() => router.navigate(path));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' }),
    ).toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'Üstlenme' })).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'İşlem' })).not.toBeInTheDocument();
  });

  it('taken by someone else meanwhile, a refused claim leaves no empty İşlem part (review r2)', async () => {
    let taken = false;
    releaseServer();
    server.use(
      http.post(claimUrl, () => {
        taken = true;
        return HttpResponse.json(
          {
            status: 409,
            code: 'request_changed',
            detail: 'Talep bu arada değişti. Güncel hâli gösteriliyor.',
          },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        );
      }),
    );
    const { user, queryClient } = renderApp(path, {
      user: userWith(['SoftwareStaff', 'ItUnitManager'], 'Ayşe Yılmaz'),
    });
    await releaseFirst(user);
    server.use(
      http.get(requestUrl, () =>
        HttpResponse.json(
          requestDetail({
            status: taken ? 'assigned' : 'forwardedToUnit',
            assignee: taken ? { id: 'u-bora', name: 'Bora Kaya' } : null,
            version: 20,
          }),
        ),
      ),
    );

    await user.click(
      within(screen.getByRole('region', { name: 'Üstlenme' })).getByRole('button', {
        name: 'Üstlen',
      }),
    );

    expect(
      await screen.findByText('Talep bu arada değişti. Güncel hâli gösteriliyor.'),
    ).toBeInTheDocument();
    expect(await screen.findByText('Bora Kaya')).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'İşlem' })).not.toBeInTheDocument();

    // review r3: Bora gives it back too; read again, it is nobody's — still no empty part
    taken = false;
    await act(() => queryClient.invalidateQueries());
    expect(await screen.findByRole('button', { name: 'Üstlen' })).toBeInTheDocument();
    expect(screen.queryByText('Bora Kaya')).not.toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'İşlem' })).not.toBeInTheDocument();
  });

  it('claimed again on the same page, the release note goes and the work is offered', async () => {
    releaseServer();
    const { user } = renderApp(path, { user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz') });
    await releaseFirst(user);

    await user.click(
      within(screen.getByRole('region', { name: 'Üstlenme' })).getByRole('button', {
        name: 'Üstlen',
      }),
    );

    const work = screen.getByRole('region', { name: 'İşlem' });
    expect(await within(work).findByRole('button', { name: 'İşleme al' })).toBeInTheDocument();
    expect(within(work).getByRole('button', { name: 'Bırak' })).toBeInTheDocument();
    expect(
      within(work).queryByText('Talebi bıraktınız. Talep birime geri döndü.'),
    ).not.toBeInTheDocument();
  });
});

describe('RequestDetailPage, the İşlem part stays on its own request (spec 0024, B-44)', () => {
  const mine = { assignee: { id: 'u-ayse', name: 'Ayşe Yılmaz' } };
  const other = '/talepler/TLP-2026-000002';
  /** A is in progress for Ayşe and can be completed; B is Ayşe's too, already completed, nothing to do on it. */
  function completedOnA() {
    let completed = false;
    const done = () => requestDetail({ ...mine, status: 'completed', version: 8 });
    server.use(
      http.get(requestUrl, ({ params }) =>
        params.number === 'TLP-2026-000002'
          ? HttpResponse.json(
              requestDetail({
                ...mine,
                number: 'TLP-2026-000002',
                title: 'Ekran titriyor',
                status: 'completed',
              }),
            )
          : HttpResponse.json(
              completed
                ? done()
                : requestDetail({ ...mine, status: 'inProgress', canComplete: true }),
            ),
      ),
      http.post(changeStatusUrl, () => {
        completed = true;
        return HttpResponse.json(done());
      }),
    );
  }

  async function complete(user: ReturnType<typeof renderApp>['user']) {
    await user.click(await screen.findByRole('button', { name: 'Tamamla' }));
    const dialog = await screen.findByRole('alertdialog', { name: 'Talebi tamamla' });
    await user.click(within(dialog).getByRole('button', { name: 'Tamamla' }));
    // PB-1: on the request the step was taken on, the part shows its result
    expect(
      await within(screen.getByRole('region', { name: 'İşlem' })).findByText('Talep tamamlandı'),
    ).toBeInTheDocument();
  }

  it('CB-1 (spec 0024): after completing one request, a completed request assigned to the same person shows no İşlem part', async () => {
    completedOnA();
    const { user, router } = renderApp(path, { user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz') });
    await complete(user);

    await act(() => router.navigate(other));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Ekran titriyor' }),
    ).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'İşlem' })).not.toBeInTheDocument();
  });

  it('CB-2 (spec 0024): coming back to the completed request, the İşlem part is gone', async () => {
    completedOnA();
    const { user, router } = renderApp(path, { user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz') });
    await complete(user);
    await act(() => router.navigate(other));
    await screen.findByRole('heading', { level: 1, name: 'Ekran titriyor' });

    await act(() => router.navigate(path));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Yazıcı çalışmıyor' }),
    ).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'İşlem' })).not.toBeInTheDocument();
  });

  it('PB-3 (spec 0024): reassigned to someone else after the step, the İşlem part goes (spec 0011, review 1 M-1)', async () => {
    let reassigned = false;
    server.use(
      http.get(requestUrl, () =>
        HttpResponse.json(
          reassigned
            ? requestDetail({ assignee: { id: 'u-bora', name: 'Bora Kaya' }, version: 9 })
            : requestDetail({ ...mine, canStartWork: true }),
        ),
      ),
      http.post(changeStatusUrl, () =>
        HttpResponse.json(
          requestDetail({ ...mine, status: 'inProgress', version: 8, canComplete: true }),
        ),
      ),
    );
    const { user, queryClient } = renderApp(path, {
      user: userWith(['SoftwareStaff'], 'Ayşe Yılmaz'),
    });
    await user.click(await screen.findByRole('button', { name: 'İşleme al' }));
    expect(await screen.findByText('Talep işleme alındı')).toBeInTheDocument();

    reassigned = true;
    await act(() => queryClient.invalidateQueries());

    expect(await screen.findByText('Bora Kaya')).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'İşlem' })).not.toBeInTheDocument();
  });
});
