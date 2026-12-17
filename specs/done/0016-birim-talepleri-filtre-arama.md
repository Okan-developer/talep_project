# Spec 0016 — Birim Talepleri'nde durum filtresi ve arama

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0016-plan.md`
- Self-critique: done (G1–G3, 2026-12-17, Okan Özkan, önerilerin tamamı kabul; spec onayı: Okan Özkan, 2026-12-17)

## Intent
Birim Talepleri listesi, BT Birim Yöneticisinin biriminin bütün taleplerini her durumda ve en yeni üstte
gösteriyor (0010). Birim büyüdükçe yönetici aradığı talebi sayfa sayfa geziyor. Atanmayı bekleyen "Birime
İletildi" talepleri de listenin içinde kayboluyor (B-33). Bu spec ile yönetici listeyi talep durumuna göre
süzebilir ve Talep No'nun ya da başlığın bir parçasıyla arayabilir. Kurallar Taleplerim (0009) ve Bana Atanan
İşler (0013) ile aynıdır. Başarı: yönetici bir talebi birkaç saniyede bulur ve atanmayı bekleyenleri tek
seçimle ayrı görür. Sonuçlar yine yalnızca yöneticisi olduğu birimin taleplerinden gelir. Bilerek yapılmayanlar:
atanan kişiye ya da talep sahibine göre süzme, sıralamayı değiştirme, tarih/kategori/öncelik filtreleri,
açıklamada ya da yorumlarda arama.

Netleştirme kararları (S1–S6, 2026-12-17, Okan Özkan, önerilerin tamamı kabul):
- S1: yalnızca durum filtresi ve arama. Atanan kişiye göre süzme ("atanmamış", "personele göre") ayrı bir
  backlog kaydıdır.
- S2: seçenekler "Tümü" ve sözlükteki 9 Talep Durumu, sözlük sırasıyla (0009 R-1). Varsayılan "Tümü".
  Tanınmayan değer doğrulama hatası verir.
- S3: arama kuralları 0009 R-2 ile aynıdır. Talep No ve Başlık aranır. Talep sahibinin ve atanan kişinin adı
  aranmaz.
- S4: uygulanma anı, eşleşen talep sayısı, adres çubuğu ve boş durumlar 0013 R-4/R-5 ile aynıdır.
  Birimde hiç talep yoksa filtre olsa da "Biriminizde henüz talep yok" görünür. "Yönettiğiniz bir BT birimi
  yok" değişmez.
- S5: filtre ve arama yalnızca yöneticinin biriminin talepleri içinde çalışır. Öbür birimin talebinin varlığı
  sızmaz. Birimi olmayan kullanıcı filtreli istekte de "birim yok" sonucunu alır. İzni olmayan roller 403 alır.
- S6: tek spec.

Öz-eleştiri G1–G3 işlendi (2026-12-17, Okan Özkan, önerilerin tamamı kabul): filtre çubuğu birimde hiç talep
yokken de görünür, birim yokken gizlenir; eşleşen talep sayısı yalnızca listede ve eşleşme yokken ("0 talep
bulundu") yazılır; atanan kişiye göre süzme B-36 olarak backlog'dadır.

## Requirements
- R-1 **Durum filtresi.** Birim Talepleri'nde bir durum seçimi bulunur.
  - Seçenekler: "Tümü" ve sözlükteki 9 Talep Durumu, sözlükteki sırayla: Onay Bekliyor, Birime İletildi,
    Atandı, İşlemde, Ek Bilgi Bekleniyor, Tamamlandı, Kapatıldı, Reddedildi, İptal Edildi.
  - Varsayılan "Tümü"dür; "Tümü" süzme yapmaz.
  - Bir durum seçilince listede yalnızca o durumdaki talepler kalır. Tek seferde tek durum seçilir.
- R-2 **Arama.** Birim Talepleri'nde bir arama alanı bulunur. Kurallar 0009 R-2 ile aynıdır:
  - Talep No'da ya da Başlık'ta aranan ifadeyi içeren talepler bulunur (birinde geçmesi yeter). Açıklama,
    talep sahibinin adı ve atanan kişinin adı aramaya katılmaz.
  - Eşleşme Türkçe kurallarla büyük/küçük harfe duyarsızdır ("i"–"İ", "ı"–"I" eşleşir; "i"–"I" eşleşmez).
  - Baştaki ve sondaki boşluk yok sayılır; boş ya da yalnızca boşluktan oluşan arama, arama yokmuş gibidir.
  - En fazla 100 karakter (Türkçe harfler 1 karakter); alan fazlasını kabul etmez.
  - Bütün karakterler yazıldığı gibi eşleşir; `%` ve `_` joker değildir.
- R-3 **Birlikte kullanım.** Durum ve arama birlikte (VE) uygulanır. Sütunlar, en yeni oluşturulan üstte
  sıralama, sayfada 20 talep ve tarih biçimi 0010 R-3'teki gibidir; sayfalama süzülmüş sonuç üzerinde çalışır.
  Liste küçülünce açık sayfa boş kalırsa son dolu sayfa gösterilir (0010 R-9).
- R-4 **Uygulanma anı.** 0009 R-4 ile aynı:
  - Durum seçimi hemen; arama yazmayı yaklaşık 300 ms bırakınca kendiliğinden, Enter ile hemen uygulanır.
  - Durum ya da arama değişince liste 1. sayfaya döner.
  - Liste her zaman en son girilen durum ve aramanın sonucunu gösterir; geç gelen eski sonuç yerine geçmez.
  - Liste güncellenince eşleşen talep sayısı (ör. "12 talep bulundu") görünür metin olarak yazılır ve ekran
    okuyucuya duyurulur. Sayı bütün sayfalardaki toplam eşleşmedir ve filtre yokken de yazılır (0013 G1).
  - Sayı listede ve eşleşme yokken ("0 talep bulundu") yazılır; "Biriminizde henüz talep yok" ve "Yönettiğiniz
    bir BT birimi yok" durumlarında yazılmaz (G2).
- R-5 **Adres çubuğu.** Uygulanan durum ve arama adres çubuğunda tutulur; sayfa numarası tutulmaz.
  - Detaya gidip geri dönen kullanıcı aynı süzülmüş listeyi görür; adres doğrudan açılınca aynı süzmeyle gelir.
  - Detaydan dönüşte liste güncel veriyle yüklenir: detayda durumu değişen ve artık filtreye uymayan talep
    listede görünmez; durum ve arama korunur.
  - Adreste 9 durumdan biri olmayan değer "Tümü" sayılır; 100 karakterden uzun arama ilk 100 karakterine
    kısaltılır; ekran hata göstermez.
  - Menüden **Birim Talepleri**'ne tıklamak durumu "Tümü"ye, aramayı boşa döndürür.
- R-6 **Görünürlük.** Filtre ve arama yalnızca kullanıcının şu an yöneticisi olduğu birimin talepleri içinde
  çalışır (0010 R-1, R-2; BR-17).
  - Hiçbir durum ve arama birleşimi öbür birimin bir talebini döndürmez.
  - Öbür birime ait bir talebin Talep No'su ya da başlığıyla yapılan arama, var olmayan bir ifadeyle yapılan
    aramayla aynı boş sonucu verir.
  - Departmanı değişen yönetici, sonraki isteğinden itibaren yalnızca yeni biriminin taleplerinde süzer ve
    arar; departmanı BT birimi olmayan yönetici ve Sistem Yöneticisi filtreli istekte de "Yönettiğiniz bir BT
    birimi yok" sonucunu alır.
  - Ekrana erişim kuralı değişmez (`requests.view_unit`); izni olmayan roller filtreli istekte de reddedilir.
- R-7 **Geçersiz girdi.** Doğrudan istekte tanınmayan durum değeri ya da 100 karakterden uzun arama Türkçe
  doğrulama hatasıyla reddedilir.

## User experience
- **Flow:**
  1. BT Birim Yöneticisi menüden **Birim Talepleri**'ni açar; durum "Tümü", arama boştur.
  2. Durum seçer (ör. Birime İletildi) ya da arama alanına Talep No'nun veya başlığın bir parçasını yazar.
  3. Liste 1. sayfadan, süzülmüş olarak güncellenir; eşleşen talep sayısı yazılır.
  4. Bir satırı açar (ör. atar), detaydan geri döner; durum, arama ve güncel süzülmüş liste korunmuştur.
  5. Sonuç yoksa **Filtreleri temizle** ile listenin tamamına döner.
- **States:**
  - Yükleniyor: ilk açılışta yükleniyor bilgisi; filtre/arama değişikliğinde önceki liste yükleniyor
    göstergesiyle görünür kalır.
  - Hata: Türkçe, yeniden dene aynı durum ve aramayla yükler.
  - Birimde hiç talep yok: "Biriminizde henüz talep yok" (0010) — filtre ya da arama uygulanmış olsa da bu
    gösterilir; durum seçimi ve arama alanı görünür kalır (G1).
  - Yönetilen birim yok: "Yönettiğiniz bir BT birimi yok" (0010) — filtre ve arama gösterilmez.
  - Eşleşme yok: "Aramanızla eşleşen talep yok" ve **Filtreleri temizle**.
  - Süzülmüş liste ve eşleşen talep sayısı.
  - Sayfalama: süzülmüş sonuç 20'den fazlaysa sonraki ve önceki sayfa.
  - Yetkisiz: izni olmayan rol adresi açınca yetkisiz sayfası (0010, değişmez).
- **Design reference:** none — the flow above is the design. Taleplerim (0009) ve Bana Atanan İşler (0013)
  örnek alınır. Metinler onlardaki gibidir: durum seçiminin etiketi "Durum", arama alanının etiketi "Ara" ve
  ipucu "Talep No ya da başlık", "Tümü", "<n> talep bulundu", "Aramanızla eşleşen talep yok", "Filtreleri
  temizle". Ekrana özgü metinler 0010'dakilerdir. Ekran görüntüleri VERIFY'da ajan tarafından alınır, SHIP'te
  değerlendirilir.
- **Accessibility:**
  - Durum seçiminin ve arama alanının görünür etiketi vardır.
  - Eşleşen talep sayısı ekran okuyucuya duyurulur.
  - Filtre, arama, Filtreleri temizle, liste ve sayfalama yalnızca klavyeyle kullanılabilir.
  - Odak görünürdür; kontrast spec 0001'deki kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — kayıt bazlı görünürlük (BR-17): filtre ve arama
  yöneticinin birimi dışına çıkamaz, öbür birimin talebinin varlığı sızmaz.
- Bugün talepler yalnızca Birime İletildi, Atandı, İşlemde ve Tamamlandı durumlarına ulaşabiliyor (onaylı
  akışlar, ret, iptal, ek bilgi ve kapatma henüz uygulanmadı). Hepsi seçenek olarak gösterilir, o duruma talep yoksa
  "eşleşme yok" görünür; kriterler bu durumlardaki talepler test verisi olarak hazırlanarak kanıtlanır.
- Taleplerim (0009) ve Bana Atanan İşler (0013) davranışı, Birim Talepleri'nin sütunları, sırası, sayfa boyu
  ve atama akışı (0010) değişmez.
- Out of scope:
  - Atanan kişiye göre süzme ("atanmamış", "personele göre") — B-36 (S1).
  - Talep sahibinin ya da atanan kişinin adında, açıklamada, geçmişte ya da yorumlarda arama.
  - Durum grupları ("açık işler"), birden çok durumu aynı anda seçme.
  - Sıralama değiştirme; tarih, kategori ve öncelik filtreleri.
  - Sistem Yöneticisinin bütün talepleri görmesi (Tüm Talepler spec'i); Excel çıktısı.
- Split: değerlendirildi, gerekmedi — tek kullanıcı yeteneği (listeyi süzmek), 10 kabul kriteri (S6).

## Acceptance criteria
- [x] AC-1 — Birim Talepleri açıldığında durum "Tümü", arama boştur ve liste 0010'daki gibidir. Durum
  seçenekleri "Tümü" ve R-1'deki 9 durum, bu sırayla. Bir durum seçilince (ör. Birime İletildi) yalnızca o
  durumdaki birim talepleri listelenir; liste hemen ve 1. sayfadan güncellenir.
- [x] AC-2 — Arama Talep No'nun bir parçasıyla (ör. `000012`) ve başlığın bir parçasıyla talebi bulur.
  Yalnızca açıklamada, talep sahibinin adında ya da atanan kişinin adında geçen bir ifade talebi bulmaz. `%`
  ve `_` yazıldığı gibi eşleşir: bu karakterleri içermeyen talepler `%` ya da `_` aramasında listelenmez.
- [x] AC-3 — Arama Türkçe büyük/küçük harfe duyarsızdır: "istanbul" "İSTANBUL" başlığını, "ışık" "IŞIK"
  başlığını, "tlp-" Talep No'larını bulur. Baştaki/sondaki boşluklar yok sayılır; boş ya da yalnızca
  boşluktan oluşan arama listenin tamamını gösterir. Arama alanına 100 karakterden fazlası girilemez.
- [x] AC-4 — Durum ve arama birlikte uygulandığında yalnızca ikisine de uyan talepler listelenir. Süzülmüş
  sonuç en yeni üstte ve sayfada 20 taleptir: 21 eşleşmede 2. sayfada 1 talep görünür, tam 20 eşleşmede
  sonraki sayfa yoktur. Süzülmüş listede açık sayfa boş kalırsa son dolu sayfa gösterilir.
- [x] AC-5 — Arama yazmayı bıraktıktan kısa süre sonra kendiliğinden, Enter'a basılınca hemen uygulanır.
  2. sayfadayken durum ya da arama değişirse liste 1. sayfaya döner. Önceki aramanın yanıtı sonrakinden geç
  gelse de liste son aramanın sonucunu gösterir. Liste güncellenince eşleşen talep sayısı görünür ve ekran
  okuyucuya duyurulur; sayı bütün sayfaların toplamıdır (25 eşleşmede 2. sayfada da "25 talep bulundu") ve
  filtre yokken de yazılır. Eşleşme yokken "0 talep bulundu" yazılır; "Biriminizde henüz talep yok" ve
  "Yönettiğiniz bir BT birimi yok" durumlarında sayı yazılmaz.
- [x] AC-6 — Uygulanan durum ve arama adres çubuğunda görünür: detaydan tarayıcının geri tuşuyla dönen
  kullanıcı aynı durum, arama ve listeyi görür; "Birime İletildi" filtresiyle açılıp detayda atanan talep
  dönüşte listede yer almaz. Adres yeni sekmede açılınca aynı süzmeyle gelir. Sayfa numarası adreste yer
  almaz. Adreste tanınmayan bir durum değeri olan sayfa "Tümü" ile, 101 karakterlik arama ilk 100
  karakteriyle hatasız açılır. Menüden Birim Talepleri'ne tıklamak durumu "Tümü"ye, aramayı boşa döndürür.
- [x] AC-7 — Eşleşme yoksa "Aramanızla eşleşen talep yok" ve **Filtreleri temizle** görünür; düğme durumu
  "Tümü"ye, aramayı boşa döndürür ve listenin tamamını gösterir. Biriminde hiç talep olmayan yönetici,
  filtre uygulansa da "Biriminizde henüz talep yok" görür; durum seçimi ve arama alanı görünür kalır. Yönettiği birim olmayan kullanıcı (departmanı BT
  birimi olmayan yönetici, Sistem Yöneticisi) adreste filtre olsa da "Yönettiğiniz bir BT birimi yok" görür;
  filtre ve arama gösterilmez.
- [x] AC-8 — Öbür birime ait bir talebin Talep No'su ya da başlığıyla yapılan arama (ekranda da doğrudan
  istekte de) var olmayan bir ifadeyle yapılan aramayla aynı boş sonucu verir; hiçbir durum/arama birleşimi
  öbür birimin talebini döndürmez. Departmanı BT Yazılım'dan BT Sistem'e geçen yönetici, sonraki isteğinde
  BT Yazılım taleplerini hiçbir birleşimde görmez. Departmanı BT birimi olmayan yönetici ve Sistem Yöneticisi
  filtreli doğrudan istekte talep almaz ve birim yok yanıtı alır. `requests.view_unit` izni olmayan roller
  (Talep Sahibi, Departman Yöneticisi, BT Yazılım ve BT Sistem personeli) filtreli doğrudan istekte de 403
  alır.
- [x] AC-9 — Doğrudan istekte tanınmayan bir durum değeri ve 101 karakterlik arama Türkçe doğrulama
  hatasıyla reddedilir; 100 karakterlik arama (Türkçe harflerle de) ve 9 durumun her biri kabul edilir.
- [x] AC-10 — Filtre ya da arama değişince önceki liste yükleniyor göstergesiyle görünür kalır; yükleme
  başarısız olursa Türkçe hata ve yeniden dene görünür, yeniden dene aynı durum ve aramayla yükler. Durum
  seçiminin ve arama alanının görünür etiketi vardır; filtre, arama, Filtreleri temizle, liste ve sayfalama
  yalnızca klavyeyle kullanılabilir.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 (onaydan sonra spec metni değişmedi) |
| Fix rounds | 1 (fix-1: review r1 L-1, I-1; yalnızca test) |
| Review findings: real / noise / deferred | 2 / 3 / 0 (round 1: 2 real, 1 noise; round 2: temiz; VERIFY: F-1, F-2 noise) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
