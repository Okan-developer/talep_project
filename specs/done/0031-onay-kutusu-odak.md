# Spec 0031 — İşaretli onay kutusunun odak halkası dolgudan ayrılır (mini)

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0031-plan.md`
- Self-critique: done (G1–G3, 2026-12-29, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-29, ön onay)
- Source: B-21 (`specs/backlog.md`; spec 0005, VERIFY round 1, Y-1)
- Design: none — onay kutusunun odak göstergesi uygulamanın öteki denetimleriyle aynı olur (önce/sonra ekran görüntüleri VERIFY'da)

<!-- Ön onay (2026-12-29, Okan Özkan, sohbette): "Spec 0031 icin B-21 ile devam edelim"; kalıcı kural (2026-12-24): analiz,
     plan ve test önerilerinin tamamı kabul, PR'a kadar hiçbir kapıda durulmaz. Hassas alan değil (yalnızca görünüm).
     Lite modda netleştirme taslağa katlandı, S1–S2 ve G1–G3 bu ön onayla kayda geçti. -->

## Intent
Onay kutuları (kullanıcı oluşturma ve düzenlemede roller, talep detayında "Dahili not") klavyeyle odaklanınca kutuya
yapışık, dolguyla aynı renkte bir halka çiziyor. İşaretli kutuda halka dolguya karışıyor: odaklı ve odaksız işaretli kutu
yalnızca 2 px büyümeyle ayrılıyor (B-21, WCAG 1.4.11). Bu spec ile onay kutusu da uygulamanın her yerde kullandığı odak
göstergesini alır: kutudan 2 px boşlukla ayrılmış halka. Klavye kullanıcısı hangi kutuda olduğunu işaretli kutuda da
açıkça görür.

Netleştirme kararları (S1–S2, 2026-12-29, Okan Özkan, ön onayla kabul):
- S1 — Backlog önerisi (`ring-offset-background`) yerine ortak gösterge (`theme.css` `:focus-visible`: 2 px `--ring`
  çizgisi, 2 px boşluk) kullanılır. Gerekçe: boşluk saydamdır ve kutunun durduğu yüzeyi gösterir; "Dahili not" kutusu
  bir kartın (`--card`) üstünde durur, koyu temada kart ile sayfa arka planı farklıdır — sabit `background` rengi kartta
  yabancı bir şerit çizerdi. Ayrıca uygulamada tek gösterge kalır.
- S2 — Gösterge yalnızca klavye odağında çizilir (`:focus-visible`); fareyle tıklamada çizilmez (bugünkü gibi).

## Changed behavior
- [x] CB-1 — Klavyeyle odaklanan işaretli onay kutusunun halkası kutudan 2 px boşlukla ayrılır; boşluk kutunun durduğu
  yüzeyin rengini gösterir; açık ve koyu temada, sayfa ve kart yüzeyinde (S1).
- [x] CB-2 — Boş (işaretsiz) onay kutusu da aynı göstergeyi alır; halkanın yüzeye kontrastı en az 3:1'dir (spec 0001 kuralı) (G1).

## Preserved behavior
- [x] PB-1 — Onay kutusu Space ile ve etiketine tıklanarak değişir; erişilebilir adı etiketidir; devre dışı görünüşü
  aynıdır (spec 0005 AC-11).
- [x] PB-2 — Fareyle tıklanan onay kutusunda odak göstergesi çizilmez (S2).
- [x] PB-3 — Öteki denetimlerin odak göstergeleri değişmez (G2).

## Out of scope
- Onay kutusunun boyutu, rengi, işaret biçimi (`accent-primary`).
- Öteki form denetimlerinin `ring` tabanlı göstergeleri (G2).

Öz-eleştiri G1–G3 (2026-12-29, Okan Özkan, ön onayla kabul): boş kutu da aynı göstergeye geçer, iki durum arasında fark
kalmaz (G1); öteki denetimlere dokunulmaz, değişiklik tek bileşende (G2); jsdom çizim yapmadığı için göstergenin
görünüşü gerçek tarayıcıda (Playwright, repo dışı; hesaplanmış stil ve büyütülmüş ekran görüntüsü) kanıtlanır, birim
testi bileşenin ortak göstergeyi kapatmadığını ve ortak kuralın boşluğunu sabitler (G3).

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
