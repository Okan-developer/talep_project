# Spec 0029 — Eski okunmuş bildirimlerin temizlenmesi (mini)

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0029-plan.md`
- Self-critique: done (G1–G4, 2026-12-29, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-29, ön onay)
- Source: B-34 (`specs/backlog.md`; spec 0015, netleştirme S5)
- Design: none — ekran değişmez; eski okunmuş bildirimler listeden kalkar
- Supersedes: 0015/R-8 — yalnızca "bildirimler silinmez" cümlesi (S5); okundu işaretinin geri alınmaması aynen kalır

<!-- Ön onay (2026-12-29, Okan Özkan, sohbette): "0029 için B-34 yapılabilir"; kalıcı kural (2026-12-24): analiz, plan
     ve test önerilerinin tamamı kabul, PR'a kadar hiçbir kapıda durulmaz. Hassas alan değil: bildirimler Yetkilendirme
     ya da Onay motoru değildir (docs/domain.md); lite modda netleştirme taslağa katlandı, S1–S4 ve G1–G4 bu ön onayla
     kayda geçti. -->

## Intent
Spec 0015'ten beri bildirimler hiç silinmiyor (S5, B-34); her talep olayı birkaç kişiye bildirim yazdığı için tablo
kullanıcı ve olay sayısıyla sınırsız büyür, liste ve sayaç sorguları yavaşlar, yedekler şişer. Bu spec ile kullanıcının
okuyup üzerinden uzun zaman geçmiş bildirimleri uygulama içinde düzenli olarak silinir; spec 0027'deki oturum kaydı
temizliğiyle aynı yapı kullanılır. Okunmamış bildirimler, okunmamış sayısı ve bildirim oluşturma değişmez.

Netleştirme kararları (S1–S4, 2026-12-29, Okan Özkan, ön onayla kabul; her biri öneri ve gerekçesiyle):
- S1 — Ne silinir? Okunmuş ve okunmasının üzerinden 90 günden fazla geçmiş bildirimler, bütün kullanıcıların. Süre
  olayın değil okunmanın zamanından sayılır: eski bir bildirimi bugün okuyan kullanıcı onu 90 gün daha listesinde görür.
  Gerekçe: 90 gün bir çeyrek boyunca geriye bakmaya yeter; bildirimin içeriği (Talep No, başlık) talebin kendisinde ve
  geçmişinde kalıcıdır, bildirim yalnızca bir haberdir.
- S2 — Okunmamışlar? Ne kadar eski olurlarsa olsunlar kalır. Gerekçe: kullanıcının görmediği bir haber sessizce
  silinmez; okunmamış sayısı (zil) gerçeği gösterir. Kullanıcı "Tümünü okundu işaretle" ile kendisi temizleyebilir.
- S3 — Ne zaman, nasıl? Spec 0027'deki gibi: uygulamanın içinde, açılıştan 1 dakika sonra ve sonra her 24 saatte bir;
  bir ayarla kapatılabilir (varsayılan açık; test sunucularında kapalı); bir tur başarısız olursa uyarı log'u yazılır,
  uygulama çalışır, sonraki tur yeniden dener; her tur silinen sayıyı log'a yazar, alıcı kimliği ya da bildirim içeriği
  yazmaz (docs/architecture.md, Arka plan görevleri).
- S4 — Kullanıcı ne görür? Eski okunmuş bildirimler listede artık yoktur; toplam ve sayfa sayısı buna göre azalır.
  Panelin, sayfanın ve zilin görünüşü değişmez.

## Changed behavior
- [x] CB-1 — Okunmasının üzerinden 90 günden fazla geçmiş okunmuş bildirimler, hangi kullanıcıya ait olursa olsun silinir (S1).
- [x] CB-2 — Sınır: okunmasının üzerinden tam 90 gün geçmiş bildirim kalır; daha yeni okunmuşlar kalır; okunmamışlar,
  olayları ne kadar eski olursa olsun kalır (S1, S2) (G1, G2).
- [x] CB-3 — Temizlik açılıştan 1 dakika sonra ilk kez, sonra her 24 saatte bir kendiliğinden çalışır; ayar kapalıyken
  hiç çalışmaz, bekleyiş bile kurmaz (S3).
- [x] CB-4 — Bir tur veritabanı hatasıyla biterse uyarı log'u yazılır, uygulama yanıt vermeye devam eder ve sonraki tur
  yeniden çalışır (S3).
- [x] CB-5 — Her tur silinen bildirim sayısını log'a yazar; log satırlarında alıcı kimliği, Talep No ya da başlık yoktur (S3).

## Preserved behavior
- [x] PB-1 — Temizlikten sonra kullanıcının listesi kalan bildirimleri en yeni üstte gösterir, toplam yalnızca
  kalanları sayar; okunmamış sayısı değişmez (S4).
- [x] PB-2 — Bildirim oluşturma, listeleme, sayma ve okundu işaretleme bugünkü gibi çalışır (spec 0015 AC-1…AC-10).
- [x] PB-3 — Oturum kaydı temizliği (spec 0027) bugünkü gibi çalışır ve test sunucularında kapalı başlar.

## Out of scope
- Kişisel veri saklama süreleri ve KVKK (B-2): 90 gün o kararla yeniden ele alınabilir.
- Okunmamış bildirimlerin süreyle silinmesi (S2), sürenin ayardan okunması (G3).
- `Cleanup_Disabled_NeverRuns` testinin güçlendirilmesi (B-46, hassas alan Yetkilendirme'de; ayrı iş).
- Yeni index ya da migration.

Öz-eleştiri G1–G4 (2026-12-29, Okan Özkan, ön onayla kabul): sınır "90 günden fazla"dır, tam 90 gün kalır (G1);
okunmamış bildirimler hiç silinmediği için tablo yalnızca okunmamışlar kadar büyüyebilir; bu kullanıcının görmediği
haberdir ve sayaçta görünür (G2); süre sabittir, ayar yalnızca açar/kapatır — KVKK kararı gelince değiştirilir (G3);
uygulama kapanırken süren bir tur iptal edilir ve kapanışı bekletmez (G4).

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
| Review findings: real / noise / deferred | 1 / 0 / 0 (review: 0; VERIFY: 1 Info real — yalnızca eşleme tablosu, A-2) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
