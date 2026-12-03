# Spec 0005 — Kullanıcı yönetimi: liste, düzenleme, pasifleştirme

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0005-plan.md`
- Self-critique: done

## Intent
Sistem Yöneticisi bugün kullanıcılara rol veremiyor, departmanlarını düzeltemiyor ve ayrılan bir
çalışanın erişimini kapatamıyor; kullanıcılar ve rolleri yalnızca başlangıç verisinde tanımlı. Bu
spec ile Sistem Yöneticisi kullanıcıları uygulama içinden listeler, arar, adını, departmanını ve
rollerini düzenler, kullanıcıyı pasifleştirir ve yeniden etkinleştirir; her değişiklik denetim
kaydına yazılır. Başarı: bir kullanıcıya rol verildiğinde kod değişikliği olmadan menüsü ve
yetkileri değişir, pasifleştirilen kullanıcı giriş yapamaz ve sistem hiçbir zaman aktif Sistem
Yöneticisiz kalmaz. Bilinçli olarak yapılmayanlar: kullanıcı oluşturma ve ilk parola (spec 0006),
yeni rol tanımlama ya da rol → izin eşlemesini değiştirme, kullanıcı silme, e-posta daveti ve
parola sıfırlama.

## Requirements
- R-1 **Erişim.** Kullanıcı Yönetimi ekranı ve bütün işlemleri yalnızca Kullanıcı Yönetimi iznine
  sahip kullanıcılara (bugün yalnızca `Admin` rolü; spec 0002, R-11) açıktır. Diğer roller menüde
  öğeyi görmez; adresi elle açarsa spec 0002'deki yetkisiz davranışı görür. Doğrudan isteklerde
  girişsiz istek "giriş gerekli", yetkisiz istek "yetkiniz yok" yanıtı alır ve hiçbir değişiklik
  yapılmaz.
- R-2 **Liste.** Liste her kullanıcı için ad soyad, e-posta, departman, rolleri (Türkçe adlarıyla,
  `docs/domain.md` Roller) ve durumu (Aktif / Pasif) gösterir. Sıralama ad soyada göre, Türkçe
  alfabe sırasıyla artandır. Sayfa başına 20 kullanıcı gösterilir.
- R-3 **Arama ve filtre.** Arama metni ad soyad ya da e-postanın herhangi bir yerinde aranır;
  büyük/küçük harf ve Türkçe harf eşlemesi (İ/i, I/ı) duyarsızdır, baştaki ve sondaki boşluklar
  yok sayılır, boş arama filtre uygulamaz. Departman, rol ve durum filtreleri vardır (her biri
  varsayılan "Tümü"); arama ve filtreler birlikte uygulanır (hepsine uyan kullanıcılar). Arama ya
  da filtre değişince liste ilk sayfaya döner.
- R-4 **Düzenleme.** Sistem Yöneticisi bir kullanıcının ad soyadını, departmanını ve rollerini
  düzenler.
  - Ad soyad zorunludur; baştaki/sondaki boşluklar kırpıldıktan sonra 2–100 karakterdir.
  - Departman zorunludur ve tanımlı 6 departmandan biridir.
  - En az bir rol seçilir; roller tanımlı 6 rolden seçilir.
  - E-posta görüntülenir ama değiştirilemez; istekte gönderilse de yok sayılır.
  - Hiçbir alan değişmeden kaydetme başarılı sayılır, ama değişiklik ve denetim kaydı oluşturmaz.
  - Başarılı kaydetmede "Kullanıcı güncellendi" mesajı görünür ve liste yeni değerleri gösterir.
  - Kullanıcı, düzenleme sayfası açıldıktan sonra başka biri tarafından değiştirildiyse (düzenleme,
    pasifleştirme ya da etkinleştirme) kaydetme "Bu kullanıcı siz düzenlerken değiştirildi. Sayfayı
    yenileyip tekrar deneyin." mesajıyla reddedilir; hiçbir değişiklik yapılmaz, girilen değerler
    korunur.
- R-5 **Pasifleştirme ve etkinleştirme.** Sistem Yöneticisi aktif kullanıcıyı onay iletişim kutusu
  üzerinden pasifleştirir, pasif kullanıcıyı aynı şekilde yeniden etkinleştirir. Kullanıcı silinmez;
  talepleri, geçmişi ve denetim kayıtları olduğu gibi kalır. Pasif kullanıcı doğru parolayla da
  giriş yapamaz ve "Hesabınız kullanıma kapalı. Sistem Yöneticinize başvurun." mesajını alır. Bu
  mesaj yalnızca parola doğruysa gösterilir; yanlış parolada pasif hesap da her zamanki "E-posta ya
  da parola hatalı." yanıtını alır (hesabın pasif olduğu parola bilinmeden öğrenilemez).
  Yeniden etkinleştirilen kullanıcı normal giriş yapar.
- R-6 **Değişikliğin açık oturuma etkisi.** Rolleri ya da departmanı değişen ve pasifleştirilen
  kullanıcının bütün açık oturumlarının yenilenmesi değişiklik anında iptal edilir; kullanıcı en
  geç erişim süresinin (15 dakika) sonunda giriş ekranına döner. Yeniden giriş yapan kullanıcının
  menüsü ve izinleri yeni rollerini yansıtır. Yalnızca ad soyad değişikliği oturumu etkilemez;
  kullanıcı yeni adını bir sonraki oturum yenilemesinde (en geç 15 dakika) ya da yeni girişte üst
  barda görür.
- R-7 **Kendini kilitleme koruması.**
  - Sistem Yöneticisi kendisini pasifleştiremez.
  - Kendi `Admin` rolünü kaldıramaz (diğer rollerini değiştirebilir).
  - Sistemde her zaman en az bir aktif `Admin` kalır: son aktif Admin'in pasifleştirilmesi ya da
    Admin rolünün kaldırılması reddedilir. Aynı anda yapılan işlemler de bu kuralı bozamaz.
  - Reddedilen işlem Türkçe bir mesajla bildirilir ve hiçbir değişiklik yapılmaz.
- R-8 **Denetim kaydı.** Her başarılı düzenleme, pasifleştirme ve etkinleştirme bir denetim kaydı
  (`AuditLog`) üretir: işlemi yapan, hedef kullanıcı, işlem zamanı ve değişen her alanın önceki ve
  sonraki değeri. Kayıt işlemle aynı transaction'da yazılır (BR-14); işlem başarısız olursa kayıt
  da yazılmaz. Parola, parola özeti ya da token hiçbir denetim kaydında yer almaz.
- R-9 **Departman yöneticisi tanımı.** `DepartmentManager` rolündeki kullanıcı kendi departmanının
  yöneticisi sayılır. Bu spec tanımı `docs/domain.md`'ye ekler; onay adımlarında nasıl kullanılacağı
  (aynı departmanda birden çok yönetici dahil) onay motoru spec'inde belirlenir.
- R-10 **Demo kullanıcılar (yalnızca Development).** Uygulamanın yeniden başlatılması Sistem
  Yöneticisinin demo kullanıcılarda yaptığı değişiklikleri (ad, departman, roller, durum) ezmez.
  Giriş ekranındaki demo kullanıcı listesi kullanıcıların güncel ad ve rollerini gösterir; pasif
  kullanıcılar listede yer almaz.

## User experience
- **Flow:**
  1. Sistem Yöneticisi menüden **Kullanıcı Yönetimi**'ni açar; kullanıcı listesi görünür.
  2. Arama kutusuna yazar ya da departman, rol, durum filtrelerini seçer; liste daralır.
  3. Bir satıra tıklar; kullanıcının düzenleme sayfası açılır (e-posta salt okunur; ad soyad,
     departman, roller düzenlenebilir; durumu ve **Pasifleştir** ya da **Etkinleştir** düğmesi).
  4. Değişiklik yapıp **Kaydet**'e basar; "Kullanıcı güncellendi" mesajı görünür.
  5. **Pasifleştir**'e basar; onay iletişim kutusu kullanıcının adını gösterir; **Pasifleştir** ile
     onaylar ya da **Vazgeç** ile kapatır. Onayda durum Pasif olur.
- **States:**
  - Liste: yükleniyor · hata (yeniden dene) · sonuç yok ("Aramanıza uyan kullanıcı yok" ve
    **Filtreleri temizle**) · liste · sayfalama (20'den fazla sonuçta sonraki/önceki sayfa).
  - Düzenleme sayfası: yükleniyor · hata (yeniden dene) · "Kullanıcı bulunamadı" (listeye dönüş
    bağlantısıyla) · form · alan hatası (Türkçe, alanın yanında, değerler korunur) · kaydediliyor
    (düğme kullanılamaz) · kural ihlali (R-7 mesajı, değerler korunur) · eşzamanlı değişiklik
    (R-4 mesajı, değerler korunur) · sunucu hatası (genel Türkçe
    mesaj, değerler korunur) · başarı mesajı.
  - Onay iletişim kutusu: açık · işleniyor (düğmeler kullanılamaz) · hata (mesaj kutu içinde).
  - Yetkisiz: spec 0002'deki yetkisiz ekranı.
- **Design reference:** none — the flow above is the design. Mevcut kabuk ve ortak bileşenler
  (Taleplerim listesi ve talep formu deseni; boş, yükleniyor, hata ekranları) kullanılır. Ekran
  görüntüleri VERIFY'da alınır, SHIP'te değerlendirilir.
- **Accessibility:**
  - Arama kutusu, filtreler ve form alanlarının görünür etiketi vardır; roller etiketli onay
    kutularıyla seçilir; zorunlu alanlar belirtilir.
  - Alan hataları alanla ilişkilendirilir ve ekran okuyucuya duyurulur; başarı mesajı duyurulur.
  - Liste, form ve iletişim kutusu yalnızca klavyeyle kullanılabilir. İletişim kutusu açılınca odak
    kutuya geçer ve kutu içinde kalır, Esc kutuyu kapatır, kapanınca odak açan düğmeye döner.
  - Odak görünürdür; kontrast spec 0001'deki kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — rol atama kullanıcının izinlerini ve menüsünü
  belirler; oturum yenilemenin iptali (R-6); kendini kilitleme koruması (R-7).
- Roller ve rol → izin eşlemesi sabittir (spec 0002, R-10); bu spec yalnızca kullanıcıya rol atar.
- Departmanlar sabit 6 departmandır; departman yönetimi yoktur.
- Pasif kullanıcının bekleyen onay ya da atama işleri: onay ve atama henüz olmadığından bu spec'te
  etkisi yoktur; ilgili spec'ler pasif kullanıcıyı ele almalıdır.
- Out of scope:
  - Kullanıcı oluşturma ve ilk parola (spec 0006).
  - Kullanıcı silme.
  - Parola sıfırlama, değiştirme, e-posta daveti.
  - Rol ve izin tanımlama ekranı.
  - Denetim kaydı ekranı.
  - Liste için Excel çıktısı ve sıralama değiştirme.
- Split: proposed (0005 liste + düzenleme + pasifleştirme · 0006 kullanıcı oluşturma ve ilk parola);
  accepted — Okan Özkan, 2026-12-01. 0005 13 kriterle tek spec kalır — Okan Özkan, 2026-12-01,
  bütün kriterler tek kabiliyete (mevcut kullanıcıyı yönetmek) ait.

## Acceptance criteria
- [x] AC-1 — Admin dışındaki her demo rol (Requester, DepartmentManager, SoftwareStaff,
  SystemStaff, ItUnitManager) menüde Kullanıcı Yönetimi'ni görmez, adresi elle açınca yetkisiz
  ekranı görür. Liste, düzenleme, pasifleştirme ve etkinleştirme doğrudan isteklerinde girişsiz
  istek "giriş gerekli", yetkisiz istek "yetkiniz yok" yanıtı alır ve veride değişiklik olmaz.
- [x] AC-2 — Sistem Yöneticisi listede her kullanıcıyı R-2'deki sütunlarla, ad soyada göre Türkçe
  alfabe sırasıyla (ör. "Çağla" "Cem"den sonra, "Derya"dan önce) görür. 21 kullanıcılık listede
  ikinci sayfada 1 kullanıcı vardır; tam 20 kullanıcıda sonraki sayfa yoktur.
- [x] AC-3 — Arama ve filtreler R-3'e uyar: "İSMAİL" ve "ismail" aynı kullanıcıyı bulur; e-postanın
  bir parçası eşleşir; başında ve sonunda boşluk olan arama aynı sonucu verir; departman + rol +
  durum filtresi birlikte yalnızca hepsine uyanları gösterir; sonuç yoksa "Aramanıza uyan kullanıcı
  yok" ve **Filtreleri temizle** görünür, düğme tam listeye döner.
- [x] AC-4 — Ad soyad, departman ve roller değiştirilip kaydedilince "Kullanıcı güncellendi" mesajı
  görünür; düzenleme sayfası yeniden açıldığında ve listede yeni değerler görünür. E-posta alanı
  düzenlenemez; doğrudan istekte gönderilen farklı bir e-posta yok sayılır.
- [x] AC-5 — Doğrulama: ad soyad boş, yalnızca boşluk, 1 ve 101 karakter reddedilir; 2 ve 100
  karakter (Türkçe harfli 100 karakter dahil) kabul edilir. Hiç rol seçilmemesi, bilinmeyen rol ve
  bilinmeyen departman reddedilir; sunucu formu atlayan isteklerde de aynı kuralları uygular. Hata
  Türkçe olarak alanın yanında görünür, girilen değerler korunur, veride değişiklik olmaz.
- [x] AC-6 — Rolleri değiştirilen kullanıcının oturum yenilemesi değişiklikten sonra reddedilir;
  yeniden giriş yaptığında menüsü ve izinleri yeni rollerine göredir (ör. Requester'a
  ItUnitManager verilince "Tüm Talepler" görünür; geri alınınca görünmez). Yalnızca ad soyadı
  değişen kullanıcının oturum yenilemesi çalışmaya devam eder ve yenilemeden sonra üst barda yeni
  adı görünür.
- [x] AC-7 — Pasifleştirilen kullanıcı listede "Pasif" görünür; doğru parolayla girişte "Hesabınız
  kullanıma kapalı. Sistem Yöneticinize başvurun." mesajını alır ve oturum yenilemesi reddedilir;
  yanlış parolada ise aktif hesaptakiyle aynı "E-posta ya da parola hatalı." yanıtını alır;
  talepleri yerinde kalır. Yeniden etkinleştirilince doğru parolayla giriş yapar. Onay iletişim
  kutusunda **Vazgeç** hiçbir değişiklik yapmaz.
- [x] AC-8 — Kendini pasifleştirme, kendi Admin rolünü kaldırma ve tek aktif Admin'in
  pasifleştirilmesi ya da Admin rolünün kaldırılması Türkçe mesajla reddedilir ve veride değişiklik
  olmaz. İki aktif Admin aynı anda birbirini pasifleştirmeye çalıştığında en fazla biri başarılı
  olur; sonunda en az bir aktif Admin kalır.
- [x] AC-9 — Her başarılı düzenleme, pasifleştirme ve etkinleştirme tam bir denetim kaydı üretir:
  işlemi yapan, hedef, zaman ve yalnızca değişen alanların önceki/sonraki değeri. Reddedilen
  işlem ve değişiklik içermeyen kaydetme denetim kaydı üretmez; denetim kaydı yazılamazsa
  değişiklik de kaydedilmez. Hiçbir denetim kaydında parola, parola özeti ya da token yoktur.
- [x] AC-10 — Liste ve düzenleme sayfası yüklenirken yükleniyor bilgisi, yükleme başarısız olunca
  Türkçe hata ve yeniden dene gösterir. Var olmayan ya da biçime uymayan kullanıcı adresi
  "Kullanıcı bulunamadı" gösterir. Kaydetme ve onay sırasında düğmeler kullanılamaz, çift tıklama
  ikinci işlem yapmaz; sunucu hatasında form değerleri korunur.
- [x] AC-11 — Liste, filtreler, form ve onay iletişim kutusu yalnızca klavyeyle kullanılabilir.
  Her alanın görünür etiketi vardır, hatalar alanla ilişkilendirilip duyurulur. İletişim kutusu
  açılınca odak kutuya geçer, kutu içinde kalır, Esc ile kapanır ve odak açan düğmeye döner.
- [x] AC-12 — Aynı kullanıcının düzenleme sayfasını iki Sistem Yöneticisi açar; ilki kaydeder (ya
  da kullanıcıyı pasifleştirir), ikincinin kaydetmesi "Bu kullanıcı siz düzenlerken değiştirildi.
  Sayfayı yenileyip tekrar deneyin." mesajıyla reddedilir. Veri ilk kaydedenin değerlerinde kalır,
  ikincinin girdiği değerler formda korunur, ikinci işlem için denetim kaydı yazılmaz.
- [x] AC-13 — Development'ta bir demo kullanıcının rolü değiştirilip uygulama yeniden başlatılınca
  değişiklik korunur. Giriş ekranındaki demo listesi o kullanıcıyı güncel ad ve rolleriyle gösterir;
  pasifleştirilen demo kullanıcı listede görünmez.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 onay sonrası; plan sapmaları A-1…A-8 planda (A-7: `ConcurrencyStamp` varsayımı tutmadı, ayrı `admin_version`) |
| Fix rounds | 2 (fix-1 review round 1'in 6 bulgusu; fix-2 round 2'nin L-1 ve I-1'i, yalnızca test ve plan) |
| Review findings: real / noise / deferred | 10 / 3 / 3 (review round 1–2 ve VERIFY round 1; ertelenenler B-20…B-22) |
| Regressions introduced | 0 (bilinen); fix-1'in 409→403 davranış değişikliği round 2'de meşru bulundu |
| Bugs escaped to production | 0 (üretime çıkmadı). Not: PR #7 review'dan önce main'e merge edildi; M-1, M-2, L-1 ve L-2 bu PR merge edilene kadar main'de |
