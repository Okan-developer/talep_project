# Spec 0028 — Kullanıcı aramasında NUL karakteri hata değil uyarı olur (mini)

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0028-plan.md`
- Self-critique: done (G1–G3, 2026-12-28, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-28, ön onay)
- Source: B-25 (`specs/backlog.md`; spec 0009 review round 1, L-1)
- Design: none — ekran değişmez; yalnızca adresteki ya da kutudaki NUL aramaya gönderilmez

<!-- Ön onay (2026-12-28, Okan Özkan, sohbette): "Spec 0028 için B-25 yapalım"; kalıcı kural (2026-12-24): analiz, plan
     ve test önerilerinin tamamı kabul, PR'a kadar hiçbir kapıda durulmaz. Hassas alan değil: yetki kurallarına
     dokunulmaz (uç zaten Kullanıcı Yönetimi iznini ister); lite modda netleştirme taslağa katlandı, S1–S2 ve G1–G3 bu ön
     onayla kayda geçti. -->

## Intent
Kullanıcı Yönetimi aramasına (`GET /api/admin/users?search=`) görünmez bir kontrol karakteri olan NUL (`%00`) gelince
PostgreSQL metni reddediyor ve sistem yöneticisi Türkçe bir uyarı yerine sunucu hatası (500) görüyor (B-25).
Taleplerim araması aynı sorunu spec 0009'da çözdü; bu spec aynı kuralı kullanıcı aramasına getirir: sunucu NUL'u
Türkçe alan hatasıyla reddeder, ekran NUL'u aramaya hiç göndermez. Öteki karakterler bugünkü gibi yazıldığı gibi aranır.

Netleştirme kararları (S1–S2, 2026-12-28, Okan Özkan, ön onayla kabul):
- S1: Yalnızca NUL reddedilir. Sekme gibi öteki kontrol karakterleri yazıldığı gibi aranır; hepsini reddetmek, yapıştırılan
  bir sekmeyle kalıcı bir alan hatası açar (spec 0009 review round 2 L-1, round 3 I-1 ile aynı gerekçe).
- S2: Ekran, adresten (`?ara=`) ya da kutudan gelen NUL'u aramadan atar; kullanıcı hiçbir zaman hata görmez. Sunucu
  kuralı doğrudan API çağıranlar içindir.

## Changed behavior
- [x] CB-1 — Aramada NUL olan istek (`?search=%00`, `?search=ab%00cd`) 400 ve `search` alanında "Bu alanda kullanılamayan
  bir karakter var." alır; 500 dönmez.
- [x] CB-2 — Adresteki (`/yonetim/kullanicilar?ara=d%00isk`) ya da kutuya yapıştırılan NUL aramaya gönderilmez; liste
  NUL'suz terimle gelir, ekranda hata görünmez; kutu NUL'suz terimi gösterir.

## Preserved behavior
- [x] PB-1 — Öteki kontrol karakterleri (sekme, `%07`) hata vermez, yazıldığı gibi aranır (S1) (G1).
- [x] PB-2 — Arama bugünkü gibi çalışır: ad ya da e-postanın herhangi bir parçası, Türkçe büyük/küçük harf duyarsız, baştaki
  ve sondaki boşluk kırpılır, `%` ve `_` düz karakterdir, boş arama süzmez (spec 0005 AC-3).
- [x] PB-3 — Öteki filtrelerin hataları (departman, rol, durum, sayfa) aynı yanıtta bugünkü gibi döner (G2).

## Out of scope
- Kullanıcı aramasına uzunluk sınırı (bugün yok; ayrı karar) (G3).
- Öteki listeler ve formlar.

Öz-eleştiri G1–G3 (2026-12-28, Okan Özkan, ön onayla kabul): sekme ve öteki kontrol karakterleri için bugünkü davranış
testle sabitlenir (G1); NUL hatası öteki filtre hatalarıyla birlikte tek yanıtta döner (G2); uzunluk sınırı bu spec'e
girmez, çünkü 500 üretmiyor ve spec 0005'in kararı (G3).

## Definition of Done
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Criterion ↔ evidence table complete for CB-* **and** PB-* (UI: before/after screenshots, agent-captured, judged at SHIP)
- [x] Spec moved to `specs/done/` (immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 0 |
| Review findings: real / noise / deferred | 0 / 0 / 0 |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
