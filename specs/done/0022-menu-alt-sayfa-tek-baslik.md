# Spec 0022 — Menüde alt sayfanın bölümü seçili, "bulunamadı" ekranlarında tek başlık

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0022-plan.md`
- Self-critique: done (G1–G4, 2026-12-24, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-24, ön onay)

<!-- Ön onay (2026-12-24, Okan Özkan, sohbette): "B-22 ve B-6'yı spec 0022 olarak başla, tüm analiz, plan, test
     aşamalarını senin önerilerinle kabul ediyorum, bana sadece PR onay aşamasında bildir". Hassas alan olmadığı için
     lite modda netleştirme taslağa katlandı; S1–S4 ve G1–G4 bu ön onayla kayda geçti. -->

## Intent
Sistem yöneticisi bir kullanıcıyı düzenlerken ya da yeni kullanıcı oluştururken yan menüde hiçbir öğe seçili
görünmüyor; nerede olduğunu menüden okuyamıyor (B-22). Ayrıca "Sayfa bulunamadı", "Kullanıcı bulunamadı" ve "Talep
bulunamadı" ekranlarında aynı metin hem sayfa başlığı hem kutu başlığı olarak iki kez yazılıyor; ekran okuyucu
kullanıcısı aynı başlığı iki kez duyuyor (B-6, B-22). Bu spec ile alt sayfadayken menüde ait olduğu bölüm seçili
görünür ve bu üç ekranda tek başlık kalır. Başarı: kullanıcı yönetimi alt sayfalarında menü "Kullanıcı Yönetimi"ni
gösterir; "bulunamadı" ekranları tek başlıkla okunur. Bilerek yapılmayanlar: talep detayının bir menü öğesine
bağlanması, menü düzeni ya da görünümünde başka değişiklik, "Yetki yok" ve "Bu ekran hazırlanıyor" ekranları
(başlık ve kutu metinleri zaten farklı).

Netleştirme kararları (S1–S4, 2026-12-24, Okan Özkan, ön onayla kabul):
- S1: Yalnızca menüde karşılığı olan bölümün alt sayfaları o bölümü seçili gösterir. Bugün bu yalnızca "Kullanıcı
  Yönetimi"dir: yeni kullanıcı ve kullanıcı düzenleme sayfaları. Talep detayı Taleplerim, Birime İletilenler, Bana
  Atananlar ve bildirimlerden açılabildiği için hiçbir menü öğesini seçili göstermez; "Tüm Talepler" adres benzerliği
  yüzünden seçili olmaz. Bildirimler sayfası menüde değildir, seçili öğe yoktur (bugünkü gibi).
- S2: Ekran okuyucu için ayrım korunur: menü öğesinin kendi sayfasında öğe "geçerli sayfa" olarak, alt sayfasında
  "geçerli konum" olarak duyurulur. Görsel vurgu ikisinde aynıdır.
- S3: Üç "bulunamadı" ekranında sayfa başlığı kalır; kutudaki ikinci başlık kaldırılır. Kutuda simge, açıklama ve geri
  dönüş bağlantısı aynen durur.
- S4: Tek spec; iki backlog maddesi (B-6, B-22) aynı commit dizisinde kapanır, bölme gerekmez.

Öz-eleştiri G1–G4 işlendi (2026-12-24, Okan Özkan, ön onayla kabul): mobil menü masaüstü menüyle aynı listeyi
kullanır, aynı kural geçerlidir (G1); daraltılmış menüde de seçili görünüm aynıdır (G2); "Talep bulunamadı"
ekranındaki odak davranışı (talep ekrandayken erişim kaybedilirse odak başlığa gider, spec 0010) değişmez (G3);
"Yeni Talep Oluştur" adresi "Tüm Talepler" adresinin altında görünse de yalnızca "Yeni Talep Oluştur" seçili kalır
(G4).

## Requirements
- R-1 **Alt sayfada bölüm seçili (S1, S2).** Yeni kullanıcı ve kullanıcı düzenleme sayfalarında — kullanıcı
  bulunamadığında dahil — yan menüde "Kullanıcı Yönetimi" seçili görünür ve "geçerli konum" olarak duyurulur.
  Kullanıcı listesinde "geçerli sayfa" olarak duyurulmaya devam eder. Başka hiçbir öğe seçili görünmez.
- R-2 **Diğer sayfalar değişmez (S1, G4).** Menü öğeleri kendi sayfalarında bugünkü gibi seçili ve "geçerli sayfa"
  olarak duyurulur. "Yeni Talep Oluştur" sayfasında yalnızca o öğe seçilidir. Talep detayında ve Bildirimler
  sayfasında hiçbir öğe seçili değildir.
- R-3 **Aynı kural her menüde (G1, G2).** Masaüstü, daraltılmış ve mobil menü aynı davranır.
- R-4 **Tek başlık (S3).** "Sayfa bulunamadı", "Kullanıcı bulunamadı" ve "Talep bulunamadı" ekranlarında yalnızca
  sayfa başlığı vardır; aynı metinle ikinci bir başlık yoktur. Açıklama ve geri dönüş bağlantısı durur.
- R-5 **Odak davranışı değişmez (G3).** "Talep bulunamadı" ekranı ekrandaki talebin yerine geçtiğinde odak sayfa
  başlığına gider (spec 0010).

## User experience
- **Flow:**
  1. Sistem yöneticisi menüden "Kullanıcı Yönetimi"ne gider; öğe seçilidir.
  2. Listeden bir kullanıcıyı açar ya da "Yeni kullanıcı"ya basar; menüde "Kullanıcı Yönetimi" seçili kalır.
  3. Bilinmeyen bir kullanıcı adresi açılırsa "Kullanıcı bulunamadı" tek başlıkla, açıklama ve "listeye dön"
     bağlantısıyla görünür; menüde "Kullanıcı Yönetimi" seçilidir.
  4. Bilinmeyen bir adreste "Sayfa bulunamadı", görülemeyen bir talepte "Talep bulunamadı" tek başlıkla görünür.
- **States:** Yeni ekran ya da durum yoktur. Değişen yalnızca menünün seçili görünümü ve üç "bulunamadı" ekranının
  başlık yapısıdır; yükleniyor, hata ve yetki yok durumları bugünkü gibidir.
- **Design reference:** none — the flow above is the design; mevcut menü vurgusu ve boş durum kutusu kullanılır.
- **Accessibility:** Menü öğesi kendi sayfasında "geçerli sayfa", alt sayfada "geçerli konum" olarak duyurulur (S2).
  "Bulunamadı" ekranlarında başlık hiyerarşisi tek ana başlıktır. Klavye yolu ve odak halkaları değişmez.

## Constraints & out of scope
- Hassas alan değildir (`docs/domain.md`): menüde öğe göstermek ya da seçili göstermek yalnızca kullanıcı
  deneyimidir; yetkiyi sunucu denetler (`docs/security.md`). Menü öğelerinin izinle gizlenmesi değişmez.
- Sunucu, API ve veritabanı değişmez.
- Mevcut testler zayıflatılmaz; "bulunamadı" başlıklarını ve menü vurgusunu doğrulayan testler aynen geçer.
- B-6 ve B-22 kayıtları bu işi kapatan commit'te `specs/backlog.md`'den silinir.
- Out of scope:
  - Talep detayını bir menü öğesine bağlamak (S1).
  - "Yetki yok" ve "Bu ekran hazırlanıyor" ekranları (başlık ve kutu metinleri farklı).
  - Menü düzeni, sırası ya da görünümünde başka değişiklik.
- Split: değerlendirildi, gerekmedi — tek kullanıcı yeteneği (sayfada nerede olduğunu okumak), 3 kabul kriteri (S4).

## Acceptance criteria
- [x] AC-1 — Yeni kullanıcı sayfasında, bir kullanıcının düzenleme sayfasında ve bilinmeyen bir kullanıcının
  "Kullanıcı bulunamadı" ekranında yan menüde "Kullanıcı Yönetimi" seçili görünür ve "geçerli konum" olarak
  işaretlidir; başka hiçbir öğe seçili değildir. Kullanıcı listesinde öğe "geçerli sayfa" olarak işaretlidir. Mobil
  menüde de aynısı geçerlidir.
- [x] AC-2 — Menü öğeleri kendi sayfalarında "geçerli sayfa" olarak seçili kalır. "Yeni Talep Oluştur" sayfasında
  "Tüm Talepler" seçili değildir. Bir talebin detayında ve Bildirimler sayfasında hiçbir menü öğesi seçili değildir.
- [x] AC-3 — "Sayfa bulunamadı", "Kullanıcı bulunamadı" ve "Talep bulunamadı" ekranlarında o metinle tek bir başlık
  vardır (sayfa başlığı); açıklama ve geri dönüş bağlantısı görünür. "Talep bulunamadı" ekrandaki talebin yerine
  geçtiğinde odak sayfa başlığındadır.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 0 (review r1 clean; BUILD içinde bir typecheck düzeltmesi) |
| Review findings: real / noise / deferred | 0 / 2 / 0 (review r1: I-1, I-2 noise) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
