# Spec 0030 — Sayfa değişince listenin başı başlığın altında kalmaz (mini)

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0030-plan.md`
- Self-critique: done (G1–G4, 2026-12-29, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-29, ön onay)
- Source: B-23 (`specs/backlog.md`; spec 0008, VERIFY round 1 F-1)
- Design: none — yeni öğe yok; sayfa değişince görünen alan listenin başına gelir (önce/sonra ekran görüntüleri VERIFY'da)

<!-- Ön onay (2026-12-29, Okan Özkan, sohbette): "0030 için aynı şekilde yapabiliriz sıkıntı yok B-23 e başlayalım";
     kalıcı kural (2026-12-24): analiz, plan ve test önerilerinin tamamı kabul, PR'a kadar hiçbir kapıda durulmaz. Hassas
     alan değil (yalnızca ekran kaydırması ve odak). Lite modda netleştirme taslağa katlandı, S1–S3 ve G1–G4 bu ön onayla
     kayda geçti. -->

## Intent
Sayfalı bir listenin altındaki "Sonraki"ye ya da "Önceki"ye klavyeyle basılınca odak listeye geçiyor (spec 0008), ama
ekran olduğu yerde kalıyor: listenin başı ve odak halkasının üst kenarı yapışkan uygulama başlığının altına giriyor
(B-23). Ölçüm (2026-12-29, Chrome, önce): Taleplerim, Bana Atananlar, Birim Talepleri, Kullanıcı Yönetimi ve
Bildirimler'in beşinde de 1280×860 ve 390×844'te halkanın üst kenarı başlığın altında; liste ekrandan uzunsa başı hiç
görünmüyor. Bu spec ile sayfa değişince ekran listenin başına gelir ve klavyeyle odaklanan hiçbir öğe başlığın altında
kalmaz. Klavye kullanıcısı yeni sayfayı ilk satırından okumaya başlar.

Netleştirme kararları (S1–S3, 2026-12-29, Okan Özkan, ön onayla kabul):
- S1 — Sayfa değişince ekran, listenin başı başlığın hemen altında görünecek kadar kaydırılır; listenin başı zaten
  görünüyorsa ekran yerinden oynamaz (sayfa başlığı ve filtreler gereksiz yere kaybolmaz).
- S2 — Kural bütün sayfalı listelerde aynıdır (beş ekran); tek bir ortak yardımcıyla uygulanır.
- S3 — Belgenin kaydırma alanı başlığın yüksekliği ve halkanın payı kadar üst boşluk taşır (`scroll-padding-top`):
  tarayıcının Tab ile kendiliğinden yaptığı kaydırmalar da odaklanan öğeyi başlığın altına sokmaz.

## Changed behavior
- [ ] CB-1 — Taleplerim'de 1280×860'ta sayfanın sonuna inilip "Sonraki" ya da "Önceki" klavyeyle kullanılınca liste
  odaktadır, ekran listenin başına gelir ve odak halkasının üst kenarı başlığın altında değil, görünürdür (S1).
- [ ] CB-2 — Aynı davranış Bana Atananlar, Birim Talepleri, Kullanıcı Yönetimi ve Bildirimler'de, 1280×860 ve 390×844'te
  geçerlidir; liste ekrandan uzun olsa da başı görünür (S2).
- [ ] CB-3 — Sayfa aşağı kaydırılmışken Shift+Tab ile yukarıdaki bir öğeye dönülünce öğe başlığın altında kalmaz (S3).
- [ ] CB-4 — Sayfa düğmesine fareyle tıklanınca da ekran listenin başına gelir; fare kullanımında odak halkası çizilmez
  (VERIFY round 1 F-1).

## Preserved behavior
- [ ] PB-1 — Klavyeyle sayfa değişince odak listeye gelir ve Tab ilk satırın bağlantısına gider; yüklenemeyen sayfada odak
  "Tekrar dene"ye gider (spec 0008 CB-1…CB-3, PB-1; spec 0004 AC-15).
- [ ] PB-2 — Listenin başı zaten görünürken sayfa değişince ekran kaymaz (S1) (G1).
- [ ] PB-3 — Filtre değişikliği, ilk yükleme ve sayfalama dışındaki fare tıklamaları odağı ve ekranı bugünkü gibi bırakır (spec 0009 Risk 10);
  odak halkası dört kenarıyla çizilir (spec 0008 CB-1).

## Out of scope
- Sayfalama dışındaki odak taşımaları (filtre temizleme, son sayfaya geri dönme, "Tekrar dene"): bugünkü gibi kalır; S3
  onların da başlığın altına girmesini önler.
- Yumuşak kaydırma animasyonu (G3).
- Talep detayı ve formlar.

Öz-eleştiri G1–G4 (2026-12-29, Okan Özkan, ön onayla kabul): listenin başı görünürken kaydırma yapılmaz, yoksa kısa bir
listede filtreler gereksiz yere ekrandan çıkar (G1); liste ekrandan uzunsa başı gösterilir, sonu değil — yeni sayfa
ilk satırından okunur (G2); kaydırma anında olur, animasyon yok: hareket azaltma tercihine ve testlerin
belirlenimciliğine uyar (G3); jsdom yerleşim hesaplamadığı için konum ölçümü gerçek tarayıcıda (Playwright, repo dışı)
yapılır; birim testleri kararın mantığını (ne zaman ve nereye kaydırılır) sabitler (G4).

## Definition of Done
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Criterion ↔ evidence table complete for CB-* **and** PB-* (UI: before/after screenshots, agent-captured, judged at SHIP)
- [ ] Spec moved to `specs/done/` (immutable there)
