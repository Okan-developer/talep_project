# Spec 0014 — Test host'unda açılış migration hatası net hatayla düşer

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0014-plan.md`
- Self-critique: done (G1–G3, 2026-12-11, Okan Özkan, önerilerin tamamı kabul; spec onayı: Okan Özkan, 2026-12-11)

## Intent
Geliştirici ve CI, entegrasyon testlerinin neden düştüğünü ilk bakışta görmek istiyor. Bugün API açılırken
veritabanı migration'ı (ya da Development ortamında demo kullanıcı tohumu) başarısız olursa API bunu yalnızca
loglayıp açılmaya devam ediyor (spec 0001, AC-5). Testlerde bu log kimsenin önüne gelmiyor ve testler gerçek
nedeni göstermeden "relation ... does not exist" gibi ilgisiz hatalarla toplu düşüyor (B-29; 0010 review r3
L-1). Başarı: açılış migration'ı ya da tohumu başarısız olan bir test, o başarısızlığın asıl nedeniyle
düşer. Bilerek yapılmayanlar: üründe API'nin veritabanı olmadan açılması (0001 AC-5) değişmez; paralel test
sınıfı sayısının sınırlanması ve `Timeout = 60` ayarına dokunmak kapsam dışıdır.

Netleştirme kararları (S1–S5, 2026-12-11, Okan Özkan, önerilerin tamamı kabul):
- S1: Kural, test veritabanına bağlanan bütün test host'larına varsayılan olarak uygulanır; veritabanı
  olmadan açılmayı bilerek sınayan testler bunu açıkça belirtir (ör. veritabanına ulaşılamayan sistem
  durumu testi).
- S2: Ürün davranışı değişmez: API veritabanı olmadan açılır ve hatayı loglar (0001 AC-5).
- S3: Test, asıl hatanın türünü ve mesajını gösterir; sonraki ilgisiz "relation does not exist" hatası
  asıl neden olarak görünmez.
- S4: Düşüş host açılırken olur: test ilk isteğini yapmadan önce asıl hatayla durur.
- S5: Paralellik sınırı kapsam dışı; asıl neden görünür olduktan sonra ölçümle gerekirse ayrı kayıt açılır.

Öz-eleştiri G1–G3 işlendi (2026-12-11, Okan Özkan, önerilerin tamamı kabul): kural yalnızca açılış anını
kapsar, testin başarılı açılıştan sonra kendi yaptığı şema değişiklikleri kapsam dışıdır (R-5); Docker ya da
konteyner açılamazsa takımın bağlantı hatasıyla düşmesi istenen davranıştır; AC-1–AC-3 açılışı kasıtlı bozan
testlerle kanıtlanır, yöntemi plan seçer.

## Requirements
- R-1 **Net düşüş.** Bir test API'yi bir test veritabanıyla başlattığında açılıştaki migration ya da
  demo kullanıcı tohumu başarısız olursa, test host açılırken düşer. Hata asıl başarısızlığın türünü ve
  mesajını içerir.
- R-2 **Bilinçli istisna.** Veritabanı olmadan ya da açılışı başarısız olacak şekilde açılmayı bilerek
  sınayan bir test bu kuralı açıkça kapatır; kapatma testin kendisinde okunur. Kapatmayan her test R-1'e
  tabidir.
- R-3 **Kapsam.** Kural, entegrasyon testlerinde API'yi başlatan her test host'u için geçerlidir (ortak
  test host'u ve ondan türemeyen özel host'lar dahil).
- R-4 **Ürün değişmez.** Üründe API'nin açılış davranışı aynı kalır: migration başarısız olursa API açılır,
  hatayı loglar, sistem durumu "veritabanı kullanılamıyor" gösterir (0001 AC-5).
- R-5 **Başarılı açılış etkilenmez.** Migration başarılıysa testlerin davranışı ve sonuçları değişmez; hiçbir
  test atlanmaz, zayıflatılmaz. Başarılı açılıştan sonra testin kendi yaptığı şema değişiklikleri (ör.
  şemayı silen sistem durumu testi) bu kuralın kapsamı dışındadır (G1).

## User experience
none — no user interface. (Kullanıcısı geliştirici ve CI: görünen tek şey testin hata çıktısıdır.)

## Constraints & out of scope
- Sensitive area: yok — test altyapısı; ürün kodunun davranışı değişmez.
- Test veritabanının konteyneri açılamazsa (ör. Docker kapalı) testlerin bu bağlantı hatasıyla düşmesi
  istenen davranıştır (G2).
- AC-1–AC-3'ün her biri açılışı kasıtlı bozan bir testle kanıtlanır; bozma yöntemini plan seçer (G3).
- B-29 kaydı bu işi kapatan commit'te `specs/backlog.md`'den silinir.
- Out of scope:
  - Paralel test sınıfı sayısını sınırlamak (S5).
  - `PostgresFixture`'daki `Timeout = 60` ayarını değiştirmek ya da kaldırmak.
  - Üründe açılış migration davranışı (0001 AC-5).
  - Migration hatası dışındaki test kararsızlıkları.
- Split: değerlendirildi, gerekmedi — tek yetenek, 5 kabul kriteri.

## Acceptance criteria
- [x] AC-1 — Test veritabanına bağlanan bir test host'unda açılış migration'ı başarısız olursa test, host
  açılırken düşer; hata çıktısında asıl hatanın türü ve mesajı görünür, "relation ... does not exist"
  görünmez.
- [x] AC-2 — Development ortamında açılan bir test host'unda demo kullanıcı tohumu başarısız olursa AC-1'deki
  gibi asıl nedenle düşer.
- [x] AC-3 — Ortak test host'undan türemeyen özel bir test host'u (ör. farklı imza anahtarlı host) da AC-1'e
  uyar.
- [x] AC-4 — Veritabanına ulaşılamayan sistem durumu testi kuralı açıkça kapatır ve geçer; API'nin
  veritabanı olmadan açıldığını ve hatayı logladığını kanıtlayan mevcut testler (0001 AC-5) değişmeden geçer.
- [x] AC-5 — Başarılı açılışta bütün entegrasyon testleri `scripts/check` içinde yeşildir; hiçbir test
  atlanmamış, silinmemiş ya da assert'i zayıflatılmamıştır.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed (`docs/conventions.md` Known traps: `StartupFailureGuard`)
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 0 |
| Review findings: real / noise / deferred | 0 / 0 / 0 (round 1 tek geçiş: temiz, VERIFY tablosu 5/5 PASS) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
