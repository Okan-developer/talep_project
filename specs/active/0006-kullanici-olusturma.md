# Spec 0006 — Kullanıcı oluşturma ve ilk parola

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0006-plan.md`
- Self-critique: done

## Intent
Sistem Yöneticisi bugün yeni bir çalışanı sisteme ekleyemiyor; kullanıcılar yalnızca başlangıç
verisinden geliyor ve spec 0005 yalnızca var olan kullanıcıları yönetiyor. Bu spec ile Sistem
Yöneticisi Kullanıcı Yönetimi ekranından ad soyad, e-posta, departman ve rollerle yeni bir
kullanıcı oluşturur; sistem güçlü bir ilk parola üretir ve yöneticiye yalnızca bir kez gösterir.
Kullanıcı bu parolayla giriş yapar, ama parolasını değiştirmeden uygulamayı kullanamaz. Başarı:
yeni kullanıcı kod değişikliği ya da seed olmadan oluşur, ilk parolayla girer, parolasını değiştirir
ve rollerine uygun menüyü görür; ilk parolayı bilen yönetici o hesabı kalıcı olarak kullanamaz ve
oluşturma denetim kaydına yazılır. Bilinçli olarak yapılmayanlar: yöneticinin var olan kullanıcıya
parola sıfırlaması, e-posta daveti ve gönderimi, toplu içe aktarma, ilk parolanın süre sınırı,
kullanıcı silme.

## Requirements
- R-1 **Erişim (G2).** Kullanıcı oluşturma yalnızca Kullanıcı Yönetimi iznine sahip kullanıcılara
  (bugün yalnızca `Admin`; spec 0002, R-11) açıktır. Diğer roller **Yeni Kullanıcı** düğmesini
  görmez; oluşturma sayfasının adresini elle açarsa spec 0002'deki yetkisiz ekranı görür. Doğrudan
  isteklerde girişsiz istek "giriş gerekli", yetkisiz istek "yetkiniz yok" yanıtı alır ve kullanıcı
  oluşmaz.
- R-2 **Alanlar (G5).**
  - Ad soyad, departman ve roller spec 0005 R-4'teki kurallara uyar: ad soyad zorunlu, baştaki ve
    sondaki boşluklar kırpıldıktan sonra 2–100 karakter; departman tanımlı 6 departmandan biri; en
    az bir rol, tanımlı 6 rolden.
  - E-posta zorunludur; baştaki ve sondaki boşluklar kırpılır; geçerli bir e-posta biçimindedir
    (tek `@`, iki yanında boş olmayan kısım, alan adında en az bir nokta, boşluk yok); en fazla 254
    karakterdir. Alan adı kısıtı yoktur.
  - Sunucu bu kuralları formu atlayan isteklerde de uygular; hata Türkçe olarak alan bazında döner.
- R-3 **E-posta benzersizliği (G5).** E-posta büyük/küçük harf duyarsız olarak benzersizdir. Pasif
  kullanıcıların e-postaları da dolu sayılır (kullanıcı silinmez). Çakışmada kullanıcı oluşmaz ve
  e-posta alanında "Bu e-posta adresiyle bir kullanıcı zaten var." mesajı görünür. Aynı e-postayla
  aynı anda yapılan iki oluşturmadan yalnızca biri başarılı olur; diğeri aynı mesajı alır.
- R-4 **Oluşan kullanıcı.** Yeni kullanıcı **Aktif** durumda, girilen ad soyad, e-posta (kırpılmış,
  yazıldığı harflerle), departman ve rollerle oluşur ve hemen Kullanıcı Yönetimi listesinde görünür.
  Spec 0005'teki düzenleme, pasifleştirme ve etkinleştirme bu kullanıcıya da uygulanır.
  - Yeni kullanıcıya `Admin` dahil her rol verilebilir; parolasını değiştirene kadar hiçbir yönetim
    işlemi yapamaz (R-6) (S-4).
  - Girişte e-posta, bugünkü gibi büyük/küçük harf duyarsızdır: `Yeni.Kisi@demo.local` ile
    oluşturulan kullanıcı `yeni.kisi@demo.local` ile de girer (S-5).
- R-5 **İlk parola (G3).** Sistem her yeni kullanıcı için rastgele bir ilk parola üretir:
  - 16 karakterdir; büyük harf, küçük harf ve rakamlardan oluşur; birbirine karıştırılabilecek
    karakterleri (`0`, `O`, `1`, `l`, `I`) içermez. Böylece spec 0007'deki parola kurallarına uyar.
  - Yöneticiye yalnızca oluşturmanın sonuç ekranında, bir kez gösterilir. Bu ekrandan çıkıldıktan
    sonra hiçbir ekranda ve hiçbir yanıtta yeniden görülemez; sistem parolanın kendisini saklamaz.
  - Kullanıcıya iletimi kurum içi yolla, yöneticinin sorumluluğundadır.
- R-6 **İlk girişte zorunlu parola değişikliği (G4).** İlk parolasıyla giriş yapan kullanıcı
  doğrudan **Parolanızı değiştirin** ekranına gelir.
  - Parolasını değiştirene kadar uygulamanın başka bir sayfasını açamaz; başka bir adresi elle
    açarsa yine bu ekrana döner. Doğrudan isteklerde de parola değiştirme, oturum yenileme ve çıkış
    dışındaki her istek "Devam etmek için parolanızı değiştirmeniz gerekiyor." yanıtıyla reddedilir
    ve hiçbir değişiklik yapılmaz.
  - Değiştirme spec 0007'nin kurallarıyla yapılır: mevcut parola (ilk parola), yeni parola ve
    tekrarı; yeni parola 10–128 karakter, yalnızca boşluk olamaz, mevcut paroladan farklıdır;
    yanlış mevcut parola giriş kilidi sayacına eklenir (spec 0007, R-5); başarılı değişiklik
    denetim kaydına yazılır (spec 0007, R-6).
  - Başarılı değişiklikten sonra kullanıcı ana sayfaya gider ve rollerine uygun menüyü görür; ilk
    parola artık kabul edilmez. Sonraki girişlerde bu ekran çıkmaz.
  - Kullanıcı bu ekrandan **Çıkış yap** ile çıkabilir; bir sonraki girişinde ekran yeniden gelir.
  - İlk parolanın süresi dolmaz.
  - Parolasını henüz değiştirmemiş kullanıcı pasifleştirilirse pasif kuralı önce gelir: ilk
    parolayla da giremez ve spec 0005 R-5'teki "Hesabınız kullanıma kapalı. Sistem Yöneticinize
    başvurun." mesajını alır. Yeniden etkinleştirilince girişte bu ekran yine gelir (S-3).
- R-7 **Denetim kaydı (G6).** Her başarılı oluşturma tek bir denetim kaydı (`AuditLog`) üretir:
  işlemi yapan, oluşan kullanıcı, işlem zamanı ve ad soyad, e-posta, departman ve rollerin
  değerleri. Kayıt işlemle aynı transaction'da yazılır (BR-14); kayıt yazılamazsa kullanıcı da
  oluşmaz. Reddedilen oluşturma denetim kaydı üretmez.
- R-8 **Sırların korunması (G6).** İlk parola yalnızca oluşturma yanıtında yer alır. Parola, parola
  özeti ya da token hiçbir denetim kaydında, log satırında ve başka hiçbir yanıtta bulunmaz.
- R-9 **Demo kullanıcı listesi (yalnızca Development) (S-2).** Giriş ekranındaki demo kullanıcı
  listesi yalnızca başlangıç verisindeki demo kullanıcıları gösterir; bu spec ile oluşturulan
  kullanıcılar listede yer almaz.

## User experience
- **Flow:**
  1. Sistem Yöneticisi Kullanıcı Yönetimi listesinde **Yeni Kullanıcı**'ya basar; boş oluşturma
     formu açılır (ad soyad, e-posta, departman, roller).
  2. Alanları doldurup **Oluştur**'a basar.
  3. Sonuç ekranı görünür: "Kullanıcı oluşturuldu" başlığı, kullanıcının adı ve e-postası, ilk
     parola, **Kopyala** düğmesi ve "Bu parola bir daha gösterilmeyecek. Kullanıcıya iletmeden
     sayfadan ayrılmayın." uyarısı.
  4. **Kullanıcıya git** ile spec 0005'in düzenleme sayfasına ya da **Listeye dön** ile listeye
     geçer.
  5. Yeni kullanıcı ilk parolayla girer, **Parolanızı değiştirin** ekranını görür ("Hesabınız için
     verilen ilk parolayı değiştirmeniz gerekiyor." açıklaması, üç alan, **Parolayı değiştir** ve
     **Çıkış yap**), parolasını değiştirir ve ana sayfaya gider.
- **States:**
  - Oluşturma formu: form · alan hatası (Türkçe, alanın yanında, değerler korunur) · e-posta
    çakışması (R-3 mesajı, değerler korunur) · kaydediliyor (düğme kullanılamaz, çift tıklama tek
    kullanıcı oluşturur) · sunucu ya da ağ hatası (genel Türkçe mesaj, değerler korunur).
  - Sonuç ekranı: parola gösteriliyor · kopyalandı ("Parola kopyalandı" bildirimi) · kopyalama
    başarısız ("Parola kopyalanamadı, elle seçip kopyalayın"; parola görünür kalır).
  - Parolanızı değiştirin ekranı: form · alan hatası · "Mevcut parola hatalı." · kilit mesajı ·
    kaydediliyor · sunucu ya da ağ hatası · başarı (ana sayfaya geçiş). Alan temizleme ve odak
    kuralları spec 0007 R-5a ile aynıdır.
  - Yetkisiz: spec 0002'deki yetkisiz ekranı.
- **Design reference:** none — the flow above is the design. Mevcut kabuk ve ortak bileşenler
  (spec 0005 kullanıcı formu, spec 0007 parola formu) kullanılır. Ekran görüntüleri VERIFY'da
  alınır, SHIP'te değerlendirilir.
- **Accessibility:**
  - Form alanlarının görünür etiketi vardır; zorunlu alanlar belirtilir; roller etiketli onay
    kutularıyla seçilir.
  - Alan hataları alanla ilişkilendirilir ve ekran okuyucuya duyurulur.
  - Sonuç ekranı açılınca odak "Kullanıcı oluşturuldu" başlığına gider; ilk parola etiketli ve
    seçilebilir metindir; **Kopyala** klavyeyle kullanılır; "Parola kopyalandı" duyurulur.
  - Parolanızı değiştirin ekranı açılınca odak ilk alana gider; ekran yalnızca klavyeyle
    kullanılabilir.
  - Odak görünürdür; kontrast spec 0001'deki kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — yeni kimlik bilgisi ve rol ataması (R-1, R-5);
  ilk girişte zorunlu parola değişikliğinin bütün istekleri sınırlaması (R-6).
- Numara: spec kuralı en yüksek numara + 1'i (0008) verir; 0006, 0005'in bölünmesiyle bu iş için
  ayrıldı ve değiştirilemez 0005'te "spec 0006" olarak geçiyor; atıflar doğru kalsın diye bu spec
  0006'dır (G1) — Okan Özkan, 2026-12-03.
- Roller, departmanlar ve rol → izin eşlemesi sabittir (spec 0002, R-10; spec 0005).
- Parola kuralları spec 0007'dekilerdir; bu spec yeni bir parola kuralı getirmez.
- Out of scope:
  - Yöneticinin var olan bir kullanıcıya parola sıfırlaması ya da yeni ilk parola vermesi (sıradaki
    spec olarak önerildi).
  - E-posta daveti ve e-posta gönderimi.
  - Toplu kullanıcı içe aktarma.
  - İlk parolanın süre sınırı.
  - Kullanıcı silme; rol ve izin tanımlama.
- Kabul edilen risk (S-1): yönetici sonuç ekranından ilk parolayı not almadan ayrılırsa kullanıcı
  giriş yapamaz ve parola sıfırlama spec'i gelene kadar hesap kullanılamaz; sonuç ekranındaki uyarı
  bu riski bildirir — Okan Özkan, 2026-12-03.
- Split: proposed (oluşturma · ilk girişte zorunlu parola değişikliği; 12 kriter); kept as one —
  Okan Özkan, 2026-12-03, zorunlu değişiklik olmadan ilk parola güvenli kullanılamaz (G4), bölmek
  0006'yı açıkla ship etmek olur (S-6).

## Acceptance criteria
- [ ] AC-1 — Admin dışındaki her demo rol (Requester, DepartmentManager, SoftwareStaff, SystemStaff,
  ItUnitManager) listede **Yeni Kullanıcı**'yı görmez; oluşturma sayfasının adresini elle açınca
  yetkisiz ekranı görür. Oluşturma doğrudan isteğinde girişsiz istek "giriş gerekli", yetkisiz istek
  "yetkiniz yok" yanıtı alır ve kullanıcı oluşmaz.
- [ ] AC-2 — Sistem Yöneticisi geçerli alanlarla kullanıcı oluşturunca sonuç ekranında "Kullanıcı
  oluşturuldu", ad, e-posta, ilk parola, **Kopyala** ve uyarı görünür; kullanıcı listede Aktif
  olarak, girilen ad, e-posta, departman ve rollerle yer alır; spec 0005 düzenleme sayfası onu
  açar.
- [ ] AC-3 — İlk parola 16 karakterdir, yalnızca büyük/küçük harf ve rakam içerir, `0 O 1 l I`
  karakterlerini içermez; iki ayrı oluşturma farklı parola üretir. Sonuç ekranından çıkıldıktan
  sonra parola liste, düzenleme sayfası ve başka hiçbir yanıtta yer almaz.
- [ ] AC-4 — Doğrulama: ad soyad boş, yalnızca boşluk, 1 ve 101 karakter reddedilir, 2 ve 100
  karakter (Türkçe harfli dahil) kabul edilir; e-posta boş, `@` içermeyen, alan adında nokta
  olmayan, boşluk içeren ve 255 karakterlik değer reddedilir, 254 karakter kabul edilir; hiç rol
  seçilmemesi, bilinmeyen rol ve bilinmeyen departman reddedilir. Sunucu formu atlayan isteklerde
  de aynı kuralları uygular. Hata Türkçe olarak alanın yanında görünür, değerler korunur, kullanıcı
  oluşmaz.
- [ ] AC-5 — Var olan bir e-posta farklı harf büyüklüğüyle (ör. `AHMET@demo.local`), başında ve
  sonunda boşlukla ya da pasif bir kullanıcının e-postası olarak girilince "Bu e-posta adresiyle bir
  kullanıcı zaten var." mesajı görünür ve kullanıcı oluşmaz. Aynı e-postayla aynı anda gönderilen
  iki oluşturmadan tam olarak biri kullanıcı oluşturur.
- [ ] AC-6 — Yeni kullanıcı ilk parolayla girince **Parolanızı değiştirin** ekranını görür; başka
  bir adresi elle açınca bu ekrana döner. Parola değiştirme, oturum yenileme ve çıkış dışındaki
  doğrudan istekler (ör. Taleplerim, talep oluşturma, profil) "Devam etmek için parolanızı
  değiştirmeniz gerekiyor." yanıtı alır ve veride değişiklik olmaz. **Çıkış yap** oturumu kapatır;
  yeniden girişte ekran yine gelir.
- [ ] AC-7 — Parolanızı değiştirin ekranında geçerli yeni parolayla değiştirme kullanıcıyı ana
  sayfaya götürür ve menüsü rollerine göredir; ilk parolayla giriş artık reddedilir, yeni parola
  kabul edilir; sonraki girişte ekran çıkmaz ve diğer sayfalar açılır. `Yeni.Kisi@demo.local` ile
  oluşturulan kullanıcı `yeni.kisi@demo.local` ile de girer. Spec 0007'nin kuralları
  geçerlidir: ilk parolayla aynı yeni parola, 9 karakter ve tekrarı uyuşmayan parola reddedilir;
  yanlış mevcut parola "Mevcut parola hatalı." alır ve kilit sayacına eklenir.
- [ ] AC-8 — Her başarılı oluşturma tek bir denetim kaydı üretir (işlemi yapan, oluşan kullanıcı,
  zaman, ad, e-posta, departman, roller); reddedilen oluşturma kayıt üretmez; kayıt yazılamazsa
  kullanıcı oluşmaz. İlk parola, parola özeti ya da token hiçbir denetim kaydında, log satırında ve
  oluşturma yanıtı dışındaki hiçbir yanıtta yer almaz.
- [ ] AC-9 — Oluşturma formunda kaydediliyor durumunda düğme kullanılamaz ve çift tıklama tek
  kullanıcı oluşturur; sunucu ya da ağ hatasında genel Türkçe mesaj görünür ve girilen değerler
  korunur. Parolanızı değiştirin ekranı yükleniyor, hata ve kilit durumlarında spec 0007 R-5a'ya
  uyar.
- [ ] AC-10 — **Kopyala** ilk parolayı panoya koyar ve "Parola kopyalandı" duyurulur; pano
  kullanılamazsa "Parola kopyalanamadı, elle seçip kopyalayın" görünür ve parola görünür kalır.
- [ ] AC-11 — Oluşturma formu, sonuç ekranı ve Parolanızı değiştirin ekranı yalnızca klavyeyle
  kullanılabilir: her alanın görünür etiketi vardır, alan hataları alanla ilişkilendirilir ve
  duyurulur, sonuç ekranında odak başlığa, Parolanızı değiştirin ekranında ilk alana gider.
- [ ] AC-12 — Sınır durumları: parolasını değiştirmemiş kullanıcı pasifleştirilince ilk parolayla
  girişte "Hesabınız kullanıma kapalı. Sistem Yöneticinize başvurun." alır, yeniden
  etkinleştirilince Parolanızı değiştirin ekranı yine gelir; Admin rolüyle oluşturulan kullanıcı
  parolasını değiştirmeden Kullanıcı Yönetimi isteklerinde de AC-6'daki yanıtı alır ve veride
  değişiklik olmaz; yeni kullanıcı giriş ekranındaki demo kullanıcı listesinde (Development)
  görünmez.

## Definition of Done
- [ ] Every acceptance criterion mapped to proof (test or reproducible observation)
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Docs / ADRs updated if behavior or architecture changed
- [ ] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | |
| Fix rounds | |
| Review findings: real / noise / deferred | |
| Regressions introduced | |
| Bugs escaped to production | |
