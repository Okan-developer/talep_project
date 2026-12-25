# Spec 0024 — "İşlem" bölümü yalnızca son adımın atıldığı talepte kalır (mini)

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0024-plan.md`
- Self-critique: done (G1–G3, 2026-12-25, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-25, ön onay)
- Source: B-44 (`specs/backlog.md`; B-43 review round 2 L-1)
- Design: none — mevcut "İşlem" bölümü; değişen yalnızca hangi talepte görüneceği
- Supersedes: none

<!-- Ön onay (2026-12-25, Okan Özkan, sohbette): "B-44'ü spec 0024 olarak başlat, PR'da haber ver"; kalıcı kural
     (2026-12-24): analiz, plan ve test önerilerinin tamamı kabul, PR'a kadar hiçbir kapıda durulmaz. Hassas alan
     değil (yalnızca ekran; yetki sunucuda): lite modda netleştirme taslağa katlandı, S1–S2 ve G1–G3 bu ön onayla
     kayda geçti. -->

## Intent
BT personeli bir talepte son adımı attıktan sonra (ör. "Tamamla"), kendisine atanmış ama artık işlem yapılamayan başka
bir talebi (ör. tamamlanmış) açınca detayda düğmesiz ve notsuz boş bir "İşlem" bölümü görüyor (B-44). Bölüm, son
adımın sonucunu göstermek için yalnızca o adımın atıldığı talepte kalmalı. Başarı: işlem yapılamayan bir talepte
"İşlem" bölümü hiç görünmez; adımın atıldığı talepte sonuç notu bugünkü gibi görünür.

Netleştirme kararları (S1–S2, 2026-12-25, Okan Özkan, ön onayla kabul):
- S1: Başka bir talebe geçip geri dönüldüğünde, işlem yapılamıyorsa adımın atıldığı talepte de bölüm kalmaz. Not tek
  seferliktir; geri dönüşte yeniden çizilen bölüm boş kalırdı (spec 0023 review r1 L-2'deki bırakma kuralıyla aynı).
- S2: Mini spec; tek davranış, ekran dışında değişiklik yok.

Öz-eleştiri G1–G3 (2026-12-25, Okan Özkan, ön onayla kabul): adım atılan talep başkasına yeniden atanırsa bölüm
bugünkü gibi gider (G1, spec 0011 review 1 M-1); işlem yapılabilen başka bir talep açılınca o talebin düğmeleri notsuz
görünür (G2, B-43); bırakmanın sonuç notu (spec 0023) değişmez (G3).

## Changed behavior
- [x] CB-1 — Personel bir talebi tamamladıktan sonra kendisine atanmış, işlem yapılamayan başka bir talebi açınca o
  talepte "İşlem" bölümü yoktur.
- [x] CB-2 — Personel tamamladığı talepten başka bir talebe geçip tamamladığı talebe geri dönünce "İşlem" bölümü
  yoktur (S1).

## Preserved behavior
- [x] PB-1 — Adımın atıldığı talepte, sayfadan ayrılmadan, "İşlem" bölümü sonuç notunu gösterir (spec 0011, G2).
- [x] PB-2 — Adım atıldıktan sonra işlem yapılabilen başka bir talep açılınca o talebin düğmeleri notsuz görünür (B-43).
- [x] PB-3 — Adım atılan talep başkasına yeniden atanırsa "İşlem" bölümü gider (spec 0011 review 1 M-1); bırakmanın
  bölümü ve notu (spec 0023) değişmez.

## Out of scope
- Sunucu, API, yetki; "Üstlenme" ve "Atama" bölümleri.
- B-32 (istek sürerken odak).

## Definition of Done
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Criterion ↔ evidence table complete for CB-* **and** PB-* (UI: before/after screenshots, agent-captured, judged at SHIP)
- [x] Spec moved to `specs/done/` (immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 0 (review r1 clean; BUILD içinde bir typecheck düzeltmesi) |
| Review findings: real / noise / deferred | 0 / 0 / 0 |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
