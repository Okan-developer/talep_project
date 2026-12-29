# Conventions

Yalnızca gerçek kurallar: her kural ya araçlarla zorlanır (tercih edilen) ya da review'da kontrol
edilir.

## Language
<!-- Set at bootstrap (step 0) and mirrored in AGENTS.md. Changing it later is allowed — edit both
     places; existing documents are not translated retroactively. -->
- Chat language (interviews, sessions): Türkçe (`tr`)
- Document language (docs/, specs, plans, ADRs, review and verify reports): Türkçe (`tr`)
- Always English (protocol, not prose): ANEW core files, template headings and field labels,
  `Status:` values (Draft / Approved / In progress / Shipped), `Approved by / on:`, `Source:`.
- Code identifiers, branch names, commit messages: İngilizce. Veritabanı tablo ve kolon adları da
  İngilizcedir.
- Kullanıcıya görünen tüm metinler Türkçedir. Frontend metinleri `frontend/src/shared/i18n`
  altındaki tek sözlükte tutulur; bileşenlere gömülmez. Backend hata mesajları da Türkçedir ve
  tek bir mesaj kataloğundan gelir.
- Agent messages (handoff summaries, refusals, `Next:` lines): chat language; command names, file
  paths and protocol fields verbatim.

## Language & framework versions
Kesin sürümler walking skeleton'da lockfile'larla (`packages.lock.json`, `package-lock.json`) ve
`global.json` ile sabitlenir.

- Backend: .NET 10 SDK (LTS, `global.json` ile sabit) · ASP.NET Core 10 · EF Core 10 + Npgsql ·
  PostgreSQL 17.
- Frontend: Node 24 LTS · npm · React 19 · TypeScript 5.9 (`strict: true`; TS 7 typescript-eslint ile henüz
  uyumsuz — plan 0001) · Vite · React Router ·
  TanStack Query · TanStack Table · React Hook Form + Zod · Tailwind CSS 4 · shadcn/ui · Lucide ·
  Recharts.
- Excel dışa aktarımı backend'de yapılır (ClosedXML).

## Naming
- C#: tipler, metotlar ve özellikler PascalCase; yerel değişkenler ve parametreler camelCase; arayüzler
  `I` önekiyle başlar. Klasör ve isim alanı yapısı: `TalepYonetim.<Module>.<Layer>`.
- TypeScript: değişken ve fonksiyonlar camelCase; tipler ve bileşenler PascalCase; bileşen
  dosyaları `PascalCase.tsx`; hook'lar `useX.ts`.
- Veritabanı: tablo ve kolonlar snake_case; her modülün kendi şeması vardır (ör. `requests.request`).
  Enum'lar string olarak saklanır.
- Testler: `<Sınıf/Bileşen>Tests` / `*.test.tsx`; test adları davranışı anlatır
  (`Approve_ByRequester_IsRejected`).

## Error handling
- Beklenen iş hataları (`Result` / `Error` tipi) değer olarak döner; beklenmeyen durumlar exception
  olarak fırlatılır ve global handler'da yakalanır.
- API her hatayı **RFC 9457 ProblemDetails** olarak döndürür: Türkçe `title`/`detail`, alan bazlı
  doğrulama hataları (`errors`) ve `traceId`. Eşleme: doğrulama → 400, kimlik doğrulama yok → 401,
  yetki yok → 403, bulunamadı → 404, durum/sıra/eşzamanlılık çakışması → 409.
- Stack trace, SQL, iç tip adları ve sistem yolları asla yanıta yazılmaz; yalnızca loglanır.
- Frontend: alan hataları form alanının altında, diğer hatalar toast ile gösterilir. Her veri
  ekranının boş, yükleniyor ve hata durumu vardır.

## Data rules
- Zaman: DB'de `timestamptz` (UTC); kodda `DateTimeOffset` kullanılır ve "şimdi" yalnızca
  `TimeProvider`'dan alınır. Ekranda `Europe/Istanbul` saat dilimi ve `tr-TR` biçimi kullanılır.
- Kimlikler: UUID v7. Talep No ayrı bir anahtardır; yılın sayaç satırından
  (`requests.request_number_counter`), talebi oluşturan transaction içinde atomik olarak üretilir
  (BR-13). Satır kilidi eşzamanlı talepleri sıraya sokar; geri alınan bir talep numarasını da geri
  verir, bu yüzden numaralar boşluksuzdur. Yıl, oluşturma anının Europe/Istanbul yılıdır (spec 0004).
- Eşzamanlılık: `Request` üzerinde iyimser eşzamanlılık (PostgreSQL `xmin`) kullanılır.
  `RequestApproval` için (talep, adım sırası) unique kısıtı vardır. Çakışma 409 döner (BR-8).
