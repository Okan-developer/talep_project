# Spec 0020 — Personelin birime iletilen talebi üstlenmesi

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0020-plan.md`
- Self-critique: done (G1–G7, 2026-12-22, Okan Özkan, önerilerin tamamı kabul; spec onayı: Okan Özkan, 2026-12-22)

## Intent
BT Yazılım ve BT Sistem personeli, spec 0018'den beri birimine iletilen ve atanmayı bekleyen talepleri görüyor,
0019'dan beri de yeni talepten bildirimle haberdar oluyor; ama işe başlamak için birimin BT Birim Yöneticisinin
atamasını beklemek zorunda (BR-11; B-37). Bu spec ile personel, biriminin henüz kimseye atanmamış "Birime İletildi"
talebini tek işlemle kendine alır ("Üstlen"); talep "Atandı" olur ve atanan kişi o personeldir. Başarı: iş
yöneticiyi beklemeden başlar, aynı talebi iki kişi birden alamaz, üstlenme geçmişte, denetim kaydında ve
bildirimlerde bir atama olarak görünür. Bilerek yapılmayanlar: başkasına atanmış talebi almak, talebi başka bir
personele vermek, talebi bırakmak, yöneticinin atama yetkisini değiştirmek.

Netleştirme kararları (S1–S7, 2026-12-22, Okan Özkan, önerilerin tamamı kabul):
- S1: Yalnızca kendi biriminin, atanmamış ve durumu "Birime İletildi" olan talep üstlenilir. Atanmış, İşlemde,
  Ek Bilgi Bekleniyor ya da başka durumdaki talep üstlenilemez.
- S2: Üstlenen, talebin biriminin aktif personelidir (`SoftwareStaff` → BT Yazılım, `SystemStaff` → BT Sistem;
  0018 S1 ile aynı tanım). Aynı birimin yöneticisi olup personeli de olan kullanıcı da üstlenebilir. Talep
  sahibi personel kendi talebini üstlenebilir (BR-9 yalnızca onay adımlarını kısıtlar).
- S3: Eşzamanlı iki üstlenmede ilk gelen alır; ikincisi talebin üzerine yazmaz, reddedilir.
- S4: Üstlenilen talebi personel bırakamaz; geri vermek yöneticinin yeniden atamasıyla olur. Bırakma backlog'a
  yazılır.
- S5: Üstlenme bir atamadır: geçmişe atama satırı, denetim kaydına atama girdisi yazılır; işlemi yapan ve atanan
  personelin kendisidir. Bildirim atamadaki kurallarla oluşur (talep sahibine; işlemi yapan kendi işlemi için
  almaz). Birim yöneticisine ayrı bildirim yoktur (backlog).
- S6: "Üstlen" işlemi talep detay ekranındadır, yalnızca yapılabildiğinde görünür; onay sorulmaz. Personelin
  "İletilen Talepler" listesinde işlem yoktur.
- S7: Üstlenilen talep personelin "Bana Atananlar" listesine düşer, iletilen görünümünden çıkar (mevcut
  kurallardan kendiliğinden).

Öz-eleştiri G1–G7 işlendi (2026-12-22, Okan Özkan, önerilerin tamamı kabul): yarışı kaybeden, talep görüş
alanından çıktığı için çoğunlukla "bulunamadı" alır; görünürlük kuralı korunur (G1); yetki reddi mevcut "Bu talebi
atama yetkiniz yok." metnidir (G2); ekranın okuduğu sürüm zorunludur (G3); iki birimin personeli ve bir birimin
yöneticisi olup öbürünün personeli olan kullanıcı personeli olduğu birimin talebini üstlenir (G4); yönetici-personel
detayda hem atama bölümünü hem "Üstlen"i görür (G5); talep sahibinin bildirimi mevcut "Talebiniz atandı" metnidir
(G6); listeler bir sonraki açılışta güncel olur, detay hemen yenilenir (G7).

## Requirements
- R-1 **Kim, hangi talebi (BR-11 genişler).** Talebin biriminin aktif personeli, o birimin atanmamış ve
  durumu "Birime İletildi" olan talebini kendine atayabilir ("üstlenme"). Personellik ve talebin durumu işlem
  anındaki haliyle değerlendirilir. Birden çok birimin personeli olan kullanıcı personeli olduğu her birimin;
  bir birimin yöneticisi olup öbür birimin personeli olan kullanıcı öbür birimin talebini üstlenir (G4).
  Yöneticinin atama ve yeniden atama yetkisi değişmez.
- R-2 **Sonuç.** Üstlenilen talebin durumu "Atandı", atanan kişisi üstlenen personel olur. Talep bundan sonra
  atanmış her talep gibi işler: personel işe başlar ve tamamlar (BR-12), yönetici yeniden atayabilir.
- R-3 **Reddedilen üstlenmeler.** Üstlenme şu hallerde reddedilir ve talep değişmez:
  - talep atanmışsa ya da durumu "Birime İletildi" değilse;
  - kullanıcı talebin biriminin personeli değilse (öbür birimin personeli, birimin yalnızca yöneticisi olan,
    talep sahibi, departman yöneticisi, sistem yöneticisi);
  - talep, ekranın okuduğu halinden bu yana değişmişse (S3); ekranın okuduğu sürüm bilgisi zorunludur, eksikse
    istek alan hatasıyla reddedilir (G3).
  Talebi göremeyen kullanıcı için talep "bulunamadı"dır (BR-17); görünürlük denetimi her şeyden önce gelir.
  Talebi gören ama üstlenemeyen kullanıcıya mevcut "Bu talebi atama yetkiniz yok." reddi döner (G2).
- R-4 **Eşzamanlılık (S3).** Aynı talebi aynı anda üstlenmeye çalışan iki kullanıcıdan yalnızca biri alır;
  öbürünün isteği reddedilir, talep ilk alanın üzerinde kalır. Talep atanınca kaybeden personelin görüş
  alanından çıktığı için kaybeden çoğunlukla "bulunamadı" alır; iki istek görünürlük denetimini aynı anda
  geçerse "Talep bu arada değişti" alır. İki sonuç da kabuldür (G1).
- R-5 **Kayıt (BR-14).** Üstlenme, atamayla aynı geçmiş satırını ve denetim girdisini yazar; işlemi yapan ve
  atanan üstlenen personeldir. Durum değişikliği, geçmiş satırı, denetim girdisi ve bildirimler tek işlemde
  yazılır: biri yazılamazsa hiçbiri yazılmaz.
- R-6 **Bildirim (BR-15).** Üstlenme, atamadaki alıcı kurallarıyla bildirim oluşturur: talep sahibi "talebiniz
  atandı" bildirimini mevcut metin ve tür ile, işlemi yapan olarak üstlenenin adıyla alır (G6); üstlenen kendi işlemi için bildirim almaz (talep sahibi kendisiyse kimse almaz);
  birim yöneticisi bildirim almaz.
- R-7 **Ekran (S6, S7).** Talep detayında, kullanıcı talebi o an üstlenebiliyorsa "Üstlen" işlemi görünür;
  üstlenemiyorsa görünmez. Başarılı üstlenmeden sonra detay güncel haliyle görünür (durum "Atandı", atanan
  kendisi) ve talep kullanıcının "Bana Atananlar" listesinde yer alır; listeler bir sonraki açılışta güncel
  olur (G7). Birimin yöneticisi olup personeli de olan kullanıcı detayda hem atama bölümünü hem "Üstlen"i görür
  (G5).

## User experience
- **Flow:**
  1. BT Yazılım personeli, bildirimden ya da Birim Talepleri ekranındaki iletilen görünümünden "Birime
     İletildi" durumundaki atanmamış bir talebin detayını açar.
  2. Detayda "Üstlen" düğmesini görür ve tıklar; onay sorulmaz.
  3. Detay güncellenir: durum "Atandı", atanan kendisi; atanmış personele açık işlemler (işe başlama) görünür.
- **States:**
  - üstlenilebilir talep: "Üstlen" düğmesi görünür;
  - üstlenilemez talep (atanmış, başka durumda, kullanıcı birimin personeli değil): düğme yoktur;
  - gönderiliyor: düğme pasif, ikinci tıklama ikinci istek göndermez;
  - başarı: detay güncel haliyle görünür;
  - ret, talep hâlâ görünür (bu arada değişti, yetki yok): hata mesajı ekran okuyucuya duyurulur, detay güncel
    haliyle görünür;
  - ret, talep artık görünmez (başkası aldı ya da durumu değişti): mevcut "Talep bulunamadı" ekranı (G1).
- **Design reference:** none — mevcut talep detay ekranına bir düğme eklenir; görünüm detaydaki diğer işlem
  düğmeleriyle aynıdır.
- **Accessibility:** düğme klavyeyle erişilir ve adıyla ("Üstlen") okunur; hata mesajı `alert` olarak duyurulur.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — BR-11 ilk kez yönetici dışındaki bir role atama yetkisi
  verir; yetki sunucuda, işlem anında ve kayıt bazlı (birim, durum, atanmamışlık) denetlenir. Düğmenin
  görünmemesi yetki denetimi değildir.
- Mevcut atama, yeniden atama, işe başlama ve tamamlama davranışları değişmez; onları doğrulayan testler
  zayıflatılmaz.
- `docs/domain.md`: BR-11 ve durum geçiş tablosundaki "Birime İletildi → Atandı" satırı üstlenmeyi kapsayacak
  şekilde güncellenir. B-37 kaydı bu işi kapatan commit'te `specs/backlog.md`'den silinir; bırakma (S4) ve
  yöneticiye üstlenme bildirimi (S5) yeni backlog kayıtları olarak eklenir.
- Out of scope:
  - Talebi bırakma ya da başkasına verme (S4).
  - Başkasına atanmış ya da başka durumdaki talebi üstlenme (S1).
  - Birim yöneticisine üstlenme bildirimi (S5).
  - İletilen Talepler listesinden üstlenme (S6).
  - Yöneticinin atama yetkisinde değişiklik.
- Split: değerlendirildi, gerekmedi — tek kullanıcı yeteneği (talebi kendine almak).

## Acceptance criteria
- [x] AC-1 — BT Yazılım biriminin aktif `SoftwareStaff` kullanıcısı, BT Yazılım biriminin atanmamış "Birime
  İletildi" talebini üstlenir: talep "Atandı" olur, atanan kendisidir; BT Sistem için aynısı `SystemStaff` ile
  geçerlidir. Aynı birimin yöneticisi olup personeli olan kullanıcı ve kendi talebini üstlenen talep sahibi
  personel de üstlenebilir. Hem `SoftwareStaff` hem `SystemStaff` olan kullanıcı iki birimin talebini; BT Sistem
  yöneticisi olup `SoftwareStaff` olan kullanıcı BT Yazılım talebini üstlenir (G4).
- [x] AC-2 — Atanmış ya da durumu "Birime İletildi" olmayan (Onay Bekliyor, Atandı, İşlemde, Tamamlandı, İptal
  Edildi) talebin üstlenmesi reddedilir; talep, geçmişi ve denetim kaydı değişmez.
- [x] AC-3 — Öbür birimin personeli, birimin yalnızca yöneticisi olan kullanıcı, personel rolü kaldırılmış
  kullanıcı, talep sahibi (personel değilse), departman yöneticisi ve sistem yöneticisi talebi üstlenemez;
  talebi göremeyen için yanıt "bulunamadı"dır, görebilen için "Bu talebi atama yetkiniz yok." reddidir; talep
  değişmez (G2).
- [x] AC-4 — Ekranın okuduğu halinden sonra değişmiş talebin üstlenmesi reddedilir; sürüm bilgisi olmayan istek
  alan hatasıyla reddedilir (G3). Aynı talebi aynı anda üstlenen iki personelden yalnızca biri atanan olur;
  öbürünün isteği "bulunamadı" ya da "Talep bu arada değişti" ile reddedilir; talep ilk alanın üzerinde kalır,
  tek atama satırı ve tek denetim girdisi yazılır (G1).
- [x] AC-5 — Üstlenme geçmişe bir atama satırı ve denetim kaydına bir atama girdisi yazar; ikisinde de işlemi
  yapan ve atanan üstlenen personeldir. Bu kayıtlardan ya da bildirimden biri yazılamazsa talep değişmez,
  hiçbir kayıt kalmaz.
- [x] AC-6 — Üstlenmede talep sahibi "talebiniz atandı" bildirimini alır; üstlenen ve birim yöneticisi bildirim
  almaz; talep sahibinin bildirimi mevcut "Talebiniz atandı" türünde ve işlemi yapan olarak üstlenenin adıyla
  görünür (G6). Talep sahibi kendi talebini üstlenirse kimse bildirim almaz.
- [x] AC-7 — Talep detayında "Üstlen" düğmesi yalnızca kullanıcı talebi o an üstlenebiliyorsa görünür (AC-1'deki
  kullanıcılar ve talepler); diğer bütün hallerde görünmez. Tıklayınca onay sorulmaz; gönderim sürerken düğme
  pasiftir; başarıda detay "Atandı" ve atanan olarak kullanıcının adıyla güncellenir ve talep "Bana Atananlar"
  listesinde görünür, iletilen görünümünde görünmez. Aynı birimin yöneticisi olup personeli olan kullanıcı
  detayda hem atama bölümünü hem "Üstlen"i görür (G5).
- [x] AC-8 — Üstlenme reddedilir ve talep hâlâ görünürse hata mesajı `alert` olarak duyurulur ve detay güncel
  haliyle görünür; talep artık görünmezse "Talep bulunamadı" ekranı görünür (G1). Düğme
  klavyeyle erişilir ve "Üstlen" adıyla okunur.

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
| Fix rounds | 1 (fix-1: review r1 M-1, L-1; check'te bulunan ikinci üstlenme basışı) |
| Review findings: real / noise / deferred | 2 / 1 / 0 (round 1: M-1, L-1 real, I-1 noise; round 2: temiz; VERIFY: bulgu yok; ayrıca fix-1'de check'in yakaladığı 1 kusur düzeltildi) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
