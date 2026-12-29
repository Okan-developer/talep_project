# Spec 0032 — Bildirim zilinin gizli sekme kuralı testle korunur (mini)

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0032-plan.md`
- Self-critique: done (G1–G2, 2026-12-29, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-29, ön onay)
- Source: B-35 (`specs/backlog.md`; spec 0015, VERIFY F-1)
- Design: none — ekran ve davranış değişmez; yalnızca test güçlenir

<!-- Ön onay (2026-12-29, Okan Özkan, sohbette): "spec 0032 olarak B-35 ile devam edelim"; kalıcı kural (2026-12-24):
     analiz, plan ve test önerilerinin tamamı kabul, PR'a kadar hiçbir kapıda durulmaz. Hassas alan değil. Lite modda
     netleştirme taslağa katlandı, S1 ve G1–G2 bu ön onayla kayda geçti. -->

## Intent
Zil, okunmamış bildirim sayısını sekme görünürken 60 saniyede bir yeniden soruyor, sekme gizliyken sormuyor (spec 0015
R-5). Bu kuralın testindeki "gizli sekmede sorulmaz" yarısı kırmızıya düşemiyor: kontrol, olası bir isteğin yanıtı
gelmeden yapılıyor; kural bozulsa (`refetchIntervalInBackground: true`) test yine yeşil kalır (B-35). Bu spec ile test,
gizli sekmede sunucuya giden okunmamış sayısı isteklerini sayar; kural bozulunca kırmızıya döner. Üretim kodu değişmez.

Netleştirme kararı (S1, 2026-12-29, Okan Özkan, ön onayla kabul):
- S1 — Kanıt yanıtın zamanlamasına değil isteklerin sayısına dayanır: gizli dönemde iki 60 sn'lik aralık geçer, sonra
  sekme görünür olur ve bir aralık daha geçer; görünür aralığın isteği geldiğinde toplam istek sayısı tam olarak bir
  artmış olmalıdır. Süren bir istek sonraki aralığın yeni istek göndermesini engellediği için (TanStack Query) her
  aralıktan sonra süren sayım isteği kalmayana kadar beklenir; böylece gizli dönemde istek gönderen her aralık sayılır
  ve yanıtın gecikmesi sonucu değiştirmez (review round 1 L-1).

## Changed behavior
none — no observable behavior change (üretim kodu değişmez; yalnızca `NotificationBell.test.tsx` güçlenir).

## Preserved behavior
- [x] PB-1 — Sekme gizliyken 60 sn'lik aralıklar okunmamış sayısını sunucuya sormaz; test bu kural bozulunca
  (`refetchIntervalInBackground: true`) kırmızıya döner (S1).
- [x] PB-2 — Sekme görünürken 60 sn içinde yeni bildirim zilde görünür (spec 0015 AC-6).
- [x] PB-3 — Sayfa değişince sayı yeniden sorulur; zilin öteki testleri bugünkü gibi geçer (spec 0015 AC-6…AC-9).

## Out of scope
- Yenileme süresi ya da kuralın kendisi.
- Sekme yeniden görünür olunca hemen sorma (`refetchOnWindowFocus` uygulama genelinde kapalı; ayrı karar).

Öz-eleştiri G1–G2 (2026-12-29, Okan Özkan, ön onayla kabul): bozma deneyi (`refetchIntervalInBackground: true`) kayda
geçer, yoksa testin kırmızıya düşebildiği kanıtlanmış olmaz (G1); test yalnızca `setInterval` sahte saatini kullanır,
MSW yanıtları gerçek zamanda gelir; her aralıktan sonra süren istek kalmayana kadar gerçek zamanda beklendiği için sayım
yanıt süresine bağlı değildir (G2).

## Definition of Done
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Criterion ↔ evidence table complete for CB-* **and** PB-* (UI: before/after screenshots, agent-captured, judged at SHIP)
- [x] Spec moved to `specs/done/` (immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 1 (A-1: S1/G2 metni düzeltildi — review L-1) |
| Fix rounds | 2 (review r1 L-1; VERIFY r1 I-1 — yalnızca test ve belge) |
| Review findings: real / noise / deferred | 2 / 0 / 0 (review: L-1; VERIFY: I-1) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
