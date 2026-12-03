# Spec 0008 — Taleplerim'de klavye odağı (mini)

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0008-plan.md`
- Self-critique: done
- Source: B-14 (spec 0004 review round 3 L-1) ve eki N-1 (spec 0004 VERIFY round 2)
- Design: none — görsel değişiklik yalnızca odak göstergesi; renk ve kalınlık spec 0001'in odak kuralından gelir
- Supersedes: none — N-1, spec 0004'ün User experience'taki "Odak görünürdür" kuralını geri getirir, değiştirmez

## Intent
Taleplerim'i yalnızca klavyeyle kullanan çalışan, sayfa değiştirdiğinde odağın nerede olduğunu
göremiyor; bir sayfa yüklenemeyip "Tekrar dene"ye bastığında da odak sayfanın başına düşüyor ve
listeye yeniden gelmek için baştan gezinmesi gerekiyor. Bu değişiklikle odak her durumda listede
ya da "Tekrar dene"de kalır ve görünür olur. Triage (2026-12-02, Okan Özkan): N-1 spec 0004'ten
sapma (BUG), B-14 yeni kriter (CHANGE); aynı kök neden (odağın nereye gideceği tek bir kuralda
değil) olduğu için tek mini-spec'te ele alınır, N-1 önce kırmızı bir kanıtla yeniden üretilir.

## Changed behavior
- [ ] CB-1 — Taleplerim'de klavyeyle "Sonraki" ya da "Önceki" kullanıldıktan sonra odaktaki liste
  çevresinde odak göstergesi dört kenarıyla görünür: açık ve koyu temada, 1280 px ve 390 px
  genişlikte kırpılmaz; göstergenin arka plana kontrastı en az 3:1'dir (spec 0001 kuralı).
- [ ] CB-2 — Bir sayfa yüklenemedikten sonra "Tekrar dene" klavyeyle kullanıldığında odak hiçbir
  anda sayfa gövdesine düşmez: yeniden yükleme sürerken ve sayfa geldikten sonra odak listededir;
  Tab ilk talebin Talep No bağlantısına gider.
- [ ] CB-3 — "Tekrar dene"den sonra sayfa yine yüklenemezse odak yeniden "Tekrar dene" düğmesine
  gelir.

## Preserved behavior
- [ ] PB-1 — Klavyeyle sayfa değişince odak listeye gelir ve Tab ilk talebin bağlantısına gider
  (spec 0004 AC-15; review 0004 round 1 L-3).
- [ ] PB-2 — Sonraki sayfa yüklenirken önceki sayfa ekranda kalır, sayfalama alanında görünür
  "Talepler yükleniyor" bilgisi çıkar ve sayfa düğmeleri yükleme bitene kadar kullanılamaz
  (spec 0004 AC-14).
- [ ] PB-3 — Sayfa değiştirildikten sonra o sayfa yüklenemezse odak "Tekrar dene" düğmesine gelir
  (review 0004 round 2 L-2).
- [ ] PB-4 — Taleplerim ilk açıldığında, ilk yükleme hata verdiğinde ve "Tekrar dene" bir sayfa
  değişikliği olmadan kullanıldığında odak hiçbir yere taşınmaz.
- [ ] PB-5 — Liste içeriği, sıralama, sayfada 20 talep, boş durum ve oturum değişince önceki
  kullanıcının taleplerinin görünmemesi bugünkü gibi çalışır (spec 0004 AC-9, AC-10, AC-11).

## Out of scope
- Diğer ekranların odak davranışı (Yeni Talep, talep detayı) ve uygulama geneli bir odak yöneticisi.
- Yeniden deneme sırasında bir önceki sayfanın satırlarının kısa süre görünmesi (`keepPreviousData`);
  yükleniyor bilgisi zaten görünür, davranış değişmez.
- Fare kullanıcısı için yeni bir davranış: sayfa düğmesine tıklayınca odağın listeye gelmesi bugünkü
  gibi kalır.
- B-12, B-13 ve diğer backlog maddeleri.

## Definition of Done
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Criterion ↔ evidence table complete for CB-* **and** PB-* (UI: before/after screenshots, agent-captured, judged at SHIP)
- [ ] Spec moved to `specs/done/` (immutable there)
