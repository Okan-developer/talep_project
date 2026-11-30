# Spec 0003 — İzin adları uyumu (mini)

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0003-plan.md`
- Self-critique: done
- Source: B-10 (specs/backlog.md; spec 0002, VERIFY F-2)
- Design: —
- Supersedes: —

## Intent
İzin adları bugün iki yerde ayrı ayrı yazılıyor: backend'deki asıl liste ve frontend menüsündeki
kopyası. Biri backend'de bir adı değiştirirse hiçbir kontrol kırmızıya dönmüyor; o menü öğesi
ilgili kullanıcılarda sessizce kayboluyor (spec 0002 VERIFY'da denendi: unit, entegrasyon ve
frontend testleri yeşil kaldı). BT ekibi bu tür bir uyumsuzluğun, kod birleştirilmeden önce
otomatik kontrolde yakalanmasını istiyor. Başarı: bir izin adı tek tarafta değişirse
`scripts/check` kırmızı biter; bugünkü menü ve yetkilendirme davranışı birebir korunur.
Netleştirme kararları (S1–S3, 2026-11-30): uyum, API sözleşmesinde yayımlanan izin listesi ve
ondan üretilen frontend tipiyle sağlanır (S1-B); frontend test verisi de aynı tipe bağlanır (S2);
kapsam yalnızca izin adlarıdır (S3). Öz-eleştiri G1–G3 işlendi (2026-11-30).

## Changed behavior
- [ ] CB-1 — API sözleşmesi, kullanıcının izin listesindeki her değerin backend'in tanımlı izin
  adlarından biri olduğunu, adların tam listesiyle yayımlar; liste backend'deki tanımla birebir
  aynıdır, eksik ya da fazla ad yoktur (bugün 9 ad). Kanıt: yayımlanan listeyi backend'deki tanımla
  karşılaştıran otomatik backend testi.
- [ ] CB-2 — Frontend menüsünde bir öğenin gerektirdiği izin, yalnızca bu yayımlanan adlardan biri
  olabilir: listede olmayan bir ad yazılırsa `scripts/check` kırmızı biter.
- [ ] CB-3 — Backend'de bir izin adı değiştirilir, eklenir ya da kaldırılırsa:
  (a) frontend'in sözleşmeden üretilen tipi yenilenmemişse `scripts/check` kırmızı biter;
  (b) tip yenilendiğinde menü ya da frontend test verisi artık var olmayan bir adı kullanıyorsa
  `scripts/check` kırmızı biter. Kanıt: VERIFY'da `Permissions.ReportsView` değerinin kasıtlı
  değiştirilmesi (spec 0002 F-2'deki deneyin tekrarı) önce (a)'yı, tip yenilenince (b)'yi
  kırmızıya döndürür. Yeni bir adın eklenip tipin yenilenmesi tek başına hata değildir.
- [ ] CB-4 — Frontend test verisindeki rol → izin tablosu da yalnızca yayımlanan adları
  kullanabilir; listede olmayan bir ad yazılırsa `scripts/check` kırmızı biter.

## Preserved behavior
- [ ] PB-1 — 7 demo kullanıcının her biri için menü, spec 0002 R-11 tablosundaki öğeleri ve
  yalnızca onları, spec 0001 sırasıyla göstermeye devam eder; çok rollü kullanıcı birleşimi görür
  (spec 0002 AC-14 testleri değişmeden yeşil).
- [ ] PB-2 — Gereken izni olmayan girişli kullanıcının izin isteyen bir işleme isteği Türkçe "yetki
  yok" yanıtıyla reddedilmeye, rol → izin eşlemesi bugünkü gibi kalmaya devam eder (spec 0002 AC-13
  testleri değişmeden yeşil).
- [ ] PB-3 — Oturum açan kullanıcının bilgisi (`/me` ve giriş/yenileme yanıtındaki kullanıcı)
  bugünkü alanları ve değerleriyle döner; izin değerleri bugünkü dizgilerle aynıdır (değişen
  yalnızca sözleşmedeki tip tanımıdır).
- [ ] PB-4 — Menüsünde olmayan bir adresi elle açan kullanıcı "Bu sayfayı görüntüleme yetkiniz
  yok" ekranını görmeye devam eder (spec 0002 AC-15 testi değişmeden yeşil).

## Out of scope
- Yeni izin ya da rol eklemek; rol → izin eşlemesini değiştirmek.
- Rol adlarının backend ile frontend arasında sabitlenmesi (S3; gerekirse ayrı backlog maddesi).
- Kullanıcıya görünen herhangi bir değişiklik (ekran, metin, menü sırası) — UI değişikliği yok,
  bu yüzden önce/sonra ekran görüntüsü gerekmez.
- B-7, B-8, B-9.
- Sensitive area: Yetkilendirme (docs/domain.md) — davranış değişmez, ama dokunulan sözleşme bu
  alanın parçasıdır.

## Definition of Done
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Criterion ↔ evidence table complete for CB-* **and** PB-* (UI: before/after screenshots, agent-captured, judged at SHIP)
- [ ] Spec moved to `specs/done/` (immutable there)
