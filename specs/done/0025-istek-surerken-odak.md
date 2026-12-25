# Spec 0025 — İstek sürerken odak düğmede kalır (mini)

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0025-plan.md`
- Self-critique: done (G1–G4, 2026-12-25, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-25, ön onay)
- Source: B-32 (`specs/backlog.md`; spec 0011 review r1 I-5, VERIFY V-2)
- Design: none — mevcut düğmeler ve soluk "bekliyor" görünümü; değişen yalnızca odak ve ekran okuyucu duyurusu
- Supersedes: none (spec 0010/0011/0012/0020/0023'teki "istek sürerken düğme bekler, ikinci basış bir şey göndermez" davranışı korunur; yalnızca odak eklenir)

<!-- Ön onay (2026-12-25, Okan Özkan, sohbette): "Tamam 0025 için B-32 olur"; kalıcı kural (2026-12-24): analiz, plan ve
     test önerilerinin tamamı kabul, PR'a kadar hiçbir kapıda durulmaz. Hassas alan değil (yalnızca ekran; yetki
     sunucuda): lite modda netleştirme taslağa katlandı, S1–S3 ve G1–G4 bu ön onayla kayda geçti. -->

## Intent
Talep detayında bir eyleme basıldığında ("İşleme al", "Tamamla", "Bırak", "Ata", "Üstlen", yorum "Gönder", "Tekrar
dene") istek sürerken düğme devre dışı kalıyor ve odağı kaybediyor; odak sayfa gövdesine düşüyor, Tab menünün başından
başlıyor (B-32). Klavye ve ekran okuyucu kullanıcısı nerede olduğunu kaybediyor. Bu spec ile istek sürerken odak
basılan düğmede kalır; düğme "…alınıyor" gibi bekleme metnini gösterir ve kullanılamaz olarak duyurulur. Sonuç gelince
odak bugünkü gibi sonuca geçer.

Netleştirme kararları (S1–S3, 2026-12-25, Okan Özkan, ön onayla kabul):
- S1: Yöntem: istek sürerken düğme gerçekten devre dışı bırakılmaz, "kullanılamaz" olarak işaretlenir (`aria-disabled`)
  ve basışı yok sayar; odaklanabilir kalır. Görünümü bugünkü soluk görünümdür. B-32'nin öteki seçeneği (odağı bölümün
  durum alanına taşımak) yeni bir öğe ve duyuru ekler; düğmede kalmak kullanıcının bastığı yerde kalmasıdır.
- S2: Kapsam talep detayındaki dört bölüm: İşlem (İşleme al, Tamamla, Bırak), Atama, Üstlenme, Yorumlar ve bu bölümlerin
  "Tekrar dene" düğmeleri. Aynı desen başka formlarda da var (Yeni Talep, giriş, kullanıcı oluştur/düzenle, parola
  değiştir, pasifleştirme penceresi, bildirimler); onlar yeni backlog maddesi B-45 olur.
- S3: Onay penceresiyle gönderilen eylemlerde (Tamamla, Bırak) pencere kapanınca odak, istek hâlâ sürüyorsa bekleyen
  düğmeye döner; sonuç önce gelmişse sonuçta kalır.

Öz-eleştiri G1–G4 (2026-12-25, Okan Özkan, ön onayla kabul): Atama'da kişi seçilmemişken "Ata" gerçekten devre dışı
kalır (istek yok; odak sorunu yok) (G1); bekleyen düğmeye Enter/Space ya da tıklama hiçbir şey göndermez, onay
penceresini de açmaz (G2); bir bölüm beklerken aynı bölümün öbür düğmesi de kullanılamaz olarak işaretlenir (spec 0023
review r1 L-1 metni korunur) (G3); Atama formunda seçim kutusunda Enter ile gönderme istek sürerken yine bir şey
göndermez (G4).

## Changed behavior
- [x] CB-1 — İşlem bölümünde "İşleme al"a basılınca istek sürerken odak "İşleme alınıyor…" düğmesindedir; düğme
  kullanılamaz olarak işaretlidir (`aria-disabled="true"`). Atama'da "Atanıyor…", Üstlenme'de "Üstleniliyor…",
  Yorumlar'da "Gönderiliyor…" için de aynısı geçerlidir.
- [x] CB-2 — "Tamamla" ve "Bırak" onay penceresinde onaylanınca, istek sürerken odak "Tamamlanıyor…" / "Bırakılıyor…"
  düğmesindedir ve düğme kullanılamaz olarak işaretlidir (S3).
- [x] CB-3 — Sunucuya ulaşılamadıktan sonra "Tekrar dene"ye basılınca istek sürerken odak "Tekrar dene"de kalır ve düğme
  kullanılamaz olarak işaretlidir (dört bölümde).

## Preserved behavior
- [x] PB-1 — İstek sürerken ikinci basış hiçbir şey göndermez; bekleyen düğme onay penceresini açmaz (G2).
- [x] PB-2 — Sonuç gelince odak bugünkü gibi sonuca geçer: başarı ve ret notu ya da "Tekrar dene" (spec 0008 kuralı).
- [x] PB-3 — Onay penceresinde "Vazgeç" ve Esc odağı açan düğmeye döndürür; Atama'da kişi seçilmemişken "Ata" devre dışıdır (G1).

## Out of scope
- Talep detayı dışındaki formlar ve düğmeler (S2) → B-45.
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
| Fix rounds | 1 (VERIFY L-1, L-2; yalnızca test) + review L-1 belge (A-2) |
| Review findings: real / noise / deferred | 3 / 3 / 0 (review: L-1 real, I-1 noise; VERIFY: L-1, L-2 real, I-1, I-2 noise) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
