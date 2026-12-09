# Spec 0011 — Bana Atanan İşler ve İşlemde/Tamamlandı geçişleri

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0011-plan.md`
- Self-critique: done (G1–G5, 2026-12-09, Okan Özkan, önerilerin tamamı kabul; spec onayı: Okan Özkan, 2026-12-09)

## Intent
Bugün BT personeli kendisine atanan talepleri bir listede göremiyor; talebe yalnızca doğrudan
adresle ulaşıyor. Talebi "İşlemde" ya da "Tamamlandı" durumuna da taşıyamıyor. Bu spec ile personel
**Bana Atanan İşler** ekranında şu an kendisine atanmış talepleri görür. Talebin detayından talebi
"İşlemde"ye alır, iş bitince "Tamamlandı" yapar.

Başarı ölçütü üç parçalı. Personel bütün işine tek ekrandan ulaşır. Talep sahibi ve birim yöneticisi
talebin ilerlediğini durumda ve geçmişte görür. Durumu talebin şu anki personelinden başka kimse
değiştiremez.

Bilerek yapılmayanlar:
- kapatma;
- ek bilgi isteme;
- iptal;
- yorum ve çözüm notu;
- bildirimler;
- İşlemde'den geri alma ve Tamamlandı'dan yeniden açma;
- listede durum filtresi.

Netleştirme kararları (Q1–Q7, 2026-12-09, Okan Özkan, önerilerin tamamı kabul):
- Q1: liste kapsamı. Şu an kullanıcıya atanmış bütün talepler durumdan bağımsız listelenir. Sıra en
  yeni oluşturulan önce, sayfada 20 talep, Birim Talepleri'ndeki sütunlar. Durum filtresi yoktur.
- Q2: durumu yalnızca talebin şu anki atanan personeli taşır (BR-12). Bu personel talebin biriminin
  aktif personeli olmalıdır, kural 0010'daki görünürlükle aynıdır. Birim yöneticisi ve Sistem
  Yöneticisi durumu değiştiremez.
- Q3: Tamamlandı'da çözüm notu yoktur. Notlar ve yorumlar ayrı spec'tir (backlog).
- Q4: "İşleme al" onaysız ve tek adımdır. "Tamamla" onay penceresi açar.
- Q5: İşlemde → Atandı geri alma ve Tamamlandı'dan yeniden açma yoktur. Yanlışlıkla işleme alınan
  talepte yönetici yeniden atama yapar; talep böylece "Atandı"ya döner (0010).
- Q6: personel kendisine atanmış Tamamlandı talebi listede ve detayda görmeye devam eder.
- Q7: bildirim üretilmez. Bu bilinçli bir sapmadır; B-28'e "durum değişikliği, tamamlanma" olayları
  eklenir.

## Requirements
- R-1 **Bana Atanan İşler listesi.** Menüdeki **Bana Atanan İşler** ekranı, kullanıcıya şu an
  kendisine atanmış talepleri listeler. Talebin durumu ne olursa olsun listede yer alır.
  - Sütunlar: Talep No, Başlık, Kategori, Talep sahibi, Öncelik, Durum, Oluşturma tarihi.
  - Sıralama en yeni oluşturulan üstte; tamamlanmış talepler ayrıca alta itilmez (G5). Sayfada 20
    talep vardır. Tarih biçimi 0004 R-7'deki gibidir.
  - Talep No'ya tıklayınca talebin detayı açılır.
  - Ekran yalnızca `assignments.view_own` izni olan rollere açıktır. Bugün bu roller BT Yazılım
    Personeli, BT Sistem Personeli ve BT Birim Yöneticisidir. Kendisine atanmış talep olmayan
    kullanıcı "Size atanmış talep yok" bilgisini görür. Personel rolü olmayan BT Birim Yöneticisi
    de bu bilgiyi görür, çünkü ona talep atanamaz (0010 R-1).
  - Liste, 0010'daki görünürlük kuralından geçer (BR-17). Personel rolü kaldırılan kullanıcı, eski
    birimindeki talepleri listede ve detayda görmez.
  - Yeniden atanan talep eski personelin listesinden çıkar, yeni personelin listesine girer.
  - Liste küçülünce açık sayfa boş kalırsa son dolu sayfa gösterilir (0010 R-9).
- R-2 **İşleme alma.** Atanan personel "Atandı" durumundaki talebini detayda **İşleme al** ile
  "İşlemde" durumuna taşır (BR-12). Onay penceresi yoktur. Sonucunda "Talep işleme alındı" bilgisi
  gösterilir.
- R-3 **Tamamlama.** Atanan personel "İşlemde" durumundaki talebini detayda **Tamamla** ile
  "Tamamlandı" durumuna taşır (BR-12).
  - Önce "Talebi tamamlamak istediğinize emin misiniz? Bu işlem geri alınamaz." onay penceresi
    açılır.
  - Vazgeçilirse hiçbir şey değişmez.
  - Onaylanınca pencere hemen kapanır. Gönderiliyor durumu, başarı ve hata bilgisi detaydaki
    bölümde gösterilir (G2).
  - Onaylanırsa talep "Tamamlandı" olur ve "Talep tamamlandı" bilgisi gösterilir.
- R-4 **Kim, hangi durumda.** Durumu yalnızca talebin şu anki atanan personeli değiştirebilir.
  - Bu personel talebin biriminin aktif personeli olmalıdır.
  - Sistem Yöneticisi, talep sahibi, birim yöneticisi, eski personel ve başka personel durumu
    değiştiremez. Talebin sahibi aynı zamanda atanan personelse durumu değiştirebilir.
  - Yalnızca iki geçiş yapılabilir: Atandı → İşlemde ve İşlemde → Tamamlandı.
  - Diğer bütün geçişler (ör. Atandı → Tamamlandı, Tamamlandı → İşlemde, aynı duruma geçiş)
    "Talep bu durumda bu işlem yapılamaz." hatasıyla reddedilir ve talep değişmez (BR-2; G3).
  - Görme yetkisi olmayana talep 404 ile gizlenir. Talebi görüp durumu değiştiremeyene 403 döner.
    Bu kural 0010 R-2 ile aynıdır.
  - Detaydaki işlem düğmesi yalnızca işlem yapılabilir durumda ve yalnızca atanan personele
    görünür.
  - Personel rolü de olan bir birim yöneticisi kendine atanmış talepte hem Atama bölümünü hem durum
    işlemi bölümünü görür. İkisi birbirinden bağımsızdır (G1).
  - Tamamlandı talepte bu spec'te hiçbir işlem yoktur. Atama ve yeniden atama yapılamaz (0010 AC-4
    korunur; G4).
- R-5 **Geçmiş ve denetim (BR-14).** Her durum değişikliği işlemle aynı transaction'da yazılır.
  Biri yazılamazsa hiçbiri yazılmaz.
  - Geçmişe "İşleme alındı" ya da "Tamamlandı" satırı, işlemi yapan ve tarihle yazılır.
  - Denetim kaydına işlemi yapan, talep, eski ve yeni durum ve tarih yazılır.
- R-6 **Eşzamanlılık.** Detay ekranı açıldıktan sonra talep değiştiyse işlem reddedilir. Örnekler:
  yönetici talebi yeniden atadı ya da talep başka bir sekmeden işleme alındı.
  - Ret mesajı: "Talep bu arada değişti. Güncel hâli gösteriliyor." Ekran güncel talebi gösterir.
  - Aynı anda gönderilen iki işlemden yalnızca biri uygulanır.
  - Yeniden atanmış bir talepte eski personel işlem yapamaz. Talebi artık görmediği için 404 alır
    ve ekran "Talep bulunamadı" gösterir.
- R-7 **Diğerlerinin görünümü.** Talep sahibi ve birim yöneticisi yeni durumu ve geçmiş satırlarını
  detayda görür. Birim yöneticisi yeni durumu Birim Talepleri'nde de görür. İşlem düğmelerini
  görmezler.

## User experience
- **Flow:**
  1. Personel menüden **Bana Atanan İşler**'i açar. Kendisine atanmış talepler listelenir.
  2. "Atandı" durumundaki bir talebi açar ve **İşleme al**'a basar.
  3. Talep "İşlemde" olur. Geçmişte "İşleme alındı" satırı görünür ve "Talep işleme alındı" bilgisi
     gösterilir.
  4. İş bitince **Tamamla**'ya basar ve onay penceresinde onaylar.
  5. Talep "Tamamlandı" olur. Geçmişte "Tamamlandı" satırı görünür ve "Talep tamamlandı" bilgisi
     gösterilir. Talep listede kalır.
- **States:**
  - Bana Atanan İşler:
    - yükleniyor;
    - hata (yeniden dene);
    - "Size atanmış talep yok";
    - liste;
    - sayfalama (20'den fazlaysa).
  - Durum işlemi bölümü:
    - Bölüm yalnızca atanan personele görünür, Atandı ya da İşlemde durumunda.
    - İşleme al ya da Tamamla düğmesi.
    - Tamamla onay penceresi (onayla / vazgeç).
    - Gönderiliyor: düğme bekler, iki kez gönderilmez.
    - Başarı bilgisi.
    - Hata: sunucuya ulaşılamadı, Türkçe ve yeniden denenebilir.
    - "Talep bu arada değişti".
    - "Talep bulunamadı" (talep artık görülemiyor).
  - Diğer durumlarda ve diğer kullanıcılarda bölüm görünmez.
- **Design reference:** none — the flow above is the design.
  - Birim Talepleri listesi, 0010'daki Atama bölümü ve ortak bileşenler (boş, yükleniyor, hata,
    onay penceresi) kullanılır.
  - Ekran görüntülerini VERIFY'da ajan alır, SHIP'te değerlendirilir.
- **Accessibility:**
  - İşleme al ve Tamamla düğmeleri ve onay penceresi yalnızca klavyeyle kullanılabilir.
  - Onay penceresi açılınca odak pencereye girer ve pencere içinde kalır. Esc vazgeç demektir.
    Pencere kapanınca odak Tamamla düğmesine döner.
  - İşlemin sonucu ekran okuyucuya duyurulur. Başarıda odak başarı bilgisine, hatada yeniden dene
    düğmesine gider; sayfa gövdesine düşmez (spec 0008 odak kuralı).
  - Liste ve sayfalama 0004/0008'deki klavye ve odak kurallarına uyar. Kontrast spec 0001'deki
    kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`). Durum değişikliği izni yalnızca atanan
  personeldedir; liste görünürlüğü BR-17'ye bağlıdır.
