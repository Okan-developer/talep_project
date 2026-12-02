# Spec 0007 — Profil sayfası ve parola değiştirme

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0007-plan.md`
- Self-critique: done

## Intent
Kurumdaki her çalışan kendi hesap bilgilerini (ad soyad, e-posta, departman, roller) tek bir yerden
görmek ve parolasını kendisi değiştirmek istiyor. Bugün menünün sonundaki "Ayarlar" öğesi yalnızca
Sistem Yöneticisine görünüyor ve arkasında ekran yok; bu öğenin yerini herkese açık bir "Profil"
sayfası alır. Başarı: herhangi bir demo kullanıcı Profil'i açar, bilgilerini görür, parolasını
değiştirir ve yeni parolayla giriş yapar; diğer cihazlardaki oturumları kapanır. Bilerek
yapılmayanlar: ad, e-posta, departman ve rol düzenleme (Kullanıcı Yönetimi'nin işi — spec 0005),
parola sıfırlama ("unuttum"), bildirim tercihleri ve Sistem Ayarları (SLA) ekranı.

Netleştirme kararları (S1–S7, 2026-12-01, Okan Özkan, önerilerin tamamı kabul):
- S1: menüdeki "Ayarlar" kalkar, aynı yerde herkese açık "Profil" gelir. Admin'in sistem
  parametreleri ileride ayrı bir spec'te "Sistem Ayarları" adıyla gelir; dokümanlardaki "Ayarlar"
  atıfları "Sistem Ayarları" olur.
- S2: kapsam = hesap bilgilerinin salt okunur gösterimi + parola değiştirme.
- S3: mevcut parola zorunlu; yeni parola 10–128 karakter, karmaşıklık kuralı yok, mevcut paroladan
  farklı, tekrar alanıyla eşleşir.
- S4: yanlış mevcut parola "Mevcut parola hatalı." alır ve giriş kilit sayacına (spec 0002, R-4) sayılır.
- S5: başarıda diğer tüm oturumlar sona erer, bu cihazdaki oturum sürer; denetim kaydı yazılır.
- S6: giriş noktaları: menüde "Profil" ve üst bardaki kullanıcı adı.
- S7: demo kullanıcılar için istisna yok.

Öz-eleştiri G1–G7 işlendi (2026-12-01, Okan Özkan, önerilerin tamamı kabul): bilgilerin güncel
kayıttan gösterilmesi, karakter sayımı ve boşluk, kilidin açık oturumu etkilememesi, hatalı
denemelerin denetim kaydına yazılmaması, hata sonrası alanların temizlenmesi, parola içeriği
kuralı olmaması, eski Ayarlar adresinin Admin için de "bulunamadı" olması.

## Requirements
- R-1 **Menü.** "Ayarlar" menü öğesi hiçbir rolde görünmez. Menünün en sonunda, tüm girişli
  kullanıcılara görünen "Profil" öğesi yer alır ve Profil sayfasını açar. Eski Ayarlar adresi artık
  bir sayfa değildir ve Admin dahil herkese "Sayfa bulunamadı" ekranını gösterir (G7).
- R-2 **Üst bar.** Üst bardaki kullanıcı adı Profil sayfasına giden bir bağlantıdır.
- R-3 **Hesap bilgileri.** Profil sayfası giriş yapan kullanıcının ad soyadını, e-postasını,
  departmanını ve rollerini (Türkçe adlarıyla, `docs/domain.md` Roller) salt okunur gösterir.
  Sayfada bu bilgileri değiştiren bir kontrol yoktur. Kullanıcı yalnızca kendi bilgilerini görür.
  Bilgiler sayfa her açıldığında kullanıcının güncel kaydından gelir; oturum sırasında başka biri
  (ör. Sistem Yöneticisi, spec 0005) bir bilgiyi değiştirdiyse Profil yeni değeri gösterir. Üst
  bardaki ad bir sonraki girişe kadar eski kalabilir (G1).
- R-4 **Parola değiştirme.** Kullanıcı Profil sayfasında mevcut parolasını, yeni parolasını ve yeni
  parolanın tekrarını girerek parolasını değiştirir.
  - Üç alan da zorunludur.
  - Yeni parola en az 10, en fazla 128 karakterdir; harf, rakam ya da sembol zorunluluğu yoktur.
    Karakter, görünen karakter olarak sayılır (Türkçe harfler birer karakterdir). Parola kırpılmaz;
    boşluk geçerli bir karakterdir, ama yalnızca boşluktan oluşan yeni parola reddedilir (G2).
  - Parolanın e-posta ya da ad soyadla aynı olmasını engelleyen ek bir kural yoktur (G6).
  - Yeni parola mevcut parolayla aynı olamaz.
  - Yeni parola ile tekrarı aynı olmalıdır.
  - Sunucu, formu atlayan isteklere de aynı kuralları uygular. Kural ihlalinde parola değişmez.
- R-5 **Yanlış mevcut parola.** Mevcut parola yanlışsa parola değişmez ve kullanıcı "Mevcut parola
  hatalı." mesajını görür. Bu deneme, spec 0002 R-4'teki başarısız giriş sayacına eklenir: üst üste
  5 başarısız denemeden (giriş ya da parola değiştirme, karışık) sonra hesap 15 dakika kilitlenir.
  Kilit süresince parola değiştirme doğru mevcut parolayla da kabul edilmez ve "Hesap geçici olarak
  kilitlendi. <N> dakika sonra tekrar deneyin." mesajı görünür. Başarılı bir parola değiştirme
  sayacı sıfırlar. Kilit, kullanıcının açık oturumlarını sonlandırmaz; yalnızca parola değiştirme
  ve yeni girişler kilitlenir (G3). Başarısız denemeler denetim kaydına yazılmaz (G4).
- R-5a **Hata sonrası alanlar (G5).** "Mevcut parola hatalı" ve kilit durumunda yalnızca mevcut
  parola alanı temizlenir ve odak o alana gider; doğrulama, sunucu ya da ağ hatasında girilen
  değerler korunur.
- R-6 **Başarılı değişiklik.** Parola değiştiğinde:
  - "Parolanız değiştirildi." mesajı görünür ve formun alanları temizlenir.
  - Eski parola artık giriş için kabul edilmez; yeni parola kabul edilir.
  - Kullanıcının diğer tüm cihaz ve sekme oturumları sona erer (yenilemeleri reddedilir; en geç
    erişim süresinin sonunda giriş ekranına dönerler). Değişikliğin yapıldığı oturum sürer.
  - Değişiklik denetim kaydına (`AuditLog`) yazılır: işlemi yapan kullanıcı, işlem türü ve zaman.
    Kayıt işlemle aynı transaction'da yazılır (BR-14); kayıt yazılamazsa parola da değişmez.
    Parola, parola özeti ya da token hiçbir kayıtta yer almaz.

## User experience
- **Flow:**
  1. Kullanıcı menüden **Profil**'e ya da üst bardaki adına tıklar; Profil sayfası açılır.
  2. Sayfanın üstünde "Hesap bilgileri" bölümü ad soyad, e-posta, departman ve rolleri gösterir.
  3. Altındaki "Parola değiştir" bölümünde **Mevcut parola**, **Yeni parola**, **Yeni parola
     (tekrar)** alanlarını doldurur ve **Parolayı değiştir**'e basar.
  4. "Parolanız değiştirildi." mesajı görünür; alanlar temizlenir; kullanıcı sayfada kalır.
- **States:**
  - Hesap bilgileri: yükleniyor · hata (Türkçe mesaj ve yeniden dene) · bilgiler.
  - Parola formu: boş · eksik/geçersiz alan (Türkçe mesaj alanın altında, istek gönderilmez) ·
    gönderiliyor (düğme kullanılamaz, çift gönderim olmaz) · mevcut parola hatalı · hesap kilitli ·
    sunucu ya da ağ hatası (genel Türkçe mesaj, form tekrar gönderilebilir) · başarı.
- **Design reference:** none — the flow above is the design. Mevcut kabuk, kart ve form desenleri
  (Yeni Talep formu, giriş formu) kullanılır.
- **Accessibility:** Her alanın görünür Türkçe etiketi vardır; form yalnızca klavyeyle doldurulup
  Enter ile gönderilebilir. Hatalar ilgili alana bağlanır ve ekran okuyucuya duyurulur; başarı
  mesajı duyurulur. Parola alanları tarayıcının parola yöneticisiyle uyumludur (mevcut ve yeni
  parola olarak tanınır). Odak görünürdür; kontrast spec 0001'deki kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — kimlik doğrulama bilgisi (parola) değişikliği,
  oturum sonlandırma, giriş kilit sayacı. `docs/security.md` AuthN kuralları bağlayıcıdır. Bu yüzden
  lite tek geçişli review/verify uygulanmaz.
- Dokümanlar: `docs/domain.md` (SLA sözlük satırı, BR-16), `docs/architecture.md` (Settings
  modülü satırı) ve `docs/security.md` (dosya limiti) içindeki "Ayarlar" atıfları "Sistem
  Ayarları" olur. Sistem ayarları izni ve rolü (spec 0002, R-11: Admin) değişmez; yalnızca menü
  öğesi bu spec'te kaldırılır.
- Bağımlılık: denetim kaydı (`AuditLog`) spec 0004 ile gelir; bu spec 0004 ship edildikten sonra
  inşa edilir. Spec 0005 (kullanıcı yönetimi) ile çakışma yok: orada parola işlemleri kapsam
  dışıdır, burada ad/departman/rol düzenleme kapsam dışıdır.
- Numara: 0005 ve 0006 başka bir çalışmada kullanıldığı için bu spec 0007'dir.
- Out of scope:
  - Ad soyad, e-posta, departman ve rol düzenleme (spec 0005).
  - Parola sıfırlama / "parolamı unuttum", e-posta ile bildirim.
  - Parola geçmişi (son N parolayı yasaklama), parola süresi dolması, sızmış parola listesi kontrolü,
    parolanın e-posta ya da adla benzerlik kontrolü.
  - Başarısız parola değiştirme denemelerinin güvenlik/denetim kaydı.
  - Aktif oturum listesi, tek tek oturum kapatma, "tüm cihazlardan çıkış" düğmesi.
  - Tema ve bildirim tercihleri, profil fotoğrafı.
  - Sistem Ayarları (SLA, dosya limitleri) ekranı.

## Acceptance criteria
- [x] AC-1 — Her demo rol (Requester, DepartmentManager, SoftwareStaff, SystemStaff,
  ItUnitManager, Admin) menünün en sonunda "Profil"i görür; hiçbir rolde "Ayarlar" görünmez.
  "Profil"e tıklamak Profil sayfasını açar; eski Ayarlar adresi Admin dahil her rolde "Sayfa
  bulunamadı" gösterir.
- [x] AC-2 — Üst bardaki kullanıcı adı, fareyle ve klavyeyle (Tab + Enter) Profil sayfasını açan
  bir bağlantıdır.
- [x] AC-3 — `talep.sahibi@demo.local` ile girişte Profil; "Talep Sahibi", `talep.sahibi@demo.local`,
  "Muhasebe" ve "Standart Kullanıcı (Talep Sahibi)" gösterir; bu bilgileri değiştiren bir kontrol
  yoktur. Hesap bilgisi isteği girişsiz yapılırsa "giriş gerekli" yanıtı alır; yanıt yalnızca giriş
  yapan kullanıcının bilgisini içerir. Oturum açıkken kullanıcının adı kayıtta değiştirilirse
  Profil yeniden açıldığında yeni adı gösterir.
- [x] AC-4 — Doğru mevcut parola ve geçerli yeni parolayla değiştirme "Parolanız değiştirildi."
  gösterir ve alanları temizler. Çıkış yapıp eski parolayla giriş "E-posta ya da parola hatalı."
  alır; yeni parolayla giriş başarılı olur.
- [x] AC-5 — Doğrulama: boş alan; 9 karakterlik ve 129 karakterlik yeni parola; mevcut parolayla
  aynı yeni parola; tekrarı eşleşmeyen yeni parola; yalnızca boşluktan oluşan 10 karakterlik yeni
  parola reddedilir. 10 ve 128 karakterlik yeni parola (Türkçe harfli ve içinde boşluk olan dahil)
  kabul edilir; baştaki/sondaki boşluk kırpılmadan saklanır (kırpılmış hali girişte kabul edilmez). Hata Türkçe olarak alanın altında görünür. Sunucu formu
  atlayan doğrudan isteklerde de aynı kuralları uygular; reddedilen her durumda parola değişmez.
- [x] AC-6 — Yanlış mevcut parola "Mevcut parola hatalı." alır ve parola değişmez. Üst üste 5
  başarısız deneme (parola değiştirme ve giriş denemeleri karışık sayılır) hesabı 15 dakika
  kilitler: kilit süresince parola değiştirme doğru mevcut parolayla da kilit mesajını alır, giriş
  de kilitlidir; açık oturum ise sürer (yenilemesi çalışır). Başarılı bir parola değiştirme sayacı
  sıfırlar. Başarısız denemeler denetim kaydı üretmez. Yanlış mevcut parola ve kilit durumunda
  yalnızca mevcut parola alanı temizlenir ve odak oraya gider; doğrulama, sunucu ve ağ hatasında
  girilen değerler korunur.
- [x] AC-7 — Aynı kullanıcı A ve B oturumlarında açıkken A'da parola değiştirilince B'nin oturum
  yenilemesi reddedilir ve B giriş ekranına döner; A'nın oturum yenilemesi çalışmaya devam eder.
- [x] AC-8 — Başarılı her parola değiştirme tek bir denetim kaydı üretir (işlemi yapan, işlem türü,
  zaman). Reddedilen değiştirme denetim kaydı üretmez; denetim kaydı yazılamazsa parola değişmez.
  Hiçbir denetim kaydında, log satırında ya da yanıtta parola, parola özeti ya da token yoktur.
- [x] AC-9 — Hesap bilgileri yüklenirken yükleniyor bilgisi, yükleme başarısız olunca Türkçe hata ve
  yeniden dene görünür. Gönderim sırasında düğme kullanılamaz ve çift tıklama ikinci istek
  göndermez. Sunucu ya da ağ hatasında genel Türkçe mesaj görünür ve form tekrar gönderilebilir.
- [x] AC-10 — Profil sayfası yalnızca klavyeyle kullanılabilir: her alanın görünür etiketi vardır,
  Enter formu gönderir, hatalar alana bağlanıp duyurulur, başarı mesajı duyurulur; parola alanları
  mevcut ve yeni parola olarak işaretlidir; odak görünürdür.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 onay sonrası (G1–G7 onaydan önce işlendi; plan sapmaları A-1…A-5 planda) |
| Fix rounds | 5 (fix-1 review round 1'den; fix-2 fix-1'in getirdiği F2-1'den; fix-3 yalnızca belge; fix-4 VERIFY round 1'den, R-06 → A-4; fix-5 review round 4'ten, R-06 → A-5) |
| Review findings: real / noise / deferred | 11 / 5 / 6 (review round 1–5 ve VERIFY round 1–2; ertelenenler B-15…B-19) |
| Regressions introduced | Merge edilen kodda 0 (bilinen); branch içinde fix-1 bir güvenlik açığı getirdi (F2-1: çalınıp yenilenmiş çerezin ailesi açık kalıyordu), review round 2'de yakalandı ve fix-2'de kapandı |
| Bugs escaped to production | 0 (henüz üretime çıkmadı) |