- SLA ve gecikme hesabı takvim günüyle yapılır.
- Durum değişiklikleri doğrudan alan atamasıyla yapılmaz; yalnızca domain metotlarıyla yapılır
  (geçiş tablosu bu metotlarda doğrulanır).

## Known traps
<!-- "<trap> — <what to do instead> — from <spec/finding>" -->
- Bir JSON yanıtında metnin kaçışlanıp kaçışlanmadığı yazıcının encoder ayarına bağlıdır
  (System.Text.Json'un varsayılanı ASCII dışını ve `+`'yı `\uXXXX` yapar; bugün bu API'nin
  problem+json çıktısı Türkçe harfleri kaçışlamıyor) — "yanıtta X yok" testlerinde ham metne
  güvenmeyin: gövdeyi `JsonDocument` ile çözüp değerlerde arayın ve `JsonEncodedText.Encode(...)`
  biçimini de kontrol edin — from spec 0007, review round 4 (M-1).
- Türkçe büyük/küçük harf (`I/ı/İ/i`): `ToUpper()`/`ToLower()` ve kültüre duyarlı karşılaştırmalar
  kod, enum ve anahtarları bozar — teknik karşılaştırmalarda `ToUpperInvariant` ve
  `StringComparison.Ordinal` kullanın; Türkçe arama/sıralamada `tr-TR` kültürünü bilinçli olarak
  seçin — from bootstrap.
- Npgsql `timestamptz` yalnızca UTC kabul eder — `DateTimeOffset` ya da `DateTime` (Kind=Utc)
  kullanın; `DateTime.Now` kullanmayın, saati `TimeProvider`'dan alın — from bootstrap.
- `BackgroundService` + `FakeTimeProvider`: `ExecuteAsync` thread pool'da başlar ve bir turun sonraki bekleyişi
  turun log satırından sonra kurulur; zamanı hemen ileri saran test bekleyişi kaçırır ve sahte saatte bir tur kayar —
  `Advance`'tan önce zamanlayıcının kurulduğunu bekleyin (ör. `CreateTimer`'ı zamanlayıcı kurulduktan sonra sayan bir
  sahte saat) — from spec 0027, review round 1 (L-1), round 2 (L2-1).
- TanStack Query `keepPreviousData` altında yeni anahtar yüklenirken `data` önceki anahtarın yanıtıdır
  (`isPlaceholderData`) — ekran adresten bir değeri kendisi düşürüyorsa (ör. bilinmeyen kişi → "Tümü") o
  yanıtı "sonuç yok" diye çizmeyin: yeni anahtarın ilk gerçek yanıtına ya da hataya kadar iskeleti tutun ve
  testte DOM'u yeni istek gönderilip tutulurken doğrulayın; adres değişti diye ekranın da değiştiğini
  varsaymayın — from spec 0017, review round 1 (M-1).
- TanStack Query `refetchInterval` testinde istek saymak, süren bir istek yüzünden hiç gönderilmeyen istekleri göremez
  (sonraki aralık süren isteğe bağlanır) — her aralıktan sonra `queryClient.isFetching({ queryKey })` 0 olana kadar
  bekleyin; `setInterval` sahteyse Testing Library `waitFor` yeniden denemez, gerçek `setTimeout` ile döngüyle bekleyin
  — from spec 0032, review round 1 (L-1).
- Vitest varsayılan olarak izleme (watch) modunda açılır — check içinde her zaman `vitest run`
  kullanın — from bootstrap.
- react-router `setSearchParams(fn)` `fn`'e çağrıldığı render'daki parametreleri verir, adresin o anki
  hâlini değil; zamanlayıcı ya da gecikmeli geri çağrıda eski render'ın kapanışı arada yapılan filtre
  değişikliklerini siler — gecikmeli çağrıyı `useEffectEvent` ile yapın — from 0009 ship review (I-1).
- dotnet build sunucuları ve MSBuild node'ları arkada açık kalır — `--disable-build-servers` ve
  `-nodeReuse:false` kullanın (check.conf) — from bootstrap.
- Windows'ta CRLF ve çalıştırma bitleri — `.gitattributes`'a uyun, `scripts/*` dosyalarını
  `git add --chmod=+x` ile ekleyin — from bootstrap.
- `dotnet format` her koşuda örtük ve kilitsiz bir restore yapar; bayat bir `packages.lock.json`'u
  sessizce yeniden yazar — check'te önce kilitli restore'lu build (`-p:RestoreLockedMode=true`),
  ardından `dotnet format --no-restore` koşun — from review 0001 round 2 L-1.
- İstemci tarafı iptal (AbortController / zaman aşımı) sunucuda `RequestAborted`'a bağlı işi de
  iptal eder — tamamlanması gereken yan etkiler (çıkışta oturum iptali gibi) istek iptal token'ına
  bağlanmaz — from review 0002 round 2 M-1.
