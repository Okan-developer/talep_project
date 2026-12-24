# Spec 0023 — Personelin atanan talebi bırakması

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0023-plan.md`
- Self-critique: done (G1–G6, 2026-12-24, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-24, ön onay)

<!-- Ön onay (2026-12-24, Okan Özkan, sohbette): netleştirme soruları S1–S9 önerileriyle sunuldu; yanıt: "analiz plan
     test için tüm önerileri kabul ediyorum bana 0023 pr onaylanacağı zaman söyle" ve bundan sonraki bütün spec'ler
     için aynı kural. Hassas alanın ayrı netleştirme durağı bu yanıtla kapandı; öz-eleştiri ve spec onayı bu ön onayla
     kayda geçti. -->

## Intent
Spec 0020'den beri BT personeli biriminin atanmamış talebini üstlenebiliyor, ama üstlendiği ya da kendisine atanan
talebi geri veremiyor; vermek için birimin BT Birim Yöneticisinin talebi başkasına yeniden ataması gerekiyor (B-41).
Bu spec ile atanan personel, henüz işe başlamadığı ("Atandı") talebi tek işlemle bırakır; talep atanmamış olarak
birime geri döner ("Birime İletildi"), birimin yöneticileri bundan bildirimle haberdar olur. Başarı: personel
yapamayacağı işi yöneticiyi beklemeden birime geri verir, talep yeniden üstlenilebilir ya da atanabilir hale gelir,
bırakma geçmişte, denetim kaydında ve yöneticinin zilinde görünür. Bilerek yapılmayanlar: "İşlemde" talebin
bırakılması, bırakırken gerekçe yazma, talep sahibine ve birimin personeline bildirim, talebi başka birine verme.

Netleştirme kararları (S1–S9, 2026-12-24, Okan Özkan, önerilerin tamamı ön onayla kabul):
- S1: Bırakan, talebin şu anki atananıdır ve işlem anında hâlâ talebin biriminin personelidir (işe başlama ve
  tamamlamadaki kural, BR-12). Talebi üstlenmiş ya da yönetici tarafından atanmış olması fark etmez.
- S2: Yalnızca "Atandı" durumundaki talep bırakılır. "İşlemde" talep bırakılamaz; geri vermek bugünkü gibi
  yöneticinin yeniden atamasıyla olur.
- S3: Bırakılan talep "Birime İletildi" durumuna döner ve atanmamış olur; birimin personeli (bırakan dahil) yeniden
  üstlenebilir, yönetici atayabilir. Talep bırakanın "Bana Atanan İşler" listesinden çıkar, birimin iletilen
  görünümüne döner.
- S4: Bırakmada gerekçe ya da not alanı yoktur; açıklama gerekiyorsa yorum ya da dahili not yazılır.
- S5: "Bırak" onay penceresiyle yapılır; "Vazgeç" hiçbir şey değiştirmez.
- S6: Geçmişe "Bırakıldı" satırı (işlemi yapanın adıyla), denetim kaydına bir girdi yazılır. Durum değişikliği,
  geçmiş, denetim kaydı ve bildirimler tek işlemde yazılır: biri yazılamazsa hiçbiri yazılmaz. Ekranın okuduğu
  halinden sonra değişmiş talep için mevcut "Talep bu arada değişti" reddi döner.
- S7: Talebin biriminin aktif BT Birim Yöneticileri "Biriminizdeki talep bırakıldı" bildirimini alır. Talep sahibi ve
  birimin öbür personeli almaz; bırakan kendi işlemi için almaz.
- S8: "Bırak" talep detayının "İşlem" bölümünde, "İşleme al"ın yanındadır; yalnızca bırakma yapılabildiğinde görünür.
- S9: Tek spec; bölme gerekmez.

Öz-eleştiri G1–G6 işlendi (2026-12-24, Okan Özkan, ön onayla kabul): talebi gören ama bırakamayan kullanıcıya yeni
"Bu talebi bırakma yetkiniz yok." reddi döner, göremeyene "bulunamadı" (G1); birimin yöneticisi olup personeli de
olan atanan bırakabilir ve kendisi bildirim almaz, birimin öbür yöneticileri alır (G2); bırakılan talep bırakan
personelin görüş alanında kalır (birimin iletilen talebi), bu yüzden bırakmadan sonra detay açık kalır ve "Üstlen"
görünür (G3); eşzamanlı bırakma ve yeniden atamada yalnızca biri uygulanır, öbürü "Talep bu arada değişti" alır (G4);
ekranın okuduğu sürüm zorunludur, eksikse istek alan hatasıyla reddedilir (G5); bırakmadan sonra talep sahibinin
mevcut bildirimleri değişmez, yeni bildirim almaz (G6).

## Requirements
- R-1 **Kim, hangi talebi (BR-12 genişler, BR-2).** Talebin şu anki atananı, işlem anında talebin biriminin personeli
  ise, durumu "Atandı" olan talebi bırakabilir (S1, S2). Personellik, atanan ve durum işlem anındaki haliyle
  değerlendirilir.
- R-2 **Sonuç (S3).** Bırakılan talebin durumu "Birime İletildi" olur ve atananı kalmaz. Talep bundan sonra atanmamış
  her iletilen talep gibi işler: birimin personeli üstlenebilir (spec 0020), yönetici atayabilir (spec 0010).
- R-3 **Reddedilen bırakmalar.** Bırakma şu hallerde reddedilir ve talep değişmez:
  - durumu "Atandı" değilse ("Talep bu durumda bırakılamaz.");
  - kullanıcı talebin atananı değilse ya da birimin personeli değilse ("Bu talebi bırakma yetkiniz yok."; G1);
  - talep, ekranın okuduğu halinden bu yana değişmişse (S6); sürüm bilgisi eksikse alan hatası (G5).
  Talebi göremeyen kullanıcı için talep "bulunamadı"dır (BR-17); görünürlük denetimi her şeyden önce gelir.
- R-4 **Eşzamanlılık (G4).** Aynı talep üzerinde aynı anda bırakma ve başka bir değişiklik (yeniden atama, işe
  başlama) yapılırsa yalnızca biri uygulanır; öbürü "Talep bu arada değişti" alır ya da talep artık görünmüyorsa
  "bulunamadı".
- R-5 **Kayıt (BR-14, S6).** Bırakma geçmişe "Bırakıldı" satırı yazar (işlemi yapan bırakan, durum "Birime
  İletildi"), denetim kaydına bırakma girdisi yazar. Durum değişikliği, geçmiş satırı, denetim girdisi ve bildirimler
  tek işlemde yazılır: biri yazılamazsa hiçbiri yazılmaz.
- R-6 **Bildirim (BR-15, S7).** Talebin biriminin olay anındaki aktif BT Birim Yöneticileri "Biriminizdeki talep
  bırakıldı" bildirimini, işlemi yapan olarak bırakanın adıyla alır. Bırakan (yönetici de olsa) kendi işlemi için,
  pasif kullanıcı hiç almaz; talep sahibi, birimin öbür personeli ve öbür birimin yöneticisi almaz (G2, G6). Bildirim
  0015 R-3'teki alanları taşır.
- R-7 **Ekran (S5, S8).** Talep detayının "İşlem" bölümünde, kullanıcı talebi o an bırakabiliyorsa "Bırak" görünür;
  bırakamıyorsa görünmez. "Bırak" onay penceresi açar; "Vazgeç" ya da Esc hiçbir istek göndermez. Onaylanınca sonuç
  bölümde duyurulur ve detay güncel haliyle görünür (durum "Birime İletildi", atanan yok, "Üstlen" görünür; G3).
  Geçmişte "Bırakıldı" satırı görünür.

## User experience
- **Flow:**
  1. BT Yazılım personeli "Bana Atanan İşler"den "Atandı" durumundaki talebinin detayını açar.
  2. "İşlem" bölümünde "İşleme al"ın yanında "Bırak"ı görür ve tıklar.
  3. Onay penceresi açılır: "Talebi bırak" — "Talep birime geri döner ve atanmamış olur. Birimin personeli talebi
     üstlenebilir, yönetici atayabilir." "Vazgeç" ve "Bırak" düğmeleri.
  4. "Bırak"a basar; bölümde "Talebi bıraktınız. Talep birime geri döndü." duyurulur ve odak bu nota gider.
  5. Detay güncellenir: durum "Birime İletildi", atanan "Atanmadı", "Üstlen" bölümü görünür; geçmişte "Bırakıldı".
- **States:**
  - bırakılabilir talep: "Bırak" görünür;
  - bırakılamaz talep (İşlemde, başkasına atanmış, kullanıcı atanan değil): düğme yoktur;
  - onay penceresi açık: "Vazgeç" / Esc kapatır, odak "Bırak"a döner, istek gönderilmez;
  - gönderiliyor: düğme pasif ("Bırakılıyor…"), ikinci tıklama ikinci istek göndermez;
  - başarı: not duyurulur, detay güncel haliyle görünür;
  - ret, talep hâlâ görünür (bu arada değişti, durum, yetki): hata mesajı `alert` olarak duyurulur, detay güncel
    haliyle görünür;
  - sunucuya ulaşılamıyor: hata mesajı ve "Tekrar dene";
  - ret, talep artık görünmez: mevcut "Talep bulunamadı" ekranı.
- **Design reference:** none — the flow above is the design; "Tamamla"nın onay penceresi deseni kullanılır.
- **Accessibility:** düğme klavyeyle erişilir ve adıyla ("Bırak") okunur; onay penceresi odağı alır, Esc kapatır ve
  odak düğmeye döner; sonuç `status`, hata `alert` olarak duyurulur.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — atananın talep üzerindeki yetkisi genişler; yetki sunucuda,
  işlem anında ve kayıt bazlı (atanan, birim personelliği, durum) denetlenir. Düğmenin görünmemesi yetki denetimi
  değildir. Durum geçiş tablosuna yeni bir satır eklenir (BR-2).
- Mevcut atama, yeniden atama, üstlenme, işe başlama ve tamamlama davranışları değişmez; onları doğrulayan testler
  zayıflatılmaz.
- `docs/domain.md`: BR-12, durum geçiş tablosu ("Atandı → Birime İletildi") ve BR-15 "Bugünkü durum" güncellenir.
  B-41 kaydı bu işi kapatan commit'te `specs/backlog.md`'den silinir.
- Out of scope:
  - "İşlemde" talebin bırakılması (S2).
  - Bırakma gerekçesi ya da notu (S4).
  - Talep sahibine ve birimin personeline bildirim (S7).
  - Talebi doğrudan başka bir personele verme.
- Split: değerlendirildi, gerekmedi — tek kullanıcı yeteneği (atanan talebi birime geri vermek), 7 kabul kriteri (S9).

## Acceptance criteria
- [x] AC-1 — BT Yazılım biriminin `SoftwareStaff` atananı, "Atandı" durumundaki talebi bırakır: talep "Birime
  İletildi" olur, atananı kalmaz. Üstlenerek alınmış ve yöneticinin atadığı talep için, BT Sistem için
  (`SystemStaff`) ve birimin yöneticisi olup personeli de olan atanan için aynısı geçerlidir. Bırakılan talep
  bırakanın "Bana Atanan İşler" listesinden çıkar, birimin iletilen görünümüne döner; bırakan dahil birimin personeli
  yeniden üstlenebilir, yönetici atayabilir.
- [x] AC-2 — Durumu "Atandı" olmayan (İşlemde, Birime İletildi, Tamamlandı, İptal Edildi) talebin bırakılması
  "Talep bu durumda bırakılamaz." ile reddedilir; talep, geçmişi ve denetim kaydı değişmez.
- [x] AC-3 — Atanan olmayan birim personeli, atanan olmayan birim yöneticisi, talep sahibi, öbür birimin personeli,
  departman yöneticisi, sistem yöneticisi ve personel rolü kaldırılmış atanan talebi bırakamaz: talebi göremeyen için
  yanıt "bulunamadı"dır, görebilen için "Bu talebi bırakma yetkiniz yok." reddidir; talep değişmez. Detaydaki bırakma
  izni (`canRelease`) yalnızca atanan personele ve yalnızca "Atandı" durumunda açıktır.
- [x] AC-4 — Ekranın okuduğu halinden sonra değişmiş talebin bırakılması "Talep bu arada değişti" ile reddedilir;
  sürüm bilgisi olmayan istek alan hatasıyla reddedilir. Aynı anda bırakma ve yeniden atamada yalnızca biri
  uygulanır; geçmişte tek bir değişiklik satırı oluşur.
- [x] AC-5 — Bırakma geçmişe "Bırakıldı" satırını (işlemi yapan bırakan, durum "Birime İletildi") ve denetim
  kaydına bırakma girdisini yazar. Bırakmadan sonra bir yazma başarısız olursa bırakma, geçmiş satırı, denetim
  girdisi ve bildirimler geri alınır.
- [x] AC-6 — Talebin biriminin bütün aktif BT Birim Yöneticileri "Biriminizdeki talep bırakıldı" bildirimini,
  işlemi yapan olarak bırakanın adıyla alır; talep sahibi, birimin öbür personeli, öbür birimin yöneticisi ve pasif
  yönetici almaz; bırakan birimin yöneticisiyse kendisi almaz. Bildirim panelde ve Bildirimler sayfasında bu metinle
  görünür ve talebe götürür.
- [x] AC-7 — Detayda "Bırak" yalnızca bırakma izni varken "İşlem" bölümünde görünür. Onay penceresinde "Vazgeç" ya
  da Esc istek göndermez ve odak "Bırak"a döner. Onaylanınca "Talebi bıraktınız. Talep birime geri döndü." duyurulur
  ve odak bu nottadır; detay güncel haliyle (Birime İletildi, atanan yok, "Üstlen") görünür; geçmişte "Bırakıldı"
  satırı görünür. Ret mesajı `alert` olarak duyurulur; sunucuya ulaşılamazsa "Tekrar dene" görünür; gönderilirken
  ikinci istek gitmez.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 3 (review r1 L-1/L-2, r2, r3; tümü ekran) + VERIFY F-1 testi |
| Review findings: real / noise / deferred | 5 / 4 / 0 (r1: L-1, L-2 real, I-1 noise; r2: 1 real; r3: 1 real; r4: Info noise; VERIFY: F-1 real, F-2, F-3 noise) |
| Regressions introduced | 0 (r2 bulgusu fix-1'in kendi içinde yakalandı, ship öncesi düzeldi) |
| Bugs escaped to production | 0 (ship anında) |
