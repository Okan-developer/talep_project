import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { CreateRequestInput } from '@/shared/api/client';
import { renderApp } from '@/test/renderApp';
import {
  categories,
  categoriesUrl,
  requestDetail,
  requestsUrl,
  requestUrl,
  server,
} from '@/test/server';
import { expectWaiting } from '@/test/waiting';

const unitSelect = () => screen.getByLabelText(/BT Birimi/);
const categorySelect = () => screen.getByLabelText(/Kategori/);
const prioritySelect = () => screen.getByLabelText(/Öncelik/);
const titleInput = () => screen.getByLabelText(/Başlık/);
const descriptionInput = () => screen.getByLabelText(/Açıklama/);
const submitButton = () => screen.getByRole('button', { name: 'Talep Oluştur' });

function optionsOf(select: HTMLElement) {
  return within(select)
    .getAllByRole('option')
    .map((option) => option.textContent);
}

/** Records each POST body and answers like the server: created, at TLP-2026-000001. */
function createSucceeds(bodies: CreateRequestInput[] = []) {
  server.use(
    http.post(requestsUrl, async ({ request }) => {
      bodies.push((await request.json()) as CreateRequestInput);
      return HttpResponse.json(requestDetail(), { status: 201 });
    }),
    http.get(requestUrl, () => HttpResponse.json(requestDetail())),
  );
  return bodies;
}

async function fillValidForm(user: ReturnType<typeof renderApp>['user']) {
  await user.selectOptions(unitSelect(), 'BT Yazılım');
  await user.selectOptions(categorySelect(), 'Hata Bildirimi');
  await user.type(titleInput(), 'Yazıcı çalışmıyor');
  await user.type(descriptionInput(), 'Üçüncü kattaki yazıcı kağıt sıkıştırıyor.');
}