- Sensitive area: Onay motoru (`docs/domain.md`). Talep durum geçişleri (BR-2): Atandı → İşlemde,
  İşlemde → Tamamlandı.
- Bilinçli sapma: BR-15 durum değişikliğini ve tamamlanmayı bildirim olayı sayar. Bildirim modülü
  olmadığından bu spec bildirim üretmez. B-28 kaydına bu iki olay eklenir.
- Out of scope:
  - kapatma (Tamamlandı → Kapatıldı);
  - ek bilgi isteme;
  - iptal;
  - yorumlar, dahili notlar, çözüm notu, ekler;
  - bildirimler;
  - İşlemde → Atandı geri alma, Tamamlandı'dan yeniden açma;
  - Bana Atanan İşler'de durum filtresi, arama ve sıralama değiştirme;
  - birden çok talebi aynı anda taşıma;
  - SLA ve geciken talep gösterimi.
- Spec onaylanınca `specs/backlog.md`'ye "Talep yorumları ve çözüm notu" ve "Bana Atanan İşler'de
  durum filtresi" kayıtları açılır. B-28'e durum
  değişikliği ve tamamlanma olayları eklenir.
- Split: 0010'un S1 kararıyla bölündü (0010 + 0011). Bu spec tek bir kullanıcı yeteneğidir
  (personelin işini yürütmesi).

