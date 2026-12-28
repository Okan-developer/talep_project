# Security

Her plan ve review'da uyulması zorunlu temel kurallar.

## Secrets
- Secrets never enter the repo, specs, prompts, or chat. `.env` is gitignored; provide `.env.example`.
- Agents never print secret values, even when debugging.
- Backend sırları (DB bağlantı dizesi, JWT imzalama anahtarı) geliştirmede `dotnet user-secrets` ya
  da ortam değişkeniyle verilir; `appsettings*.json` içinde gerçek sır bulunmaz.
- Demo kullanıcı parolaları yalnızca seed'de, yalnızca `Development` ortamında kullanılır.
- JWT imzalama anahtarı Development'ta verilmezse süreç başına rastgele bir anahtar üretilir;
  Development dışında anahtar (en az 32 bayt) yoksa uygulama başlamaz (spec 0002).

## Input & output
- Tüm API girdileri sunucuda doğrulanır (FluentValidation ya da DataAnnotations; frontend'deki Zod
  doğrulaması yalnızca kullanıcı deneyimi içindir).
- HTML render edilmez: yorumlar, açıklamalar ve notlar düz metindir; React varsayılan kaçışıyla
  gösterilir, `dangerouslySetInnerHTML` yasaktır.
- Tüm sorgular EF Core üzerinden parametrelidir; ham SQL yalnızca parametreli ve review'da
  gerekçeli olabilir.
