# Spec 0015 — Uygulama içi bildirimler (oluşturma, atama, işleme alma, tamamlama)

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0015-plan.md`
- Self-critique: done (G1–G4, 2026-12-14, Okan Özkan, önerilerin tamamı kabul; spec onayı: Okan Özkan, 2026-12-14)

## Intent
Talep sahipleri ve BT çalışanları, kendilerini ilgilendiren bir şey olduğunda ekranları yoklamadan haberdar
olmak istiyor: birime yeni bir talep gelmesi, talebin bir personele atanması, işe başlanması, işin
tamamlanması (BR-15; B-28). Bu spec ile uygulama içi bildirim gelir: üst barda okunmamış sayısı, son
bildirimleri gösteren bir panel, bütün bildirimlerin listelendiği bir sayfa ve okundu işareti. Başarı: ilgili
kişi olaydan sonraki ilk sayfa geçişinde ya da en geç bir dakika içinde bildirimi görür ve tek tıkla talebe
gider. Hiçbir bildirim, alıcının göremeyeceği bir talebi açığa çıkarmaz. Bilerek yapılmayanlar: e-posta ve
diğer kanallar, anlık itme, bildirim tercihleri, bildirim silme, henüz uygulanmamış olayların (onay bekleniyor,
onay, ret, ek bilgi) bildirimleri.

Netleştirme kararları (S1–S6, 2026-12-14, Okan Özkan, önerilerin tamamı kabul):
- S1: Bugün var olan dört olay (oluşturma, atama/yeniden atama, İşlemde, Tamamlandı); yalnızca uygulama içi
  kanal. BR-15'in diğer olayları onları getiren spec'lere aittir.
- S2: Alıcılar R-2'deki tablodur; işlemi yapan kendi işlemi için, pasif kullanıcı hiç bildirim almaz.
- S3: Bildirim yalnızca Talep No, başlık, olay metni, işlemi yapanın adı ve zamanı taşır. Alıcı olay anında
  talebi görebilen biridir. Tıklama talep detayını her zamanki görünürlük kuralıyla açar. Herkes yalnızca
  kendi bildirimlerini görür ve işaretler.
- S4: Zil + okunmamış sayısı (99+), son 10 bildirimlik panel, `/bildirimler` sayfası (20'şer, en yeni üstte),
  tıklayınca okundu + talebe git, "Tümünü okundu işaretle"; sayı sayfa geçişlerinde ve sekme görünürken
  60 saniyede bir yenilenir.
- S5: Bildirimler silinmez; okunmuşlar listede kalır. Temizlik kuralı backlog'a girer.
- S6: Tek spec; kriterler ~10'u aşarsa ikiye bölünmesi önerilir.

Öz-eleştiri G1–G4 işlendi (2026-12-14, Okan Özkan, önerilerin tamamı kabul): aynı olayda birden çok satıra
uyan kişi tek bildirim alır (R-2); geriye dönük bildirim yok (R-10); iki sekme arasında 60 saniyeye kadar fark
kabul edilir (Constraints); işlemi yapanın adı olay anındaki adıdır (R-3).

## Requirements
- R-1 **Olay anında bildirim.** R-2'deki olaylar gerçekleştiğinde, tablodaki her alıcı için bir bildirim
  oluşur. Bildirim alıcı başına tutulur ve okunmamış olarak başlar (BR-15).
- R-2 **Olaylar ve alıcılar.**

  | Olay | Alıcı | Metin |
  |---|---|---|
  | Talep oluşturuldu ve doğrudan birime iletildi (0 adımlı akış) | Talebin BT biriminin aktif BT Birim Yöneticileri | "Biriminize yeni talep geldi" |
  | Talep oluşturuldu ve onay bekliyor | — (onay motoru spec'ine kalır) | — |
  | Talep atandı | Atanan personel | "Size talep atandı" |
  | Talep atandı | Talep sahibi | "Talebiniz atandı" |
  | Talep yeniden atandı | Yeni personel, talep sahibi (yukarıdaki metinlerle) ve önceki personel | önceki personele: "Talep başka personele atandı" |
  | Talep İşlemde durumuna geçti | Talep sahibi | "Talebiniz işleme alındı" |
  | Talep Tamamlandı durumuna geçti | Talep sahibi | "Talebiniz tamamlandı" |

  - İşlemi yapan kişi kendi işlemi için bildirim almaz.
  - Pasif kullanıcı bildirim almaz.
  - Bir kişi aynı olayda birden çok alıcı satırına uyarsa tek bildirim alır; metin tablodaki ilk uyan
    satırınkidir (ör. kendi talebi kendisine atanan personel "Size talep atandı" alır) (G1).
- R-3 **İçerik.** Bildirim olay metnini, Talep No'yu, talep başlığını, işlemi yapanın adını ve olay zamanını
  taşır. Talebin açıklaması, yorumları, dahili notları ve başka hiçbir alanı bildirimde yer almaz. İşlemi
  yapanın adı olay anındaki adıdır; sonradan değişse de bildirim değişmez (yorumlardaki gibi; G4).
- R-4 **Görünürlük (BR-17).**
  - Bildirim yalnızca olaydan hemen önce ya da hemen sonra talebi görme yetkisi olan alıcıya oluşur.
  - Kullanıcı yalnızca kendi bildirimlerini görür, sayar ve okundu işaretler. Başka bir kullanıcının
    bildirimine yapılan her istek, var olmayan bir bildirime yapılanla aynı sonucu verir.
  - Bildirimden talebe gidiş, talep detayının bugünkü görünürlük kuralına tabidir. Erişimi sonradan kalkan
    kullanıcı (ör. talep başkasına atandı) bugünkü "Talep bulunamadı" ekranını görür.
- R-5 **Okunmamış sayısı.** Üst barda bir bildirim düğmesi ve okunmamış bildirim sayısı bulunur.
  - Sayı yoksa (0) rozet görünmez; 99'dan büyükse "99+" yazılır.
  - Sayı her sayfa geçişinde ve sekme görünürken en geç 60 saniyede bir güncellenir.
  - Parolasını değiştirmesi zorunlu kullanıcının ekranında düğme yoktur (spec 0006); bildirimleri birikir.
- R-6 **Panel.** Düğme son 10 bildirimi gösteren bir panel açar; panelde **Tümünü gör** bağlantısı ve
  **Tümünü okundu işaretle** düğmesi bulunur.
- R-7 **Bildirimler sayfası.** `Bildirimler` sayfası kullanıcının bütün bildirimlerini en yeni üstte,
  sayfada 20 bildirimle listeler. Okunmuş ve okunmamış bildirim yalnızca renkle değil, metinle de ayırt edilir.
- R-8 **Okundu işareti.**
  - Bir bildirime tıklamak onu okundu yapar ve talebin detayına götürür.
  - **Tümünü okundu işaretle** kullanıcının bütün okunmamış bildirimlerini okundu yapar; okunmamış bildirim
    yoksa düğme etkin değildir.
  - Okundu işareti geri alınmaz; bildirimler silinmez (S5).
- R-9 **İşlemle birlikte.** Bildirim, onu doğuran işlemle birlikte oluşur: işlem başarısız olur ya da geri
  alınırsa bildirim de oluşmaz; bildirim oluşturulamazsa işlem de tamamlanmaz.
- R-10 **Geriye dönük yok.** Bu spec yayına girmeden önce olmuş olaylar için bildirim oluşmaz (G2).

## User experience
- **Flow:**
  1. Bir olay olur (ör. BT Birim Yöneticisi talebi personele atar).
  2. Alıcı herhangi bir sayfadayken, sonraki sayfa geçişinde ya da en geç 60 saniye içinde zilde okunmamış
     sayısını görür.
  3. Zile tıklar; panel son 10 bildirimi gösterir.
  4. Bir bildirime tıklar; bildirim okundu olur, talebin detayı açılır, sayı bir azalır.
  5. Ya da **Tümünü gör** ile Bildirimler sayfasına gider, sayfalar arasında gezer; ya da
     **Tümünü okundu işaretle** ile sayıyı sıfırlar.
- **States:**
  - Zil: okunmamış yok (rozet yok) · 1–99 · 99+.
  - Panel ve sayfa: yükleniyor · hata (Türkçe metin ve **Tekrar dene**) · boş ("Bildiriminiz yok") · liste.
  - Sayfalama: 20'den fazla bildirimde sonraki ve önceki sayfa.
  - Okundu işaretleme başarısız: Türkçe hata; bildirim okunmamış kalır, sayı değişmez.
  - Erişimi kalkmış talebe giden bildirim: bugünkü "Talep bulunamadı" ekranı.
  - Zorunlu parola değişikliği ekranı: zil yok.
- **Design reference:** none — the flow above is the design. Üst bardaki mevcut düğmeler ve Taleplerim'deki
  liste ve sayfalama örnek alınır. Ekran metinleri: düğmenin erişilebilir adı "Bildirimler" (okunmamış varsa
  "Bildirimler, <n> okunmamış"), "Tümünü gör", "Tümünü okundu işaretle", "Bildiriminiz yok", okunmamış
  bildirimde "Okunmadı" etiketi, R-2'deki olay metinleri. Tarih biçimi Taleplerim'deki gibidir. Ekran
  görüntüleri VERIFY'da ajan tarafından alınır, SHIP'te değerlendirilir.
- **Accessibility:**
  - Düğmenin erişilebilir adı okunmamış sayısını içerir.
  - Panel klavyeyle açılır, Esc ile kapanır, kapanınca odak zile döner.
  - Panel, sayfa, bildirimler, **Tümünü okundu işaretle** ve sayfalama yalnızca klavyeyle kullanılabilir.
  - Odak görünürdür; kontrast spec 0001'deki kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — kayıt bazlı görünürlük (BR-17): bildirim yalnızca olaydan
  hemen önce ya da hemen sonra talebi görebilen alıcıya oluşur, kullanıcı başkasının bildirimini göremez ve işaretleyemez, bildirim
  talebin görünmeyen alanlarını taşımaz.
- Mimari `docs/architecture.md`'deki Bildirim modülü tanımına uyar; yeni kanal bu spec'te eklenmez.
- Önceki spec'lerdeki bilinçli sapmalar (0004 oluşturma, 0010 atama, 0011 durum değişikliği ve tamamlanma) bu
  spec'le kapanır. B-28 kaydı, bu işi kapatan commit'te `specs/backlog.md`'den silinir.
- Okunmamış sayısının iki sekme arasında 60 saniyeye kadar farklı görünmesi kabul edilir (G3).
- Out of scope:
  - E-posta, SMS ve diğer kanallar; anlık itme (sunucudan push).
  - Bildirim tercihleri, sessize alma, bildirim silme ya da gizleme, okunmadı'ya geri çevirme.
  - Onay bekleniyor, onay, ret, ek bilgi istenmesi, iptal, kapatma ve yorum bildirimleri.
  - Eski bildirimlerin temizlenmesi (B-34).
  - Bildirimler sayfasında filtre ve arama.
- Split: değerlendirildi, gerekmedi — tek kullanıcı yeteneği (bildirim almak ve okumak), 10 kabul kriteri;
  ekransız bildirimin kullanıcıya değeri yok (S6).

## Acceptance criteria
- [x] AC-1 — 0 adımlı akışla oluşturulup birime iletilen talep için o birimin aktif BT Birim Yöneticileri
  "Biriminize yeni talep geldi" bildirimi alır; öbür birimin yöneticileri, pasif yönetici ve talebi oluşturan
  yönetici almaz. Onay bekleyen bir talep için hiç kimse bildirim almaz.
- [x] AC-2 — Atamada atanan personel "Size talep atandı", talep sahibi "Talebiniz atandı" alır. Yeniden
  atamada ayrıca önceki personel "Talep başka personele atandı" alır. Atamayı yapan yönetici kendisi için
  bildirim almaz; pasif talep sahibi almaz. Kendi talebi kendisine atanan personel tek bildirim ("Size talep
  atandı") alır.
- [x] AC-3 — Talep İşlemde'ye geçince talep sahibi "Talebiniz işleme alındı", Tamamlandı'ya geçince
  "Talebiniz tamamlandı" alır. Talep sahibi aynı zamanda atanan personelse bildirim almaz.
- [x] AC-4 — Bildirim olay metnini, Talep No'yu, başlığı, işlemi yapanın adını ve zamanı gösterir. Hiçbir
  bildirim yanıtında talebin açıklaması, yorumu ya da dahili notu yer almaz.
- [x] AC-5 — Kullanıcı yalnızca kendi bildirimlerini listeler ve sayar. Başka kullanıcının bildirimini okundu
  işaretleme isteği, var olmayan bir bildirimle aynı yanıtı alır ve bildirim okunmamış kalır. Oturumsuz istek
  401 alır. Yeniden atamadan sonra önceki personelin bildirimi talebe götürür ve "Talep bulunamadı" görünür.
- [x] AC-6 — Zil okunmamış sayısını gösterir: 0'da rozet yok, 1–99'da sayı, 100'de "99+". Düğmenin erişilebilir
  adı sayıyı içerir. Sayı sayfa geçişinde ve sekme görünürken 60 saniye içinde yeni bildirimi gösterir.
  Zorunlu parola değişikliği ekranında zil yoktur.
- [x] AC-7 — Panel son 10 bildirimi en yeni üstte gösterir; 11. bildirim panelde yoktur, **Tümünü gör**
  sayfasında vardır. Panel yükleniyor, hata (**Tekrar dene** ile yeniden yükler) ve "Bildiriminiz yok"
  durumlarını gösterir. Panel klavyeyle açılır, Esc ile kapanır, odak zile döner.
- [x] AC-8 — Bildirimler sayfası en yeni üstte, sayfada 20 bildirim gösterir: 21 bildirimde 2. sayfada 1
  bildirim, tam 20 bildirimde sonraki sayfa yoktur. Okunmamış bildirim "Okunmadı" etiketini taşır. Sayfa
  yükleniyor, hata ve boş durumlarını gösterir; sayfa ve sayfalama yalnızca klavyeyle kullanılabilir.
- [x] AC-9 — Bir bildirime tıklamak onu okundu yapar, talebin detayını açar ve sayıyı bir azaltır.
  **Tümünü okundu işaretle** bütün okunmamışları okundu yapar ve sayıyı sıfırlar; okunmamış yokken etkin
  değildir. İşaretleme başarısız olursa Türkçe hata görünür, bildirim okunmamış ve sayı aynı kalır.
- [x] AC-10 — Atama ya da durum değişikliği başarısız olursa ya da geri alınırsa (ör. eşzamanlı değişiklik
  reddi) hiçbir bildirim oluşmaz; bildirim yazılamazsa işlem de tamamlanmaz ve talep değişmez.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 1 (R-4 ve Constraints ifadesi: "olaydan hemen önce ya da hemen sonra", plan onayında; A-4) |
| Fix rounds | 1 (fix-1: review r1 M-1, M-2, L-1, L-2) |
| Review findings: real / noise / deferred | 4 / 3 / 1 (round 1: 4 real, 2 noise; round 2: temiz; VERIFY: F-1 defer → B-35, F-2 noise) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