## Acceptance criteria
- [x] AC-1 — Personel Bana Atanan İşler'de kendisine şu an atanmış talepleri her durumda görür.
  - Sütunlar R-1'deki gibidir. Sıra en yeni üstte, sayfada 20 talep.
  - 21 talepte 2. sayfada 1 talep vardır.
  - Başka personele atanmış ya da atanmamış talepler listede yoktur.
  - Yeniden atanan talep eski personelin listesinden çıkar, yenisinin listesinde görünür.
- [x] AC-2 — Kendisine atanmış talep olmayan kullanıcı "Size atanmış talep yok" görür. Personel
  rolü olmayan BT Birim Yöneticisi de buna dahildir.
  - `assignments.view_own` izni olmayan roller (Talep Sahibi, Departman Yöneticisi, Sistem
    Yöneticisi) menüde ekranı görmez.
  - Bu roller adresi açınca yetkisiz sayfasını görür; doğrudan istekte 403 alır.
  - Personel rolü kaldırılan kullanıcı eski birimindeki talepleri listede görmez.
- [x] AC-3 — Atanan personel "Atandı" talebi İşleme al ile "İşlemde" yapar.
  - Detayda yeni durum görünür ve "Talep işleme alındı" duyurulur.
  - Talep Bana Atanan İşler'de ve Birim Talepleri'nde "İşlemde" görünür.