- Hata yanıtları ProblemDetails'tir; iç detay sızmaz (`docs/conventions.md`, Error handling).
- **Dosya yükleme:** izinli uzantılar `pdf, docx, xlsx, png, jpg, txt, zip`; uzantı ile içerik
  imzası (magic byte) birlikte doğrulanır; dosya başına en fazla 10 MB, talep başına en fazla 10
  dosya (Sistem Ayarları'ndan değiştirilebilir). Dosyalar web kökü dışında, rastgele adla saklanır.
  Orijinal ad yalnızca meta veri olarak tutulur. İndirme yalnızca yetki kontrolü yapan endpoint'ten,
  `Content-Disposition: attachment` ve `X-Content-Type-Options: nosniff` ile yapılır.

## AuthN / AuthZ
- **Kimlik doğrulama:** ASP.NET Core Identity ile yerel kullanıcılar; **JWT Bearer**.
  - Erişim token'ı kısa ömürlüdür (15 dk) ve frontend'de **yalnızca bellekte** tutulur;
    localStorage ve sessionStorage'a yazılmaz.
  - Refresh token `httpOnly` + `Secure` + `SameSite=Strict` cookie'de taşınır ve her kullanımda
    döndürülür (rotation). Yeniden kullanılan eski bir refresh token, o token ailesinin tamamını
    iptal eder. Refresh token'lar DB'de hash'li saklanır; çıkış yapınca iptal edilir.
  - **Saklama (spec 0027):** bitişi (giriş + 7 gün) üzerinden 7 günden fazla geçmiş oturumların refresh token
    satırları günlük bir arka plan göreviyle silinir; bitmemiş oturumların iptal edilmiş ve döndürülmüş satırları
    yeniden kullanım tespiti için kalır. Görev yalnızca silinen satır sayısını log'a yazar.
  - Giriş endpoint'inde hız sınırı ve hesap kilitleme uygulanır.
  - **Parola politikası (spec 0007):** en az 10, en fazla 128 karakter (görünen karakter; kırpılmaz,
    yalnızca boşluk olamaz); harf/rakam/sembol zorunluluğu yoktur. Kullanıcı kendi parolasını
    Profil'den değiştirir: mevcut parola zorunludur ve yanlış denemeler girişle aynı kilit sayacına
    sayılır. Başarılı değişiklik kullanıcının diğer tüm oturumlarını (refresh token ailelerini)
    iptal eder, değişikliği yapan oturum sürer (istekteki çerez etkinse ya da son 30 sn içinde döndürüldüyse,
    ör. başka sekme; daha eski döndürülmüş bir çerez yeniden kullanım sayılır ve bu oturum da
    kapanır). Kabul edilmiş risk: çalınan çerezi değişiklikten en fazla 30 sn önce döndüren biri,
    kullanıcının tarayıcısı eski çerezi bir sonraki yenilemede sunana (yeniden kullanım → aile
    kapanır) kadar oturumda kalabilir. Değişiklik denetim kaydına parola/özet/token
    içermeden yazılır.
  - **İlk parola ve zorunlu değişiklik (spec 0006):** yöneticinin oluşturduğu kullanıcının ilk
    parolası `RandomNumberGenerator` ile üretilir ve yalnızca `POST /api/admin/users`'ın 201
    yanıtında, `Cache-Control: no-store` ile döner; frontend onu yalnızca sonuç ekranının
    bileşen state'inde tutar (sorgu önbelleğine ve depolamaya yazılmaz). Parola, özet ya da token
    denetim kaydına ve log'a girmez. Parolasını değiştirmesi gereken kullanıcının erişim token'ı
    `pwd_change` claim'ini taşır; `PasswordChangeGate` middleware'i (yetkilendirmeden sonra) kimlik
    isteyen ve `AllowPendingPasswordChange` taşımayan her uç noktayı 403 `password_change_required`
    ile reddeder — yalnızca parola değiştirme açıktır; anonim uç noktalar (giriş, yenileme, çıkış)
    etkilenmez. Claim yalnızca kısıtlar; başarılı değişiklik bayrağı aynı transaction'da kapatır ve
    yenilenen token claim'siz gelir.
  - Geliştirmede Vite proxy ile aynı origin kullanılır; üretimde CORS yalnızca tanımlı origin'e
    açıktır.
  - "Demo kullanıcı seç" yalnızca `Development` ortamında vardır.
  - SSO/AD v1 kapsamı dışındadır.
- **Yetkilendirme (hassas alan):**
  - Varsayılan ret: fallback policy her endpoint için kimlik doğrulama ister; anonim endpoint'ler
    (giriş, token yenileme) açıkça işaretlenir.
  - İzin bazlı policy'ler kullanılır (ör. `requests.approve`, `requests.assign`, `admin.users`).
    Rol → izin eşlemesi Kimlik modülündedir; endpoint'ler rol adı değil izin ister.
  - Kayıt bazlı erişim (BR-17), tüm sorgulara sunucuda tek bir görünürlük filtresiyle uygulanır.
    Talep Sahibi kendi taleplerini; Onaycı onayına gelen ve onayladığı talepleri; BT personeli
    biriminin kendisine atanmış taleplerini ve biriminin "Birime İletildi", atanmamış taleplerini
    (spec 0018); BT Birim Yöneticisi biriminin tüm taleplerini; Admin
    her şeyi görür. Liste, detay, dashboard, rapor ve Excel çıktısı aynı filtreden geçer.
    Bugünkü durum (spec 0010, spec 0018): filtre (`RequestVisibility`) dört kural uygular. Talep Sahibi
    kendi taleplerini görür. BT Birim Yöneticisi, yönettiği birimin bütün taleplerini her durumda görür.
    BT personeli, şu an kendisine atanmış ve hâlâ personeli olduğu birimin talebini görür; yeniden
    atamadan ya da rolü kaldırıldıktan sonra görmez. BT personeli ayrıca personeli olduğu birimin
    "Birime İletildi" durumundaki ve atanmamış taleplerini görür (spec 0018); talep atanınca ya da
    durumu değişince, personel pasifleşince ya da rolü kaldırılınca bir sonraki istekten itibaren
    görmez. Bu kural yalnızca görmeyi açar: atama yalnızca birim yöneticisinin, İşlemde/Tamamlandı
    yalnızca atananın kalır; talebi gören personel ikisinde de 403 alır. Tek istisna, personelin
    atanmamış talebi kendine üstlenmesidir (spec 0020, aşağıda "Üstlenme"). Admin'in ve onaycının kuralları kendi
    ekranlarının spec'leriyle eklenir; bugün Admin yalnızca kendi talebini görür.
    Birim üyeliği (`IItUnitDirectory`, `docs/domain.md` Roller) ve bu kurallar her istekte
    veritabanından okunur; ekran izni (`requests.view_unit`) ise erişim token'ındaki rollerden gelir
    (en çok 15 dk; plan 0010, Risk 3).
    Taleplerim, genişleyen görünürlükten bağımsız olarak yalnızca kullanıcının oluşturduğu
    talepleri listeler (spec 0010, R-2). Taleplerim'in durum ve aramayla süzülmesi (spec 0009) aynı
    sorguda, bu filtreden sonra uygulanır; başka bir kullanıcının Talep No'su ya da başlığıyla
    yapılan arama, var olmayan bir ifadeyle yapılanla aynı boş sonucu verir.
  - Atama (spec 0010): yalnızca talebin biriminin yöneticisi atar. Talebi göremeyen 404, görüp
    atayamayan (talep sahibi, atanan personel) 403 alır. Atanan kişinin birimin aktif personeli
    olduğu sunucuda, atama anında yeniden kontrol edilir.
  - Üstlenme (spec 0020): talebin biriminin aktif personeli, "Birime İletildi" durumundaki atanmamış
    talebi yalnızca kendine atayabilir (BR-11 istisnası); yöneticilik ya da talep sahipliği tek başına
    yetmez. Talebi göremeyen 404, görüp birimin personeli olmayan (talep sahibi, personel olmayan birim
    yöneticisi) 403 alır. İstek ekranın okuduğu sürümü taşımak zorundadır (yoksa 400); sürüm farkı ya da
    eşzamanlı ikinci üstlenme 409 ile reddedilir ve yalnızca biri kazanır. Personellik ve aktiflik
    üstlenme anında veritabanından yeniden okunur.
  - Bırakma (spec 0023): "Atandı" durumundaki talebi yalnızca şu anki atananı, hâlâ talebin biriminin personeli
    olarak bırakır (BR-12 ile aynı kural); talep "Birime İletildi" durumuna ve atanmamış hale döner. Talebi göremeyen
    (rolü kaldırılan atanan, birimin öbür personeli, Admin) 404; görüp atanan olmayan (birim yöneticisi, talep
    sahibi) 403 alır. İstek ekranın okuduğu sürümü taşımak zorundadır (yoksa 400); sürüm farkı ya da eşzamanlı başka
    bir değişiklik 409 ile reddedilir.
  - Durum değişikliği (spec 0011): İşlemde ve Tamamlandı geçişlerini yalnızca talebin şu anki
    atanan kişisi, o birimin personeli olarak yapar (BR-12). Talebi göremeyen (eski personel,
    rolü kaldırılan personel, başka personel, Admin) 404; görüp atanan olmayan (talep sahibi,
    birim yöneticisi) 403 alır. Bana Atanan İşler `assignments.view_own` iznine bağlıdır ve
    aynı görünürlük filtresinden geçer. Durum ve aramayla süzülmesi (spec 0013) aynı sorguda,
    görünürlük ve "şu an bana atanmış" filtresinden sonra uygulanır; başka personele atanmış ya da
    atanmamış bir talebin Talep No'su veya başlığıyla yapılan arama, var olmayan bir ifadeyle
    yapılanla aynı boş sonucu verir.
  - Birim Talepleri (spec 0010) `requests.view_unit` iznine bağlıdır ve görünürlük filtresinden sonra
    yalnızca yöneticisi olunan birimin taleplerini listeler. Durum ve aramayla süzülmesi (spec 0016)
    aynı sorguda, görünürlük ve birim koşulundan sonra uygulanır: öbür birimin talebi — yöneticinin
    talep sahibi olarak görebildiği kendi talebi dahil — hiçbir birleşimde dönmez; Talep No'su ya da
    başlığıyla yapılan arama, var olmayan bir ifadeyle yapılanla aynı boş sonucu verir. Durum ve arama
    doğrulaması birimden önce yapılır; yanıt soranın birimi olup olmamasına bağlı değildir.
    Atanana göre süzme (spec 0017) de aynı sorguda, birim koşulundan sonra uygulanır: öbür birimin
    personeliyle ya da birimle ilgisi olmayan bir kişiyle yapılan istek, var olmayan bir kişiyle yapılanla
    aynı boş sonucu verir. Seçenek listesi (`assignees`) süzmeden bağımsızdır ve yalnızca birimin aktif
    personeli ile birimin bir talebine şu an atanmış kişilerden oluşur
    (`IItUnitDirectory.ListAssigneeChoicesAsync`); öbür birimin personeli ancak bu birimde kendisine atanmış
    talep varsa yer alır. Atanan değeri `unassigned` ya da kullanıcı kimliğidir; başkası, birimden önce,
    doğrulama hatası alır.
    Spec 0018'den beri `requests.view_unit` SoftwareStaff ve SystemStaff rollerinde de vardır. Hiçbir
    birimi yönetmeyen personel "iletilen" görünümünü (`scope: forwarded`) alır: görünürlük filtresinden
    sonra yalnızca personeli olduğu birim(ler)in "Birime İletildi" ve atanmamış talepleri, yalnızca
    aramayla süzülür. Durum ve atanan aynı şekilde doğrulanır ama uygulanmaz, böylece kapsamı hiçbir
    birleşimde genişletemez. Bir birimin yöneticisi, personel rolü de olsa, yönetici görünümünü alır.
    Rolü kaldırılan ya da pasifleşen personelin token'ı ekranı en çok 15 dk açabilir; yanıt "birim yok"
    olur, hiç talep dönmez (plan 0018, Risk 4).
  - Dahili notlar yalnızca BT rollerine (SoftwareStaff, SystemStaff, ItUnitManager, Admin) döner.
    Bugünkü durum (spec 0012): BT rolü erişim token'ından değil, her istekte veritabanından okunur
    (`ItUnitStanding.HoldsItRole`); rolü kaldırılan kullanıcı dahili notları bir sonraki istekten itibaren
    görmez. Dahili notlar ve "Dahili not eklendi" geçmiş satırları, talep detayının kurulduğu tek yerde
    (`RequestDetailQuery.ToView`) süzülür; detay, atama, durum değişikliği ve yorum yanıtlarının hepsi oradan
    geçer. BT rolü olmayan kullanıcının doğrudan istekle gönderdiği dahili not 403 alır. Talebi göremeyen
    yorum ve dahili not yazamaz (404).
  - Bildirimler (spec 0015): bildirim yalnızca olaydan hemen önce ya da hemen sonra talebi görebilen alıcıya
    oluşur (birimin yöneticileri — personelin üstlenmesinde ve bırakmasında da, spec 0021, 0023 —, talep sahibi, yeni ve önceki atanan) ve talebin açıklamasını, yorumlarını, dahili
    notlarını taşımaz; yalnızca olay türü, Talep No, başlık, işlemi yapanın adı ve zaman. Her bildirim sorgusu
    oturumdaki kullanıcının kimliğiyle (`RecipientId`) süzülür: kullanıcı yalnızca kendi bildirimlerini listeler,
    sayar ve okundu işaretler. Başka kullanıcının bildirimi, var olmayan bir bildirimle aynı 404'ü alır ve okunmamış
    kalır. Bildirimden talebe gidiş talep detayının görünürlük filtresinden geçer; erişimi kalkan kullanıcı 404
    ("Talep bulunamadı") görür.
  - Bir kaydın varlığı, görme yetkisi olmayana 404 ile gizlenir; görebilen ama işlem yetkisi
    olmayana 403 döner.
  - Frontend'de menü ve butonların gizlenmesi yalnızca kullanıcı deneyimi içindir, güvenlik
    sağlamaz.
- **Denetim:** onay, atama, durum, rol/izin, akış ve ayar değişiklikleri `AuditLog`'a aynı
  transaction'da yazılır (BR-14).

## Dependencies
- Her yeni paket, planın dosya listesinde adıyla ve gerekçesiyle yer alır ve plan onayıyla kabul
  edilir.
- İzinli lisanslar: MIT, Apache-2.0, BSD-2/3-Clause, ISC, 0BSD, BlueOak-1.0.0, PostgreSQL License;
  yalnızca dev/derleme zamanı için ayrıca MPL-2.0, Python-2.0, CC-BY-4.0, CC0-1.0 (ADR 0002).
  Diğer lisanslar ADR gerektirir.
- Bakımı yapılmayan paketler (son 12 ayda sürüm yok) gerekçe ister.
- full profilde `dotnet list package --vulnerable --include-transitive` ve
  `npm audit --audit-level=high` çalışır; bulgu varsa check kırmızıdır.

## Review lens
Security is a mandatory dimension of every independent review (see `prompts/review.md`), not a
separate afterthought phase.