describe('NewRequestPage (spec 0004)', () => {
  it('AC-2: categories follow the chosen unit, a unit change clears the category, priority starts at Orta', async () => {
    const { user } = renderApp('/talepler/yeni');

    expect(
      screen.getByRole('heading', { level: 1, name: 'Yeni Talep Oluştur' }),
    ).toBeInTheDocument();
    expect(prioritySelect()).toHaveDisplayValue('Orta');
    expect(categorySelect()).toBeDisabled();
    expect(categorySelect()).toHaveDisplayValue('Önce BT birimini seçin');

    await user.selectOptions(unitSelect(), 'BT Yazılım');
    expect(categorySelect()).toBeEnabled();
    expect(optionsOf(categorySelect())).toEqual([
      'Seçin',
      'Hata Bildirimi',
      'Yeni Geliştirme',
      'Değişiklik Talebi',
    ]);
    await user.selectOptions(categorySelect(), 'Yeni Geliştirme');

    await user.selectOptions(unitSelect(), 'BT Sistem');
    expect(categorySelect()).toHaveDisplayValue('Seçin');
    expect(optionsOf(categorySelect())).toEqual([
      'Seçin',
      'Donanım',
      'Yetki/Erişim',
      'Sunucu',
      'Ağ',
    ]);
  });

  it('AC-3 / AC-4: a valid form is sent, then the detail opens with "Talebiniz oluşturuldu"', async () => {
    const bodies = createSucceeds();
    const { user, router } = renderApp('/talepler/yeni');

    await fillValidForm(user);
    await user.click(submitButton());

    expect(await screen.findByText('Talebiniz oluşturuldu: TLP-2026-000001')).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/talepler/TLP-2026-000001');
    expect(bodies).toEqual([
      {
        itUnit: 'software',
        categoryId: categories[0]!.id,
        priority: 'medium',
        title: 'Yazıcı çalışmıyor',
        description: 'Üçüncü kattaki yazıcı kağıt sıkıştırıyor.',
      },
    ]);
  });

  it('AC-5: empty or blank fields are required; the error sits by its field and is linked to it', async () => {
    const bodies = createSucceeds();
    const { user } = renderApp('/talepler/yeni');

    await user.type(titleInput(), '   ');
    await user.click(submitButton());

    for (const field of [unitSelect(), categorySelect(), titleInput(), descriptionInput()]) {
      expect(field).toHaveAttribute('aria-invalid', 'true');
      expect(field).toHaveAccessibleDescription('Bu alan zorunludur.');
    }
    expect(bodies).toHaveLength(0);
  });

  it('AC-5: one character short of the limits is refused, the limits themselves are accepted, values stay', async () => {
    const bodies = createSucceeds();
    const { user } = renderApp('/talepler/yeni');
    await fillValidForm(user);

    await user.clear(titleInput());
    await user.type(titleInput(), 'ab');
    await user.clear(descriptionInput());
    await user.type(descriptionInput(), '123456789');
    await user.click(submitButton());

    expect(titleInput()).toHaveAccessibleDescription('En az 3 karakter olmalıdır.');
    expect(descriptionInput()).toHaveAccessibleDescription('En az 10 karakter olmalıdır.');
    expect(titleInput()).toHaveValue('ab');
    expect(categorySelect()).toHaveDisplayValue('Hata Bildirimi');
    expect(bodies).toHaveLength(0);

    await user.type(titleInput(), 'c');
    await user.type(descriptionInput(), '0');
    await user.click(submitButton());
    expect(await screen.findByText('Talebiniz oluşturuldu: TLP-2026-000001')).toBeInTheDocument();
    expect(bodies).toHaveLength(1);
  });

  it('AC-5: 200 Turkish letters are a valid title, 201 are not', async () => {
    createSucceeds();
    const { user } = renderApp('/talepler/yeni');
    await fillValidForm(user);

    await user.clear(titleInput());
    await user.click(titleInput());
    await user.paste('çşğİ'.repeat(50) + 'ı');
    await user.click(submitButton());
    expect(titleInput()).toHaveAccessibleDescription('En fazla 200 karakter olabilir.');

    await user.type(titleInput(), '{Backspace}');
    await user.click(submitButton());
    expect(await screen.findByText('Talebiniz oluşturuldu: TLP-2026-000001')).toBeInTheDocument();
  });

  it('a field error from the server is shown by its field and the values stay', async () => {
    server.use(
      http.post(requestsUrl, () =>
        HttpResponse.json(
          {
            status: 400,
            title: 'Geçersiz istek',
            detail: 'İstekteki bilgiler doğrulanamadı.',
            code: 'validation_failed',
            errors: { categoryId: ['Kategori seçilen BT birimine ait değil.'] },
          },
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    );
    const { user } = renderApp('/talepler/yeni');
    await fillValidForm(user);

    await user.click(submitButton());

    expect(await screen.findByText('Kategori seçilen BT birimine ait değil.')).toBeInTheDocument();
    expect(categorySelect()).toHaveAccessibleDescription('Kategori seçilen BT birimine ait değil.');
    expect(titleInput()).toHaveValue('Yazıcı çalışmıyor');
  });

  it('a validation error on no form field still shows the Turkish message and keeps every value', async () => {
    server.use(
      http.post(requestsUrl, () =>
        HttpResponse.json(
          {
            status: 400,
            title: 'Geçersiz istek',
            detail: 'İstekteki bilgiler doğrulanamadı.',
            errors: { $: ['The JSON value could not be converted.'] },
          },
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    );
    const { user } = renderApp('/talepler/yeni');
    await fillValidForm(user);

    await user.click(submitButton());

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Talep oluşturulamadı. Lütfen tekrar deneyin.',
    );
    expect(titleInput()).toHaveValue('Yazıcı çalışmıyor');
    expect(descriptionInput()).toHaveValue('Üçüncü kattaki yazıcı kağıt sıkıştırıyor.');
  });

  it('AC-14: a server failure shows a Turkish message and keeps every value', async () => {
    server.use(http.post(requestsUrl, () => HttpResponse.json({}, { status: 500 })));
    const { user } = renderApp('/talepler/yeni');
    await fillValidForm(user);

    await user.click(submitButton());

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Talep oluşturulamadı. Lütfen tekrar deneyin.',
    );
    expect(unitSelect()).toHaveDisplayValue('BT Yazılım');
    expect(categorySelect()).toHaveDisplayValue('Hata Bildirimi');
    expect(titleInput()).toHaveValue('Yazıcı çalışmıyor');
    expect(descriptionInput()).toHaveValue('Üçüncü kattaki yazıcı kağıt sıkıştırıyor.');
  });

  it('AC-14: while sending the button is unavailable and a double click sends one request', async () => {
    let posts = 0;
    let release = () => {};
    const hold = new Promise<void>((resolve) => (release = resolve));
    server.use(
      http.post(requestsUrl, async () => {
        posts++;
        await hold; // B-43: no timing
        return HttpResponse.json(requestDetail(), { status: 201 });
      }),
      http.get(requestUrl, () => HttpResponse.json(requestDetail())),
    );
    const { user } = renderApp('/talepler/yeni');
    await fillValidForm(user);

    await user.dblClick(submitButton());

    expectWaiting(screen.getByRole('button', { name: 'Oluşturuluyor…' })); // CB-1 (spec 0026)
    release();
    await screen.findByText('Talebiniz oluşturuldu: TLP-2026-000001');
    expect(posts).toBe(1);
  });

  it('AC-14: while categories load the category field is unavailable and says so', async () => {
    let release!: () => void;
    const gate = new Promise<void>((resolve) => (release = resolve));
    server.use(
      http.get(categoriesUrl, async () => {
        await gate;
        return HttpResponse.json(categories);
      }),
    );
    const { user } = renderApp('/talepler/yeni');
    await user.selectOptions(unitSelect(), 'BT Sistem');

    expect(screen.getByRole('status')).toHaveTextContent('Kategoriler yükleniyor…');
    expect(categorySelect()).toBeDisabled();
    release();

    expect(await screen.findByRole('option', { name: 'Sunucu' })).toBeInTheDocument();
    expect(categorySelect()).toBeEnabled();
  });

  it('AC-14: when categories cannot be loaded a Turkish error offers a retry that recovers', async () => {
    server.use(http.get(categoriesUrl, () => HttpResponse.error()));
    const { user } = renderApp('/talepler/yeni');

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Kategoriler alınamadı. Sunucuya şu anda ulaşılamıyor.');

    server.use(http.get(categoriesUrl, () => HttpResponse.json(categories)));
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));
    await user.selectOptions(unitSelect(), 'BT Yazılım');
    expect(await screen.findByRole('option', { name: 'Hata Bildirimi' })).toBeInTheDocument();
  });

  it('AC-15: every field has a visible label marked required; the tab order is the field order', async () => {
    createSucceeds();
    const { user } = renderApp('/talepler/yeni');
    await user.selectOptions(unitSelect(), 'BT Yazılım');

    for (const field of [
      unitSelect(),
      categorySelect(),
      prioritySelect(),
      titleInput(),
      descriptionInput(),
    ]) {
      expect(field).toHaveAttribute('aria-required', 'true');
    }
    unitSelect().focus();
    await user.tab();
    expect(categorySelect()).toHaveFocus();
    await user.tab();
    expect(prioritySelect()).toHaveFocus();
    await user.tab();
    expect(titleInput()).toHaveFocus();
    await user.tab();
    expect(descriptionInput()).toHaveFocus();
    await user.tab();
    expect(submitButton()).toHaveFocus();
  });

  it('AC-15: the form is sent with the keyboard alone', async () => {
    const bodies = createSucceeds();
    const { user } = renderApp('/talepler/yeni');
    await fillValidForm(user);

    titleInput().focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByText('Talebiniz oluşturuldu: TLP-2026-000001')).toBeInTheDocument();
    expect(bodies).toHaveLength(1);
  });
});
