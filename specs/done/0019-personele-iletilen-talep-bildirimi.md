# Spec 0019 — Birime iletilen talep için birim personeline bildirim

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0019-plan.md`
- Self-critique: done (G1–G5, 2026-12-21, Okan Özkan, önerilerin tamamı kabul; spec onayı: Okan Özkan, 2026-12-21)

## Intent
BT Yazılım ve BT Sistem personeli, spec 0018'den beri birimine iletilen ve atanmayı bekleyen talepleri Birim
Talepleri ekranında görüyor; ama yeni bir talebin geldiğini ancak ekranı yoklayarak öğreniyor, çünkü "birime
iletildi" bildirimini bugün yalnızca birimin BT Birim Yöneticileri alıyor (0015; B-38). Bu spec ile birime iletilen
talep için birimin aktif personeli de uygulama içi bildirim alır. Başarı: personel, birimine iş geldiğini
yöneticiden bağımsız olarak zilden öğrenir ve tek tıkla talebe gider. Bilerek yapılmayanlar: personelin talebi
kendine alması (B-37), e-posta ve diğer kanallar, bildirim tercihleri, talep atanınca bildirimin geri çekilmesi.

Netleştirme kararları (S1–S7, 2026-12-21, Okan Özkan, önerilerin tamamı kabul):
- S1: Alıcı, talebin biriminin aktif personelidir (`SoftwareStaff` → BT Yazılım, `SystemStaff` → BT Sistem;
  0018 S1 ile aynı tanım). Birim yöneticilerinin bildirimi değişmez.
- S2: Metin yöneticilerinkiyle aynıdır: "Biriminize yeni talep geldi".
- S3: 0015'teki kurallar geçerlidir: birden çok alıcı satırına uyan kişi (ör. hem yönetici hem personel) tek
  bildirim alır; işlemi yapan kendi işlemi için, pasif kullanıcı hiç bildirim almaz.
- S4: Talep sonradan başkasına atanınca bildirim silinmez, değişmez; tıklayınca bugünkü "Talep bulunamadı"
  ekranı açılır (0015 R-4).
- S5: Olay, bugün var olan tek "birime iletildi" anıdır: 0 adımlı akışla oluşturulup doğrudan birime iletilen
  talep. Son onayla birime iletilme (BR-5) onay motoru spec'inin kararıdır; `docs/domain.md` BR-15'e not düşülür.
- S6: Geriye dönük bildirim yoktur.
- S7: Tek spec; bölme gerekmez.

Öz-eleştiri G1–G5 işlendi (2026-12-21, Okan Özkan, önerilerin tamamı kabul): bir birimin yöneticisi olup öbür
birimin personeli olan kullanıcı öbür birimin personeli olarak bildirim alır (G1); rolü sonradan kaldırılan
personelin eski bildirimleri kalır (G2); alıcı sayısına üst sınır yoktur (G3); personelin bildirimi yöneticininkiyle
aynı türdedir (G4); geriye dönük yokluğun kanıtı netleşti (G5).

## Requirements
- R-1 **Olay ve alıcılar (BR-15).** Bir talep oluşturulup 0 adımlı akışla doğrudan birime iletildiğinde, 0015
  R-2'deki alıcılara (talebin biriminin aktif BT Birim Yöneticileri) ek olarak talebin biriminin aktif personeli
  de "Biriminize yeni talep geldi" bildirimini alır:
  - BT Yazılım talebinde `SoftwareStaff` rolündeki, BT Sistem talebinde `SystemStaff` rolündeki aktif kullanıcılar;
  - öbür birimin personeli almaz;
  - rol ve aktiflik olay anındaki haliyle değerlendirilir;
  - bir birimin yöneticisi olup öbür birimin personeli olan kullanıcı, öbür birimin talebi için personel olarak
    bildirim alır (talebi 0018 R-1'le görür; Birim Talepleri listesinde çıkmaması 0018 G5'in kararıdır) (G1).
- R-2 **Tekillik ve dışlamalar.** 0015 R-2'deki kurallar bu alıcılar için de geçerlidir:
  - talebi oluşturan kişi (birimin personeli ya da yöneticisi olsa da) bildirim almaz;
  - pasif kullanıcı bildirim almaz;
  - hem yönetici hem personel olarak alıcıya uyan kişi tek bildirim alır.
- R-3 **Onay bekleyen talep.** Onay bekleyen (akışında en az bir adım olan) talep için personel bildirim almaz;
  yöneticiler için de bugünkü gibi bildirim oluşmaz.
- R-4 **İçerik ve görünürlük (BR-17).** Bildirim 0015 R-3'teki alanları taşır (olay metni, Talep No, başlık,
  işlemi yapanın adı, olay zamanı); başka alan taşımaz. Alıcı personel, olay anında talebi 0018 R-1'deki kuralla
  görebilir. Bildirimden talebe gidiş bugünkü detay görünürlük kuralına tabidir: talep o arada başkasına atanmış
  ya da durumu değişmişse "Talep bulunamadı" ekranı açılır; bildirim silinmez, değişmez. Personel rolü sonradan
  kaldırılan ya da pasifleşen kullanıcının eski bildirimleri de listesinde kalır; tıklayınca aynı kural uygulanır
  (G2).
- R-5 **İşlemle birlikte.** Personel bildirimi, talebin oluşturulmasıyla birlikte oluşur (0015 R-9): oluşturma
  başarısız olursa bildirim oluşmaz; bildirim oluşturulamazsa talep de oluşmaz.
- R-6 **Geriye dönük yok.** Bu spec yayına girmeden önce birime iletilmiş talepler için personele bildirim
  oluşmaz.

## User experience
- **Flow:**
  1. Bir kullanıcı, 0 adımlı akışı olan bir kategoride BT Yazılım (ya da BT Sistem) talebi oluşturur.
  2. Birimin personeli herhangi bir sayfadayken, sonraki sayfa geçişinde ya da en geç 60 saniye içinde zilde
     okunmamış sayısının arttığını görür (0015 R-5).
  3. Zile tıklar; panelde "Biriminize yeni talep geldi" bildirimi Talep No ve başlıkla görünür.
  4. Bildirime tıklar; bildirim okundu olur, talebin detayı açılır.
- **States:** Yeni ekran ya da durum yoktur; zil, panel ve Bildirimler sayfası 0015'teki durumlarıyla çalışır.
  Bu spec'e özgü durum: talep o arada atanmışsa bildirimden gidişte "Talep bulunamadı" ekranı.
- **Design reference:** none — 0015'teki zil, panel ve Bildirimler sayfası olduğu gibi kullanılır; yeni metin
  yoktur.
- **Accessibility:** 0015'teki kurallar değişmez; yeni etkileşim yoktur.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — kayıt bazlı görünürlük (BR-17): bildirim yalnızca olay
  anında talebi görebilen alıcıya oluşur (0015 R-4); öbür birimin personeli, pasif ya da rolü kaldırılmış
  personel talebin varlığını bildirimden öğrenmez.
- 0015'teki "birime iletildi" bildiriminin alıcı listesi genişler; 0015'in bu olayı doğrulayan testleri yöneticiler
  için olduğu gibi kalır, personel için yeni testler eklenir (zayıflatma yok).
- `docs/domain.md` BR-15'teki "Bugünkü durum" cümlesi personeli kapsayacak şekilde güncellenir; son onayla birime
  iletilmenin (BR-5) alıcıları onay motoru spec'ine bırakılır (S5). B-38 kaydı, bu işi kapatan commit'te
  `specs/backlog.md`'den silinir.
- Bir oluşturma işleminin yazdığı bildirim sayısı birimin aktif personel sayısıyla doğrusal artar; üst sınır yoktur
  (demo ölçeği, B-2) (G3).
- Personelin bildirimi yöneticininkiyle aynı türde ve aynı metindedir; zil, panel ve sayfada ayırt edilmez (S2, G4).
- Out of scope:
  - Personelin talebi kendine alması ("üstlen") — B-37.
  - Talep atanınca personel bildirimlerinin geri çekilmesi, silinmesi ya da okundu yapılması (S4).
  - Onay sonrası birime iletilme bildirimi (onay motoru spec'i; S5).
  - E-posta ve diğer kanallar, bildirim tercihleri, ayrı personel metni (S2).
  - Yayından önce iletilmiş talepler için bildirim (S6).
- Split: değerlendirildi, gerekmedi — tek kullanıcı yeteneği (birime gelen talepten haberdar olmak), 6 kabul
  kriteri (S7).

## Acceptance criteria
- [x] AC-1 — 0 adımlı akışla oluşturulup birime iletilen BT Yazılım talebi için BT Yazılım biriminin bütün aktif
  `SoftwareStaff` kullanıcıları "Biriminize yeni talep geldi" bildirimi alır; BT Sistem talebinde aynısı
  `SystemStaff` kullanıcıları için geçerlidir. Öbür birimin personeli, pasif personel ve personel rolü kaldırılmış
  kullanıcı almaz. Öbür birimin yöneticisi olup bu birimin personeli olan kullanıcı alır. Birimin aktif BT Birim
  Yöneticileri bugünkü gibi bildirim almaya devam eder.
- [x] AC-2 — Talebi birimin personeli oluşturursa kendisi bildirim almaz, birimin diğer aktif personeli alır. Aynı
  birimin hem yöneticisi hem personeli olan kullanıcı tek bildirim alır.
- [x] AC-3 — Onay bekleyen bir talep için birimin personeli de yöneticisi de bildirim almaz.
- [x] AC-4 — Personelin bildirimi olay metnini, Talep No'yu, başlığı, talebi oluşturanın adını ve zamanı
  gösterir; yanıtta talebin açıklaması, yorumu ya da dahili notu yer almaz. Bildirime tıklamak onu okundu yapar
  ve talebin detayını açar. Talep o arada başka bir personele atanmışsa tıklayınca "Talep bulunamadı" görünür ve
  bildirim personelin listesinde kalır; personel rolü sonradan kaldırılan kullanıcının bildirimi de listesinde
  kalır ve tıklayınca "Talep bulunamadı" görünür.
- [x] AC-5 — Talebin oluşturulması başarısız olursa hiçbir personel bildirimi oluşmaz; personel bildirimi
  yazılamazsa talep oluşmaz.
- [x] AC-6 — Bu spec'ten önce birime iletilmiş talepler için personele geriye dönük bildirim oluşmaz: önceden
  iletilmiş bir talep varken yeni bir talep oluşturulunca personel yalnızca yeni talep için bildirim alır; değişiklik
  geçmiş talepler için bildirim üreten bir veri taşıma içermez (G5).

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
| Fix rounds | 1 (fix-1: review r1 L-1, I-1) |
| Review findings: real / noise / deferred | 2 / 2 / 0 (round 1: L-1, I-1 real; round 2: temiz; VERIFY: F-1, F-2 noise) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
