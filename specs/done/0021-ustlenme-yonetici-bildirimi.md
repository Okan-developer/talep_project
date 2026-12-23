# Spec 0021 — Üstlenilen talep için birim yöneticisine bildirim

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0021-plan.md`
- Self-critique: done (G1–G6, 2026-12-23, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-23, ön onay)

<!-- Ön onay (2026-12-23, Okan Özkan, sohbette): "tüm plan analiz ve testleri ve geliştirmeyi önerdiğin gibi kabul
     ediyorum … pr'a gelince bana haber ver". Netleştirme S1–S7 ayrıca açıkça kabul edildi. Öz-eleştiri ve spec onayı
     bu ön onayla kayda geçti. -->

## Intent
Spec 0020'den beri BT personeli, biriminin atanmamış "Birime İletildi" talebini kendine alabiliyor ("üstlenme");
ama birimin BT Birim Yöneticisi bunu ancak listeye bakarak öğreniyor, çünkü üstlenmede bildirim yalnızca talep
sahibine gidiyor (0020 S5; B-42). Bu spec ile personel bir talebi üstlendiğinde birimin aktif BT Birim
Yöneticileri uygulama içi bildirim alır. Başarı: yönetici, biriminde hangi işin kimin üzerine geçtiğini zilden
öğrenir ve tek tıkla talebe gider. Bilerek yapılmayanlar: yöneticinin kendi atamalarında yöneticilere bildirim,
e-posta ve diğer kanallar, bildirim tercihleri, talebi bırakma (B-41).

Netleştirme kararları (S1–S7, 2026-12-23, Okan Özkan, önerilerin tamamı kabul):
- S1: Alıcı, talebin biriminin olay anındaki aktif BT Birim Yöneticileridir; öbür birimin yöneticisi almaz.
- S2: Yeni bildirim türü, metni "Biriminizdeki talep üstlenildi"; Talep No, başlık ve işlemi yapan olarak
  üstlenenin adı mevcut düzende görünür.
- S3: 0015'teki kurallar geçerlidir: üstlenen (yönetici de olsa) kendi işlemi için, pasif kullanıcı hiç bildirim
  almaz; birden çok satıra uyan kişi tek bildirim alır — talep sahibi birimin yöneticisiyse mevcut "Talebiniz
  atandı" bildirimini alır.
- S4: Yalnızca üstlenme; yöneticinin yaptığı atama ve yeniden atamanın alıcıları değişmez.
- S5: Geriye dönük bildirim yoktur.
- S6: Bildirim üstlenmeyle aynı işlemde yazılır; biri yazılamazsa hiçbiri yazılmaz.
- S7: Tek spec; bölme gerekmez.

Öz-eleştiri G1–G6 işlendi (2026-12-23, Okan Özkan, ön onayla kabul): birimin birden çok yöneticisi varsa hepsi
alır (G1); öbür birimin yöneticisi olup bu birimin personeli olan kullanıcı yönetici bildirimi almaz (G2);
birimin yöneticisi olup personeli de olan kullanıcı kendini atama bölümünden atarsa bu bir atamadır, üstlenme
değildir — öbür yöneticiler bildirim almaz (G3); yöneticiliği sonradan kaldırılan kullanıcının bildirimi kalır,
tıklayınca görünürlük kuralı uygulanır (G4); talep sahibinin ve üstlenenin bugünkü bildirimleri değişmez (G5);
0020'nin "birim yöneticisi bildirim almaz" kararını bu spec değiştirir, o testin beklentisi buna göre güncellenir
(G6).

## Requirements
- R-1 **Olay ve alıcılar (BR-15).** Birimin personeli bir talebi üstlendiğinde (spec 0020), talebin biriminin
  aktif BT Birim Yöneticileri "Biriminizdeki talep üstlenildi" bildirimini alır:
  - birimin birden çok yöneticisi varsa hepsi alır (G1);
  - öbür birimin yöneticisi almaz; öbür birimin yöneticisi olup bu birimin personeli olan kullanıcı yönetici
    olarak almaz (G2);
  - rol ve aktiflik olay anındaki haliyle değerlendirilir.
- R-2 **Tekillik ve dışlamalar (S3).**
  - Üstlenen kişi, birimin yöneticisi de olsa, kendi üstlenmesi için bildirim almaz.
  - Pasif kullanıcı bildirim almaz.
  - Talep sahibi aynı zamanda birimin yöneticisiyse tek bildirim alır: mevcut "Talebiniz atandı".
- R-3 **Yalnızca üstlenme (S4).** Yöneticinin yaptığı atama ve yeniden atama — yönetici-personelin kendini atama
  bölümünden ataması dahil (G3) — yöneticilere bu bildirimi üretmez; o işlemlerin alıcıları değişmez.
- R-4 **Mevcut bildirimler (G5).** Üstlenmede talep sahibinin "Talebiniz atandı" bildirimi ve üstlenenin bildirim
  almaması 0020'deki gibi kalır; talep sahibi kendi talebini üstlenirse yalnızca yöneticiler bildirim alır.
- R-5 **İçerik ve görünürlük (BR-17).** Bildirim 0015 R-3'teki alanları taşır (olay metni, Talep No, başlık, işlemi
  yapanın adı, olay zamanı); başka alan taşımaz. Alıcı yönetici olay anında talebi görebilir. Bildirimden talebe
  gidiş bugünkü detay görünürlük kuralına tabidir; yöneticiliği sonradan kaldırılan ya da pasifleşen kullanıcının
  bildirimi listesinde kalır, tıklayınca aynı kural uygulanır (G4).
- R-6 **İşlemle birlikte (S6).** Yönetici bildirimi üstlenmeyle aynı işlemde yazılır: üstlenme başarısız olursa
  (ret, eşzamanlı ikinci üstlenme) bildirim oluşmaz; bildirim yazılamazsa üstlenme de olmaz.
- R-7 **Geriye dönük yok (S5).** Bu spec yayına girmeden önce yapılmış üstlenmeler için bildirim oluşmaz.

## User experience
- **Flow:**
  1. BT Yazılım personeli, biriminin atanmamış bir talebini detayda "Üstlen" ile alır (spec 0020).
  2. BT Yazılım biriminin yöneticisi, sonraki sayfa geçişinde ya da en geç 60 saniye içinde zilde okunmamış
     sayısının arttığını görür (0015 R-5).
  3. Zile tıklar; panelde "Biriminizdeki talep üstlenildi" bildirimi Talep No, başlık ve üstlenenin adıyla görünür.
  4. Bildirime tıklar; bildirim okundu olur, talebin detayı açılır (durum "Atandı", atanan üstlenen personel).
- **States:** Yeni ekran ya da durum yoktur; zil, panel ve Bildirimler sayfası 0015'teki durumlarıyla çalışır.
  Bu spec'e özgü olan yalnızca yeni olay metnidir; panelde ve Bildirimler sayfasında diğer metinler gibi görünür.
- **Design reference:** none — 0015'teki zil, panel ve Bildirimler sayfası olduğu gibi kullanılır; yalnızca yeni
  bir olay metni eklenir.
- **Accessibility:** 0015'teki kurallar değişmez; yeni etkileşim yoktur. Yeni metin diğer bildirim metinleri gibi
  düz metindir ve ekran okuyucu tarafından okunur.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — kayıt bazlı görünürlük (BR-17): bildirim yalnızca olay
  anında talebi görebilen alıcıya oluşur (0015 R-4); öbür birimin yöneticisi talebin varlığını bildirimden öğrenmez.
- 0020 AC-6'daki "birim yöneticisi bildirim almaz" kararı bu spec'le değişir (G6). O davranışı doğrulayan testin
  beklentisi, yöneticilerin yeni bildirimi aldığını da doğrulayacak şekilde genişletilir; talep sahibine ve
  üstlenene dair beklentiler aynen kalır (zayıflatma yok).
- Atama, yeniden atama, oluşturma, işe başlama ve tamamlama bildirimleri değişmez; onları doğrulayan testler
  zayıflatılmaz.
- `docs/domain.md` BR-15'teki "Bugünkü durum" cümlesi üstlenmeyi kapsayacak şekilde güncellenir. B-42 kaydı bu işi
  kapatan commit'te `specs/backlog.md`'den silinir.
- Out of scope:
  - Yöneticinin atama ve yeniden atamasında öbür yöneticilere bildirim (S4).
  - Talebi bırakma (B-41).
  - E-posta ve diğer kanallar, bildirim tercihleri.
  - Yayından önce yapılmış üstlenmeler için bildirim (S5).
- Split: değerlendirildi, gerekmedi — tek kullanıcı yeteneği (birimde üstlenilen işten haberdar olmak), 5 kabul
  kriteri (S7).

## Acceptance criteria
- [x] AC-1 — BT Yazılım personeli bir BT Yazılım talebini üstlenince BT Yazılım biriminin bütün aktif BT Birim
  Yöneticileri "Biriminizdeki talep üstlenildi" bildirimini, işlemi yapan olarak üstlenenin adıyla alır; BT Sistem
  için aynısı geçerlidir. Öbür birimin yöneticisi, pasif yönetici ve öbür birimin yöneticisi olup bu birimin
  personeli olan kullanıcı bu bildirimi almaz. Talep sahibi "Talebiniz atandı" bildirimini almaya devam eder,
  üstlenen bildirim almaz.
- [x] AC-2 — Birimin yöneticisi olup personeli de olan kullanıcı üstlenirse kendisi bildirim almaz, birimin öbür
  aktif yöneticileri alır. Talep sahibi birimin yöneticisiyse tek bildirim alır ("Talebiniz atandı"). Talep sahibi
  personel kendi talebini üstlenirse yalnızca birimin yöneticileri bildirim alır.
- [x] AC-3 — Yöneticinin yaptığı atama ve yeniden atama — yönetici-personelin kendini atama bölümünden ataması
  dahil — "Biriminizdeki talep üstlenildi" bildirimi üretmez; bu işlemlerin alıcıları değişmez.
- [x] AC-4 — Yöneticinin bildirimi panelde ve Bildirimler sayfasında "Biriminizdeki talep üstlenildi" metnini,
  Talep No'yu, başlığı, üstlenenin adını ve zamanı gösterir; yanıtta talebin açıklaması, yorumu ya da dahili notu
  yer almaz. Bildirime tıklamak onu okundu yapar ve talebin detayını açar. Yöneticiliği sonradan kaldırılan
  kullanıcının bildirimi listesinde kalır ve tıklayınca "Talep bulunamadı" görünür.
- [x] AC-5 — Reddedilen ya da eşzamanlı yarışı kaybeden üstlenme yönetici bildirimi oluşturmaz; yönetici bildirimi
  yazılamazsa üstlenme olmaz (talep, geçmiş, denetim kaydı ve bildirimler değişmez). Bu spec'ten önceki
  üstlenmeler için geriye dönük bildirim oluşmaz: değişiklik geçmiş için bildirim üreten bir veri taşıma içermez.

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
| Fix rounds | 0 (review r1 yalnız Info; I-3 plan kanıt satırıyla kapandı) |
| Review findings: real / noise / deferred | 1 / 6 / 0 (review r1: I-3 real, I-1, I-2 noise; VERIFY: F-1…F-4 noise) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