- .NET regex'inde `\d` yalnızca 0–9 değildir, başka yazı sistemlerinin rakamlarını da eşler —
  biçim doğrulamasında `[0-9]` yazın — from plan 0004 BUILD (`RequestNumber`).
- .NET regex'inde `$` dizenin sonunda ve sondaki `\n`'den hemen önce de eşleşir — tam eşleşmede
  `\z` yazın — from review 0004 round 1 L-1 (A-3).
- Windows'ta büyük/küçük harf ayrımı olmadığından `OpenApi/` kaynak klasörü derleme çıktısı
  `openapi/` ile çakışır — kaynak klasörüne farklı bir ad verin (ör. `OpenApiTransformers/`) —
  from plan 0003 A-1.
- Kullanıcıya özel sunucu verisi TanStack Query önbelleğinde kalır; SPA içi yönlendirme (çıkış,
  yeni giriş) önbelleği temizlemez ve sonraki kullanıcı öncekinin verisini görür — her
  `QueryClient`'ı `scopeCacheToUser` ile bağlayın; oturumdaki kullanıcı değişince önbellek boşalır
  — from review 0004 round 1 H-1 (A-2).
- Veritabanının varsayılan collation'ı Türkçe sırayı ve İ/i, I/ı eşlemesini bilmez ("Çağla" "Cem"den
  önce gelir, "İSMAİL" "ismail"i bulmaz) — Türkçe sıralama ve aramada sütunu
  `EF.Functions.Collate(x, "tr-x-icu")` ile ICU Türkçe collation'ına alın, aranan terimi `tr-TR`
  kültürüyle küçültün; `LIKE` yerine `Contains` (strpos) kullanın ki `%` ve `_` joker olmasın — from
  plan 0005 BUILD (`UserListQuery`).
- PostgreSQL'de yabancı anahtarlı bir çocuk satır eklenirken ebeveyn satıra `FOR KEY SHARE` alınır;
  ebeveyni `FOR UPDATE` ile kilitleyip sonra çocuk satırları kilitleyen bir akış, çocuğu kilitleyip
  yeni çocuk ekleyen bir akışla (refresh token rotasyonu) deadlock'a girer — ebeveynin anahtarını
  (birincil anahtar ya da FK hedefi olabilecek unique kolon; ör. Identity'de `normalized_user_name`)
  değiştirmeyecekseniz `FOR NO KEY UPDATE` kullanın; yazmaları yine sıraya koyar, FK kontrolünü
  engellemez — from bug fix B-15/B-20, review round 1 M-1 (round 2 Info-1).
- Kaydırma kutusu (`overflow: auto` / `hidden`), içindeki öğenin dışa çizilen odak halkasını
  (`ring`, `outline`) kırpar; odak testleri yeşilken halka ekranda görünmez — halkayı kutunun
  kendisine çizin (`has-[>table:focus-visible]:ring-2`) — from spec 0008 (B-14 / N-1).
- PostgreSQL text parametresinde NUL (`\0`) reddedilir ve doğrulanmazsa 500 döner; ama arama
  kutusunda bütün kontrol karakterlerini (`char.IsControl`) reddetmek, tablodan yapıştırılan bir
  sekmeyle kalıcı alan hatası açar — arama parametresinde yalnızca NUL'u 400 yapın, diğerlerini
  yazıldığı gibi arayın, ekranda NUL'u aramaya katmayın; `char.IsControl` saklanan metin alanları
  içindir — from review 0009 round 2 L-1 (round 3 I-1, A-4).
- Çok sayıda Testcontainers sınıfı aynı anda konteyner açarken API host'unun test veritabanına ilk
  bağlantısı Npgsql'in varsayılan 15 sn bağlantı süresini aşabilir. API açılıştaki migration hatasını yalnızca loglar (spec 0001, AC-5) —
  test bağlantı dizesine daha uzun `Timeout` verin (`PostgresFixture`). Test host'ları (`AuthTestHost`, ürün
  uç noktalarını açan her özel `WebApplicationFactory`) `StartupFailureGuard`'ı kullanır: açılış migration'ı
  ya da demo tohumu başarısız olursa host asıl istisnayla (`StartupDatabaseFailureException`) düşer, test
  sonradan "relation ... does not exist" ile düşmez. Muafiyeti (`allowStartupDatabaseFailure: true`) yalnızca
  veritabanı olmadan açılmayı bilerek sınayan test alır — from review 0010 round 2 M-1 (A-3), spec 0014.

## Enforced by tooling
Walking skeleton bu araçları `scripts/check`'e bağlar:
- C#: `Nullable` etkin, `TreatWarningsAsErrors`, .NET analizörleri, `dotnet format --verify-no-changes`.
- Modül sınırları: NetArchTest mimari testleri (`docs/architecture.md`, Forbidden dependencies).
- TypeScript: `tsc --noEmit` (strict), ESLint (`import/no-restricted-paths` ile feature izolasyonu),
  Prettier kontrolü.
