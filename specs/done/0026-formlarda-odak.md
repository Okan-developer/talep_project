# Spec 0026 — Formlarda istek sürerken odak düğmede kalır (mini)

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0026-plan.md`
- Self-critique: done (G1–G3, 2026-12-28, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-28, ön onay)
- Source: B-45 (`specs/backlog.md`; spec 0025 netleştirme S2)
- Design: none — mevcut düğmeler ve soluk "bekliyor" görünümü; değişen yalnızca odak ve ekran okuyucu duyurusu
- Supersedes: 0015/AC-8, AC-9 yalnızca "Tümünü okundu işaretle" düğmesinin devre dışı mekanizması (S4); "işaretlenecek bir şey yokken basış bir şey göndermez" davranışı korunur

<!-- Ön onay (2026-12-28, Okan Özkan, sohbette): "Tamam 0026 için B-45 olur"; kalıcı kural (2026-12-24): analiz, plan ve
     test önerilerinin tamamı kabul, PR'a kadar hiçbir kapıda durulmaz. Hassas alan değil (yalnızca ekran; yetki
     sunucuda): lite modda netleştirme taslağa katlandı, S1–S4 ve G1–G3 bu ön onayla kayda geçti. -->

## Intent
Spec 0025 talep detayındaki düğmelerde odağı korudu; aynı sorun öteki formlarda sürüyor: giriş, Yeni Talep, kullanıcı
oluştur/düzenle, parola değiştir, pasifleştirme penceresi ve bildirimler. Bu ekranlarda bir düğmeye basılınca istek
sürerken düğme devre dışı kalıyor, odak sayfa gövdesine düşüyor; klavye ve ekran okuyucu kullanıcısı yerini kaybediyor.
Bu spec ile basılan düğme odakta kalır, bekleme metnini gösterir ve kullanılamaz olarak duyurulur; sonuç gelince odak
bugünkü gibi davranır.

Netleştirme kararları (S1–S4, 2026-12-28, Okan Özkan, ön onayla kabul):
- S1: Yöntem spec 0025 ile aynı: `Button pending` (`aria-disabled`, basışı yok sayar, odaklanabilir). `Button` olmayan iki
  düğme (demo kullanıcı satırı, bildirim satırı) aynı davranışı ortak bir yardımcıdan alır; görünümleri bugünkü soluk
  görünümdür.
- S2: Kapsam: giriş ("Giriş yap" ve demo kullanıcı düğmeleri), Yeni Talep "Talep Oluştur", kullanıcı oluştur
  "Oluştur", kullanıcı düzenle "Kaydet", parola değiştir (profil ve zorunlu parola değişikliği aynı formu kullanır),
  pasifleştirme/etkinleştirme penceresi (onay ve "Vazgeç"), bildirim zili ve Bildirimler sayfası ("Tümünü okundu
  işaretle" ve okunmamış bildirim satırı).
- S3: Sayfalama değişmez. İnceleme: sayfa değişince odak düğme beklemeye geçmeden önce listeye taşınıyor
  (`useListFilters.ts` changePage, `UsersPage.tsx` changePage, `NotificationsPage.tsx` changePage); filtre yüklenirken
  odak filtrededir. Odak kaybı yok; B-45'teki "sayfalama" desen benzerliğiyle yazılmıştı. Bugünkü davranış PB-3 ile korunur.
- S4: "Tümünü okundu işaretle" işaretlenecek bildirim yokken de gerçekten devre dışı değil, kullanılamaz olarak
  işaretlidir. Aksi hâlde başarılı işaretlemeden sonra okunmamış sayısı sıfıra inince düğme devre dışı kalır ve odak yine
  düşer. Basış bir şey göndermez.

Öz-eleştiri G1–G3 (2026-12-28, Okan Özkan, ön onayla kabul): Giriş formu beklerken formun yeniden gönderilmesi (alanda
Enter) ikinci istek göndermez; giriş formunda öteki formlardaki gibi bir gönderim koruması eklenir (G1). Pasifleştirme
penceresi işlem sürerken "Vazgeç" ve Esc ile kapanmaz (bugünkü kural) (G2). Yeni Talep'te birim seçilmeden kategori
alanının devre dışı olması istekle ilgili değildir, değişmez (G3).

## Changed behavior
- [x] CB-1 — Form gönderme düğmelerinde ("Giriş yap", "Talep Oluştur", kullanıcı "Oluştur", "Kaydet", "Parolayı
  değiştir") istek sürerken odak bekleme metnini gösteren düğmededir ve düğme kullanılamaz olarak işaretlidir
  (`aria-disabled="true"`).
- [x] CB-2 — Demo kullanıcı seçilince giriş sürerken odak basılan demo düğmesinde kalır; demo düğmeleri kullanılamaz
  olarak işaretlidir. Okunmamış bir bildirime basılınca okundu işaretlenirken odak o satırda kalır ve satır kullanılamaz
  olarak işaretlidir (zil paneli ve Bildirimler sayfası).
- [x] CB-3 — Pasifleştirme/etkinleştirme penceresinde onaylanınca işlem sürerken odak penceredeki "İşleniyor…"
  düğmesindedir; o düğme ve "Vazgeç" kullanılamaz olarak işaretlidir.
- [x] CB-4 — "Tümünü okundu işaretle"ye basılınca işaretleme sürerken ve bittikten sonra odak düğmede kalır; işaretlenecek
  bildirim yokken düğme kullanılamaz olarak işaretlidir (S4; zil paneli ve Bildirimler sayfası).

## Preserved behavior
- [x] PB-1 — İstek sürerken ikinci basış ya da formun yeniden gönderilmesi hiçbir şey göndermez; işaretlenecek bildirim
  yokken "Tümünü okundu işaretle" bir şey göndermez (G1, S4).
- [x] PB-2 — Sonuç gelince odak bugünkü gibidir: başarıda sayfa geçişi, alan hatasında alan (parola R-5a), pencere
  başarıyla kapanınca açan düğme, hata mesajları ve düğmenin yeniden kullanılabilir olması.
- [x] PB-3 — Sayfalamada sayfa değişince odak listeye geçer (S3, kod değişmez).
- [x] PB-4 — Pasifleştirme penceresi işlem sürerken "Vazgeç" ve Esc ile kapanmaz (G2); kategori alanı birim seçilmeden
  devre dışıdır (G3).

## Out of scope
- Sayfalama düğmeleri (S3).
- Sunucu, API, yetki; düğme metinleri ve görünümü.

## Definition of Done
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Criterion ↔ evidence table complete for CB-* **and** PB-* (UI: before/after screenshots, agent-captured, judged at SHIP)
- [x] Spec moved to `specs/done/` (immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 1 (A-3 test sırası, check zaman aşımı) + review L-1 ve VERIFY I-1 belge |
| Review findings: real / noise / deferred | 2 / 2 / 0 (review: L-1 real, I-1 noise; VERIFY: I-1 real, I-2 noise) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
