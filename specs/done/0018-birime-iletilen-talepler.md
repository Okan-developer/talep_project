# Spec 0018 — Birim personelinin birimine iletilen talepleri görmesi

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0018-plan.md`
- Self-critique: done (G1–G6, 2026-12-18, Okan Özkan, önerilerin tamamı kabul; spec onayı: Okan Özkan, 2026-12-18)

## Intent
BT Yazılım ve BT Sistem personeli, birimlerine iletilmiş ama henüz kimseye atanmamış talepleri bugün göremiyor:
Birim Talepleri ekranı yalnızca BT Birim Yöneticisine açık, personel ise yalnızca kendisine atanmış talebi görüyor
(0010 R-2). Birime ne iş geldiğini personel ancak yönetici atadığında öğreniyor. Bu spec ile birimin personeli,
birimine iletilen ve atanmayı bekleyen talepleri Birim Talepleri ekranında listeler, detayını açar, yorum ve dahili
not yazar. Başarı: personel, yöneticiden bağımsız olarak biriminin bekleyen işini görür. Atama yetkisi değişmez;
talebi yine yalnızca birim yöneticisi atar. Bilerek yapılmayanlar: personelin talebi kendine alması, personelin
birimin bütün taleplerini (başkasına atanmış, kapanmış) görmesi, personele bildirim gönderilmesi.

Netleştirme kararları (S1–S7, 2026-12-18, Okan Özkan, önerilerin tamamı kabul):
- S1: "birim", birimin aktif personelidir (`SoftwareStaff` → BT Yazılım, `SystemStaff` → BT Sistem; domain,
  Birim üyeliği). Birim yöneticisinin bugünkü görünürlüğü değişmez.
- S2: personel yalnızca biriminin "Birime İletildi" durumundaki ve atanan kişisi olmayan taleplerini ek olarak
  görür. Talep atanınca (başkasına) personelin görünürlüğünden çıkar. Birimin bütün taleplerini görmek ayrı bir
  spec'tir.
- S3: yer, mevcut Birim Talepleri ekranıdır; personel ekranı S2'deki kapsamla ve atama bölümü olmadan görür.
- S4: personel, listede gördüğü talebin detayını görür (BR-17: liste ve detay aynı filtre); yorum ve dahili not
  0012'deki kurallarla yazılır. Atama ve durum değiştirme yetkisi gelmez.
- S5: personelin talebi kendine alması kapsam dışıdır; backlog'a yazılır.
- S6: birime iletilen talep için personele bildirim kapsam dışıdır; backlog'a yazılır. 0015 değişmez.
- S7: Sistem Yöneticisi, Departman Yöneticisi ve Talep Sahibinin görünürlüğü değişmez.

Öz-eleştiri G1–G6 işlendi (2026-12-18, Okan Özkan, önerilerin tamamı kabul): personel görünümünde başlığın
altında açıklama satırı (G1); Atanan sütunu gösterilmez (G2); durum ve Atanan seçimleri gösterilmez, adresteki ya
da doğrudan istekteki değerleri kapsamı genişletmez (G3); iki birimin personeli iki birimin iletilen taleplerini
tek listede görür (G4); bir birimin yöneticisi yönetici görünümünü görür, personeli olduğu öbür birimin iletilen
talepleri listeye eklenmez (G5); rolü kaldırılan ya da pasifleşen personelin açık oturumu talep görmez (G6).

## Requirements
- R-1 **Görünürlük (BR-17).** Mevcut kurallar (talep sahibi kendi talebini, BT Birim Yöneticisi biriminin bütün
  taleplerini, personel şu an kendisine atanmış talebi görür; 0004, 0010) korunur. Bir kural eklenir:
  - Bir birimin aktif personeli, o birimin durumu "Birime İletildi" olan ve atanan kişisi olmayan taleplerini
    görür.
  - Kural her istekte güncel veriyle uygulanır: talep atanınca, durumu değişince, personel pasifleşince ya da
    personel rolü kaldırılınca personel talebi sonraki isteğinden itibaren görmez (kendisine atanmışsa 0010'daki
    kuralla görmeye devam eder).
  - Liste, detay, yorumlar ve dahili notlar aynı kuraldan geçer.
- R-2 **Ekrana erişim.** Birim Talepleri ekranı ve menü öğesi BT Yazılım ve BT Sistem personeline de açılır.
  Talep Sahibi ve Departman Yöneticisi için erişim değişmez (menüde yok, adres yetkisiz sayfası, doğrudan istekte
  ret).
- R-3 **Personel görünümü.** Yönettiği birim olmayan personel Birim Talepleri'nde:
  - personeli olduğu birimin (iki birimin personeliyse ikisinin, tek listede) R-1 kapsamındaki taleplerini
    görür (G4);
  - başlığın altında "Biriminize iletilen, atanmayı bekleyen talepler" açıklaması yazılır (G1);
  - sütunlar 0010 R-3'tekilerdir, Atanan sütunu hariç (bu listede atanan hep boştur) (G2);
  - sıralama en yeni üstte, sayfada 20 talep; sayfalama ve son dolu sayfaya dönüş 0010 R-9'daki gibidir;
  - arama 0016 R-2, R-4 ve R-5'teki kurallarla çalışır (Talep No ve Başlık, Türkçe harf kuralları, 100 karakter,
    eşleşen talep sayısı, adres çubuğu, menüden açınca sıfırlanma);
  - durum seçimi ve Atanan seçimi (0017) gösterilmez; adreste durum ya da atanan değeri varsa yok sayılır ve
    ekran hata göstermez (G3);
  - talebi atayamaz; detayda atama bölümünü görmez.
- R-4 **Rol birleşimleri.**
  - Bir birimin yöneticisi olan kullanıcı (personel rolü de olsa) ekranı bugünkü yönetici görünümünde görür
    (0010, 0016, 0017; değişmez). Personeli olduğu öbür birimin iletilen talepleri bu listeye eklenmez; detayını
    R-1'e göre görür (G5).
  - Hiçbir birimin yöneticisi ya da personeli olmayan, ekrana erişimi olan kullanıcı (Sistem Yöneticisi,
    departmanı BT birimi olmayan yönetici) "Yönettiğiniz bir BT birimi yok" görmeye devam eder (0010 AC-2).
  - Personel rolü kaldırılan ya da pasifleşen kullanıcının açık oturumu ekrana kısa bir süre daha (oturum
    yenilenene kadar) erişebilir; bu sürede listede hiçbir talep görünmez, detay "bulunamadı" verir (G6).
- R-5 **Detay.** Personel, R-1 kapsamındaki talebin detayında talep bilgilerini, geçmişi, yorumları ve dahili
  notları görür; yorum ve dahili not yazar (0012). Atama bölümü ve durum düğmeleri (İşlemde, Tamamlandı)
  görünmez; doğrudan istekte atama ve durum değişikliği reddedilir, talep değişmez.
- R-6 **Görünürlük sınırları.**
  - Öbür birimin talebi, birimin "Birime İletildi" dışındaki ya da başkasına atanmış talebi personel listesinde
    yer almaz; detayı ve yorumları "bulunamadı" verir; Talep No'su ya da başlığıyla yapılan arama, var olmayan bir
    ifadeyle yapılanla aynı boş sonucu verir.
  - Doğrudan istekte gönderilen durum ya da atanan değeri personelin kapsamını genişletmez: kapsam dışındaki
    talepler hiçbir birleşimde dönmez (G3).
- R-7 **Boş ve hata durumları.**
  - Kapsamda talep yoksa "Biriminize iletilen, atanmayı bekleyen talep yok" yazılır; arama alanı görünür kalır,
    eşleşen talep sayısı yazılmaz.
  - Arama eşleşmezse "Aramanızla eşleşen talep yok", **Filtreleri temizle** ve "0 talep bulundu" (0016).
  - Yükleniyor, hata ve yeniden dene 0016'daki gibidir.
- R-8 **Değişmeyenler.** Taleplerim, Bana Atanan İşler, yönetici görünümündeki Birim Talepleri (0010, 0016, 0017),
  atama kuralları (BR-11), durum geçişleri (BR-12) ve bildirimler (0015) değişmez.

## User experience
- **Flow:**
  1. BT Yazılım personeli menüden **Birim Talepleri**'ni açar.
  2. Başlığın altında "Biriminize iletilen, atanmayı bekleyen talepler" yazar; liste birime iletilmiş, atanmamış
     talepleri en yeni üstte gösterir.
  3. İsterse Talep No'nun ya da başlığın bir parçasıyla arar.
  4. Bir Talep No'ya tıklar; detayda talebi, geçmişi ve yorumları görür, yorum ya da dahili not yazar.
  5. Geri döner; arama korunur, liste güncel veriyle gelir (bu arada atanmış talep listede yoktur).
- **States:**
  - Yükleniyor: ilk açılışta yükleniyor bilgisi; arama değişikliğinde önceki liste göstergeyle görünür kalır.
  - Hata: Türkçe, yeniden dene aynı aramayla yükler.
  - Kapsamda talep yok: "Biriminize iletilen, atanmayı bekleyen talep yok"; arama alanı görünür.
  - Eşleşme yok: "Aramanızla eşleşen talep yok", **Filtreleri temizle**, "0 talep bulundu".
  - Liste ve eşleşen talep sayısı; 20'den fazla talepte sayfalama.
  - Talep bu arada atandı: detaya dönüş ya da yeniden açma "bulunamadı" sayfasını gösterir (mevcut sayfa).
  - Yetkisiz: Talep Sahibi ve Departman Yöneticisi adresi açınca yetkisiz sayfası (değişmez).
- **Design reference:** none — the flow above is the design. Yönetici görünümündeki Birim Talepleri (0010, 0016)
  örnek alınır; arama metinleri 0016'dakilerdir. Ekran görüntüleri VERIFY'da ajan tarafından alınır, SHIP'te
  değerlendirilir.
- **Accessibility:**
  - Arama alanının görünür etiketi vardır; açıklama satırı görünür metindir.
  - Eşleşen talep sayısı ekran okuyucuya duyurulur.
  - Arama, Filtreleri temizle, liste, sayfalama ve detaydaki yorum/dahili not yalnızca klavyeyle kullanılabilir.
  - Odak görünürdür; kontrast spec 0001'deki kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — kayıt bazlı görünürlük (BR-17) personele genişler; ekran
  izni yeni rollere açılır. Kapsam dışı talebin varlığı sızmaz.
- Bu spec 0010 AC-2'deki ve 0016 AC-8'deki "BT Yazılım ve BT Sistem personeli 403 alır" davranışını değiştirir;
  bu davranışı doğrulayan testler spec değişikliği olarak, gerekçesi plan'da yazılarak güncellenir (zayıflatma
  değil; yerine personelin yeni kapsamını doğrulayan testler gelir). 0017 aynı ekranı değiştiriyor; BUILD 0017
  merge edildikten sonra onun üzerine yapılır.
- Bugün talepler yalnızca Birime İletildi, Atandı, İşlemde ve Tamamlandı durumlarına ulaşabiliyor; kapsam dışı
  durumlar test verisiyle hazırlanarak kanıtlanır.
- Out of scope:
  - Personelin talebi kendine alması ("üstlen") — B-37 (S5).
  - Birime iletilen talep için personele bildirim — B-38 (S6).
  - Personelin birimin bütün taleplerini (başkasına atanmış, kapanmış) görmesi (S2).
  - Hem yönetici hem öbür birimin personeli olan kullanıcının iki birimi tek listede görmesi (G5).
  - Sistem Yöneticisinin bütün talepleri görmesi; Excel çıktısı.
- Split: değerlendirildi, gerekmedi — tek kullanıcı yeteneği (birime iletilen talepleri görmek), 9 kabul kriteri.

## Acceptance criteria
- [x] AC-1 — BT Yazılım personeli menüde **Birim Talepleri**'ni görür; ekranda yalnızca BT Yazılım'ın "Birime
  İletildi" ve atanmamış talepleri, en yeni üstte, sayfada 20 talep olarak listelenir (21 talepte 2. sayfada 1).
  Birimin Atandı, İşlemde ve Tamamlandı talepleri ve BT Sistem'in talepleri listelenmez. BT Sistem personeli
  için aynısı geçerlidir.
- [x] AC-2 — Personel görünümünde başlığın altında "Biriminize iletilen, atanmayı bekleyen talepler" yazar;
  Atanan sütunu, durum seçimi, Atanan seçimi ve atama bölümü yoktur. Adreste durum ya da atanan değeri olan sayfa
  hatasız açılır ve aynı listeyi gösterir. Arama 0016'daki kurallarla çalışır: Talep No ve başlık parçası bulur,
  Türkçe büyük/küçük harf eşleşir, 100 karakter sınırı, eşleşen talep sayısı, adres çubuğunda tutulur, menüden
  açınca sıfırlanır.
- [x] AC-3 — Kapsamda talep yokken "Biriminize iletilen, atanmayı bekleyen talep yok" görünür ve sayı yazılmaz;
  arama eşleşmezse "Aramanızla eşleşen talep yok", **Filtreleri temizle** ve "0 talep bulundu" görünür. Yükleme
  başarısız olursa Türkçe hata ve yeniden dene görünür; yeniden dene aynı aramayla yükler.
- [x] AC-4 — Personel listedeki talebin detayında talep bilgilerini, geçmişi, yorumları ve dahili notları görür;
  yorum ve dahili not yazar ve bunlar talep sahibine 0012'deki kurallarla görünür. Atama bölümü ve İşlemde /
  Tamamlandı düğmeleri görünmez; doğrudan istekte atama ve durum değişikliği reddedilir, talep, geçmiş ve
  denetim kaydı değişmez.
- [x] AC-5 — Talep başka personele atandıktan sonra personel listeye dönünce talebi görmez; detayı yeniden açınca
  ve doğrudan istekte (detay, yorumlar, yorum yazma) "bulunamadı" alır. Talep kendisine atanırsa Bana Atanan
  İşler'de ve detayda görmeye devam eder, Birim Talepleri listesinde yer almaz.
- [x] AC-6 — Personel (ekranda ve doğrudan istekte) öbür birimin iletilen talebini, biriminin başkasına atanmış ya
  da Birime İletildi dışındaki talebini hiçbir arama, durum ya da atanan değeriyle almaz; bu taleplerin detayı ve
  yorumları "bulunamadı" verir; Talep No'su ya da başlığıyla yapılan arama, var olmayan bir ifadeyle yapılanla
  aynı boş sonucu verir.
- [x] AC-7 — Pasifleşen ya da personel rolü kaldırılan kullanıcı, açık oturumunun sonraki isteğinde iletilen
  talepleri listede görmez ve detayları "bulunamadı" verir. Personel rolü sonradan verilen kullanıcı, oturumu
  yenilendikten sonra ekranı ve birimin iletilen taleplerini görür.
- [x] AC-8 — Rol birleşimleri: hem SoftwareStaff hem SystemStaff olan kullanıcı iki birimin iletilen taleplerini
  tek listede görür. Bir birimin yöneticisi olan kullanıcı (personel rolü de olsa) yönetici görünümünü 0010, 0016
  ve 0017'deki gibi görür. Sistem Yöneticisi ve departmanı BT birimi olmayan yönetici "Yönettiğiniz bir BT birimi
  yok" görür. Talep Sahibi ve Departman Yöneticisi menüde ekranı görmez, adresi açınca yetkisiz sayfasını,
  doğrudan istekte ret alır.
- [x] AC-9 — Personel görünümünde arama alanının görünür etiketi vardır; eşleşen talep sayısı ekran okuyucuya
  duyurulur; arama, Filtreleri temizle, liste, sayfalama, detaydaki yorum ve dahili not yalnızca klavyeyle
  kullanılabilir.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed (`docs/security.md` görünürlük kuralı, `docs/domain.md`)
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 (onaydan sonra spec metni değişmedi; plan A-1…A-3 test güncellemeleri) |
| Fix rounds | 1 (fix-1: review r1 L-2, I-1, I-2; L-1 A-3 olarak plana yazıldı) |
| Review findings: real / noise / deferred | 4 / 3 / 1 (review r1: 4 real; r2: 1 noise; VERIFY r1: F-1 deferred → B-40, F-2 ve F-3 noise) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