- [x] AC-4 — Atanan personel "İşlemde" talebi Tamamla ile onay penceresini onaylayarak "Tamamlandı"
  yapar.
  - "Talep tamamlandı" duyurulur ve talep listede kalır.
  - Pencerede vazgeçilirse ya da Esc'e basılırsa talep değişmez ve odak Tamamla düğmesine döner.
  - Onaylanınca pencere kapanır; gönderiliyor durumu ve sonuç detaydaki bölümde görünür.
- [x] AC-5 — Doğrudan istekte (ekranı atlayarak) şu işlemler reddedilir; talep, geçmiş ve denetim
  kaydı değişmez:
  - talep sahibi, birim yöneticisi, aynı birimin başka personeli ve Sistem Yöneticisi (talebi
    görenlere 403, görmeyenlere 404);
  - yeniden atamadan sonra eski personel (404);
  - personel rolü kaldırılmış atanan kullanıcı (404);
  - izin verilmeyen geçişler: Atandı → Tamamlandı, Tamamlandı → İşlemde, aynı duruma geçiş, Birime
    İletildi ve diğer durumlardan geçiş ("Talep bu durumda bu işlem yapılamaz.").
  - Talebin sahibi aynı zamanda atanan personelse işlemi yapabilir.
- [x] AC-6 — Geçmiş ve denetim kaydı:
  - Her işlemden sonra geçmişte "İşleme alındı" / "Tamamlandı" satırı işlemi yapan ve tarihle
    görünür.
  - Denetim kaydında işlemi yapan, talep, eski ve yeni durum yazılıdır.
  - Kayıtlardan biri yazılamazsa durum da değişmez.
- [x] AC-7 — Görünürlük:
  - İşlem bölümü yalnızca atanan personele ve yalnızca Atandı ya da İşlemde durumunda görünür.
  - Talep sahibi ve birim yöneticisi yeni durumu ve geçmiş satırlarını görür, işlem düğmelerini
    görmez.
  - Personel rolü de olan yönetici kendine atanmış talepte iki bölümü birlikte görür.
  - Korunan davranış: Tamamlandı talepte atama bölümü görünmez ve doğrudan istekte atama
    reddedilir (0010 AC-4).
  - Taleplerim değişmez: yalnızca kullanıcının oluşturduğu talepleri listeler.
- [x] AC-8 — Eşzamanlılık:
  - Aynı talebe aynı anda gönderilen iki işlemden yalnızca biri uygulanır. Diğeri "Talep bu arada
    değişti. Güncel hâli gösteriliyor." alır, ekran güncel durumu gösterir ve geçmişte tek satır
    vardır.
  - Detay açıldıktan sonra talep yeniden atanırsa eski personelin işlemi reddedilir ve ekran
    "Talep bulunamadı" gösterir.
- [x] AC-9 — Bana Atanan İşler ve işlem bölümünün yükleniyor ve hata durumları Türkçedir; hata
  yeniden denenebilir.
  - İşlem gönderilirken düğme bekler ve iki kez gönderilmez.
  - Liste, düğmeler ve onay penceresi yalnızca klavyeyle kullanılabilir. Pencerede odak içeride
    kalır.
  - Sonuç ekran okuyucuya duyurulur.
  - Odak başarıda başarı bilgisine, hatada yeniden dene düğmesine gider; sayfa gövdesine düşmez.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed (`docs/domain.md` uygulanan geçişler, `docs/security.md` durum değişikliği izni)
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 2 (fix-1 review r1; fix-2 VERIFY V-1, yalnızca test) |
| Review findings: real / noise / deferred | 6 / 4 / 1 (round 1: 5 real + 4 noise, round 2: temiz, VERIFY: 1 real + 1 defer B-32) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
