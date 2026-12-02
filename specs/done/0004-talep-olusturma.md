# Spec 0004 — Talep oluşturma ve Taleplerim

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0004-plan.md`
- Self-critique: done

## Intent
Kurum çalışanları bugün uygulamaya girip menüyü görebiliyor, ama BT birimlerine iş isteği
iletemiyor. Bu spec ile her çalışan BT Yazılım ya da BT Sistem birimine kategori ve öncelik seçerek
talep oluşturabilir. Talebe tekrar etmeyen bir Talep No (`TLP-2026-000001`) verilir. Çalışan kendi
taleplerini "Taleplerim" listesinde ve talep detayında durumuyla birlikte izleyebilir. Başarı: bir
demo kullanıcı talep oluşturur, numarasını görür, talebi listesinde ve detayında bulur. Başka bir
kullanıcı o talebi göremez. Bilerek yapılmayanlar: onay akışının yürütülmesi, atama, dosya eki,
bildirim, kategori yönetimi ve diğer rollerin talep listeleri.
Netleştirme kararları (S1–S7, 2026-11-30, Okan Özkan, önerilerin tamamı kabul):
- S1: tek spec.
- S2: demo kategoriler, hepsi 0 adımlı akışla.
- S3: form alanları ve sınırlar.
- S4: herkes oluşturur, yalnızca kendi taleplerini görür; başkasının talebi "bulunamadı".
- S5: liste, sayfada 20 kayıt.
- S6: geçmiş ve denetim kaydı yazılır; bildirim ertelenir.
- S7: yıl Türkiye saatine göre belirlenir; tasarım dosyası yok.

Öz-eleştiri G1–G6 işlendi (2026-11-30): tarih biçimi, karakter sayımı ve düz metin, geçersiz sayfa,
detay adresi, başarı mesajının bir kez görünmesi, yeni talebin listede hemen görünmesi.

## Requirements
- R-1 **Demo kategoriler.** Uygulama şu talep kategorileriyle gelir:
  - BT Yazılım: Hata Bildirimi, Yeni Geliştirme, Değişiklik Talebi.
  - BT Sistem: Donanım, Yetki/Erişim, Sunucu, Ağ.

  Her kategori tek bir BT birimine aittir ve 0 adımlı bir onay akışına bağlıdır. Kategoriler
  bütün ortamlarda bulunur; yalnızca demo kullanıcılar Development'a özeldir. Başlangıç tekrarlansa
  da kategoriler çoğalmaz.
- R-2 **Talep oluşturma.** Girişli her kullanıcı, rolünden bağımsız olarak talep oluşturabilir;
  yeni bir izin gerekmez. Talep sahibi her zaman oturumdaki kullanıcıdır, departmanı da onun
  departmanıdır. Başkası adına talep açılamaz.
- R-3 **Alanlar ve kurallar.** Baştaki ve sondaki boşluklar her uzunluk kuralında sayılmaz.
  - BT Birimi: zorunlu; BT Yazılım ya da BT Sistem.
  - Kategori: zorunlu; seçilen BT birimine ait olmalıdır.
  - Öncelik: zorunlu; Düşük, Orta, Yüksek ya da Kritik, varsayılan Orta.
  - Başlık: zorunlu, 3–200 karakter.
  - Açıklama: zorunlu, 10–4000 karakter.

  Uzunluk harf sayısıyla ölçülür: ç, ş, ğ, İ gibi Türkçe harfler de 1 karakterdir.
  Kurala uymayan bir talep kaydedilmez; sunucu da aynı kuralları uygular ve hatayı alan bazında
  Türkçe bildirir.
- R-4 **Durum.** Kategorinin akışı 0 adımlı olduğundan talep oluşturulduğu anda `Birime İletildi`
  durumuna geçer (BR-5; domain'deki durum tablosunun "(yeni) → Birime İletildi" satırı). Onay
  adımı kaydı oluşmaz.
- R-5 **Talep No.** Her talebe oluşturulduğu anda `TLP-YYYY-NNNNNN` biçiminde bir numara verilir.
  - `YYYY`, oluşturma anının Türkiye saatine (Europe/Istanbul) göre yılıdır.
  - `NNNNNN` o yılın sırasıdır: yılın ilk talebinde 000001'den başlar, her talepte bir artar ve
    yeni yılda sıfırlanır.
  - Aynı anda oluşturulan talepler dahil iki talep aynı numarayı almaz (BR-13).
  - Numara sonradan değişmez.
- R-6 **Geçmiş ve denetim kaydı.** Talep oluşturulunca, oluşturma işlemiyle aynı işlemin parçası
  olarak iki kayıt yazılır (BR-14):
  - Talebin geçmişine "Talep oluşturuldu" kaydı (kim, ne zaman, ilk durum).
  - Denetim kaydına durum kaydı (kim, ne zaman, hangi talep, ilk durum).

  Oluşturma başarısız olursa bu kayıtlar da yazılmaz. Denetim kaydının ekranı bu spec'te yoktur.
- R-7 **Taleplerim.** Kullanıcı yalnızca kendi oluşturduğu talepleri listede görür (BR-17,
  Talep Sahibi kuralı).
  - Sütunlar: Talep No, Başlık, BT Birimi, Kategori, Öncelik, Durum, Oluşturma tarihi.
  - En yeni talep üsttedir; sayfada 20 talep vardır.
  - Filtre ve arama yoktur.
  - Tarihler Türkiye saatiyle `30.11.2026 14:05` biçiminde gösterilir.
  - Sayfa numarası adres çubuğunda tutulmaz. Doğrudan istekte 1'den küçük sayfa Türkçe doğrulama
    hatasıyla reddedilir. Talep sayısını aşan sayfa boş liste döner. Sayfa boyutu 20'de sabittir,
    istemci değiştiremez.
  - Yeni oluşturulan talep, sayfa elle yenilenmeden listede en üstte görünür.
- R-8 **Talep detayı.** Talep sahibi kendi talebinin detayını görür: Talep No, başlık, açıklama,
  BT birimi, kategori, öncelik, durum, oluşturma tarihi ve geçmiş. Başka bir kullanıcının talebi
  ya da var olmayan bir talep istenirse yanıt aynıdır: "Talep bulunamadı". Böyle bir talebin var
  olup olmadığı bilgisi sızmaz. Detay salt okunurdur.
  - Detayın adresi Talep No'yu içerir (ör. `/talepler/TLP-2026-000001`). Biçime uymayan bir
    numara da "Talep bulunamadı" gösterir.
  - Açıklama düz metin olarak, satır sonları korunarak gösterilir; `<b>` gibi bir ifade
    biçimlendirme olarak yorumlanmaz, yazı olarak görünür.
  - Tarih biçimi R-7 ile aynıdır.

## User experience
- **Flow:**
  1. Kullanıcı menüden **Yeni Talep**'i açar.
  2. BT birimini seçer; kategori listesi o birimin kategorileriyle dolar. Birim değişirse seçili
     kategori temizlenir.
  3. Öncelik Orta olarak gelir. Kullanıcı başlığı ve açıklamayı yazar, **Talep Oluştur**'a basar.
  4. Kullanıcı talebin detay sayfasına yönlendirilir ve "Talebiniz oluşturuldu: TLP-…" mesajını
     görür. Mesaj yalnızca bu açılışta görünür; sayfa yenilenince ya da adres doğrudan açılınca
     görünmez.

  Menüdeki **Taleplerim** listeyi açar; bir satır o talebin detayına gider.
- **States:**
  - Yeni Talep:
    - Boş form.
    - Kategori listesi yüklenirken: kategori alanı kullanılamaz ve yükleniyor bilgisi verir.
    - Kategoriler yüklenemezse: hata mesajı ve yeniden dene.
    - Alan hatası: Türkçe mesaj alanın yanında görünür, girilen değerler korunur.
    - Gönderiliyor: düğme kullanılamaz, ikinci gönderim olmaz.
    - Sunucu hatası: genel Türkçe hata mesajı, girilen değerler korunur.
    - Başarı: detay sayfasına yönlendirme.
  - Taleplerim:
    - Yükleniyor.
    - Hata (yeniden dene).
    - Boş: "Henüz talebiniz yok" ve **Yeni Talep** düğmesi.
    - Liste.
    - Sayfalama: 20'den fazla talep varsa sonraki ve önceki sayfa.
  - Talep detayı:
    - Yükleniyor.
    - Hata.
    - "Talep bulunamadı" (geri dönüş bağlantısıyla).
    - Başarı mesajıyla açılış (yalnızca oluşturma sonrası).
    - Normal görünüm.
- **Design reference:** none — the flow above is the design. Mevcut uygulama kabuğu ve ortak
  bileşenler (boş, yükleniyor, hata ekranları) kullanılır. Önce/sonra ekran görüntüleri VERIFY'da
  ajan tarafından alınır, SHIP'te değerlendirilir.
- **Accessibility:**
  - Bütün form alanlarının görünür etiketi vardır; zorunlu alanlar belirtilir.
  - Alan hataları alanla ilişkilendirilir ve ekran okuyucuya duyurulur.
  - Form ve liste yalnızca klavyeyle kullanılabilir (sekme sırası alan sırasıdır).
  - Odak görünürdür; kontrast spec 0001'deki kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — kayıt bazlı görünürlük (BR-17): kullanıcı
  yalnızca kendi taleplerini görür, başkasınınki "bulunamadı".
- Sensitive area: Onay motoru (`docs/domain.md`) — oluşturma anındaki durum geçişi (BR-2,
  BR-5); bu spec yalnızca 0 adımlı akışın geçişini kapsar.
- Bilinçli sapma: BR-15 talep oluşturulmasını bildirim olayı sayar. Bildirim modülü olmadığından
  bu spec'te bildirim üretilmez (S6); bildirim spec'i bu olayı da kapsamalıdır.
- Out of scope:
  - Onay adımlarının talebe kopyalanması ve yürütülmesi (BR-3, BR-4); onay akışı olan kategoriler.
  - İptal ve diğer bütün durum geçişleri.
  - Atama, yorum, dahili not, dosya eki.
  - Kategori ve onay akışı yönetim ekranları.
  - Denetim kaydı ekranı.
  - Birim talepleri, tüm talepler, onay bekleyenler, bana atananlar listeleri.
  - Taleplerim'de filtre, arama ve sıralama değiştirme.
  - SLA ve geciken talep gösterimi.
  - Talep düzenleme.
- Source: backlog B-8 (girdi doğrulama mekanizması) bu spec'in formuyla birlikte PLAN'da ele
  alınabilir; davranış kriteri değildir.
- Split: proposed (0004a talep oluşturma · 0004b Taleplerim listesi ve detay); kept as one —
  Okan Özkan, 2026-11-30 (S1), görülemeyen bir talebi oluşturmak tek başına doğrulanamaz.

## Acceptance criteria
- [x] AC-1 — Uygulama başladığında R-1'deki 7 kategori doğru BT birimine bağlı ve 0 adımlı akışla
  bulunur; ikinci bir başlatma kategori sayısını değiştirmez.
- [x] AC-2 — Yeni Talep formunda bir BT birimi seçilince kategori listesi yalnızca o birimin
  kategorilerini gösterir; birim değişince seçili kategori temizlenir. Öncelik Orta olarak gelir.
- [x] AC-3 — Geçerli alanlarla gönderilen talep kaydedilir. Talep sahibi oturumdaki kullanıcı,
  departmanı onun departmanı, durumu `Birime İletildi`'dir ve onay adımı kaydı yoktur. Bütün demo
  rollerdeki kullanıcılar talep oluşturabilir.
- [x] AC-4 — Başarılı oluşturmadan sonra kullanıcı talebin detay sayfasına gider ve "Talebiniz
  oluşturuldu: TLP-…" mesajını görür. Sayfa yenilenince ya da adres doğrudan açılınca mesaj
  görünmez.
- [x] AC-5 — Boş ya da yalnızca boşluktan oluşan zorunlu alan, sınırın bir eksiği (başlık 2,
  açıklama 9 karakter) ve bir fazlası (başlık 201, açıklama 4001 karakter) reddedilir, sınırın
  kendisi (3, 200, 10, 4000) kabul edilir. Türkçe harflerden (ç, ş, ğ, İ) oluşan 200 karakterlik
  başlık kabul edilir. Formda hata alanın yanında Türkçe görünür, girilen
  değerler korunur.
- [x] AC-6 — Sunucu, formu atlayan isteklerde de R-3'ü uygular: başka bir birime ait kategori, var
  olmayan kategori, birim ya da öncelik ve sınır dışı uzunluklar alan bazında Türkçe hatayla
  reddedilir, talep kaydedilmez. İstekte gönderilen bir talep sahibi ya da durum yok sayılır;
  talep sahibi her zaman oturumdaki kullanıcıdır.
- [x] AC-7 — Talep No biçimi `TLP-YYYY-NNNNNN`'dir:
  - Yılın ilk talebi 000001 alır, sonrakiler birer artar.
  - Türkiye saatiyle 31 Aralık 23:59'da oluşturulan talep o yılın, 1 Ocak 00:00'da oluşturulan
    talep yeni yılın 000001 numarasını alır.
  - Eşzamanlı oluşturulan çok sayıda talep birbirinden farklı ve boşluksuz ardışık numaralar alır.
- [x] AC-8 — Talep oluşturulunca geçmişte "Talep oluşturuldu" kaydı ve denetim kaydında durum
  kaydı aynı işlemle yazılır; oluşturma başarısız olursa ikisi de yazılmaz.
- [x] AC-9 — Taleplerim yalnızca kullanıcının kendi taleplerini R-7'deki sütunlarla, en yeni
  üstte gösterir; başka kullanıcıların talepleri hiçbir sayfada görünmez. Tarihler Türkiye
  saatiyle `GG.AA.YYYY SS:dd` biçimindedir. Yeni oluşturulan talep, sayfa elle yenilenmeden
  listede en üstte görünür.
- [x] AC-10 — Taleplerim sayfada 20 talep gösterir: 21 talebi olan kullanıcı ikinci sayfada 1 talep
  görür; tam 20 talebi olan kullanıcıda sonraki sayfa yoktur. Doğrudan istekte 1'den küçük sayfa
  Türkçe doğrulama hatasıyla reddedilir, talep sayısını aşan sayfa boş liste döner, istemcinin
  istediği farklı bir sayfa boyutu uygulanmaz.
- [x] AC-11 — Hiç talebi olmayan kullanıcı Taleplerim'de "Henüz talebiniz yok" mesajını ve Yeni
  Talep düğmesini görür; düğme formu açar.
- [x] AC-12 — Talep sahibi kendi talebinin detayında R-8'deki alanları ve "Talep oluşturuldu"
  geçmiş satırını görür. Detayın adresi Talep No'yu içerir. Açıklama satır sonlarıyla, düz metin
  olarak görünür; `<b>kalın</b>` yazısı olduğu gibi görünür, kalın yazı olmaz.
- [x] AC-13 — Başka bir kullanıcının talebinin detayı istendiğinde (ekranda da, doğrudan istekte
  de) yanıt, var olmayan ya da biçime uymayan bir Talep No'daki yanıtın aynısıdır: "Talep bulunamadı". Bu kural Sistem
  Yöneticisi dahil bütün roller için geçerlidir.
- [x] AC-14 — Yükleniyor ve hata durumları: kategori listesi, Taleplerim ve detay yüklenirken
  yükleniyor bilgisi verir; yükleme başarısız olursa Türkçe hata mesajı ve yeniden dene gösterir.
  Gönderim sırasında düğme kullanılamaz ve çift tıklama ikinci talep oluşturmaz. Sunucu hatasında
  form değerleri korunur.
- [x] AC-15 — Form ve liste yalnızca klavyeyle kullanılabilir. Her alanın görünür etiketi vardır;
  alan hataları alanla ilişkilendirilir ve duyurulur.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 onay sonrası (S1–S7 ve G1–G6 onaydan önce işlendi; plan sapmaları A-1…A-6 planda) |
| Fix rounds | 3 (fix-1 ve fix-2 review round 1'in iki reviewer'ından, fix-3 review round 2'den); review round 3'ün tek bulgusu ertelendi (R-06 yerine B-14) |
| Review findings: real / noise / deferred | 12 / 5 / 6 (review round 1–3 ve VERIFY round 1–2; ertelenenler B-11…B-14 ve mevcut B-4; N-1 B-14'e eklendi) |
| Regressions introduced | Merge edilen kodda 0 (bilinen); branch içinde fix'lerin getirdiği 3 odak kusuru sonraki review/VERIFY'da yakalandı (fix-2 → round 2 L-2 ve VERIFY N-1; fix-3 → round 3 L-1) |
| Bugs escaped to production | 0 (henüz üretime çıkmadı) |
