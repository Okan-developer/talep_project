# Spec 0013 — Bana Atanan İşler'de durum filtresi ve arama

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0013-plan.md`
- Self-critique: done (G1–G3, 2026-12-10, Okan Özkan, önerilerin tamamı kabul; spec onayı: Okan Özkan, 2026-12-11)

## Intent
BT personelinin Bana Atanan İşler listesi, tamamlanan işler de listede kaldığı için (0011 Q6) zamanla
uzuyor. Personel üzerinde çalıştığı bir talebi bulmak için sayfa sayfa geziyor (B-31). Bu spec ile personel
listesini talep durumuna göre süzebilir, Talep No'nun ya da başlığın bir parçasıyla arayabilir. Başarı:
personel bir işini birkaç saniyede bulur ve tek bir durumdaki işlerini (ör. İşlemde) ayrı görür; sonuçlar
yine yalnızca şu an kendisine atanmış ve görebildiği taleplerden gelir. Bilerek yapılmayanlar: Birim
Talepleri listesi, sıralama değiştirme, durum grupları ("açık işler"), tarih/öncelik/kategori filtreleri,
açıklamada ya da yorumlarda arama.

Netleştirme kararları (S1–S7, 2026-12-10, Okan Özkan, önerilerin tamamı kabul):
- S1: yalnızca Bana Atanan İşler; Birim Talepleri'ndeki filtre ayrı backlog kaydıdır.
- S2: seçenekler "Tümü" ve atanmış bir talebin alabileceği 5 durum (Atandı, İşlemde, Ek Bilgi Bekleniyor,
  Tamamlandı, Kapatıldı); doğrudan istekte diğer 4 geçerli durum boş sonuç, tanınmayan değer doğrulama
  hatası verir.
- S3: varsayılan "Tümü"; durum grupları kapsam dışı.
- S4: arama kuralları 0009 R-2 ile aynı.
- S5: uygulanma anı, adres çubuğu, boş durumlar 0009 R-4/R-5/R-7 ile aynı.
- S6: görünürlük 0011 R-1 ve 0010'daki kurala bağlı; başkasının talebinin varlığı sızmaz; erişim izni
  değişmez.
- S7: sütunlar, sıra, sayfa boyu 0011 gibi; 0010 R-9 sayfa kırpma süzülmüş listede de geçerli; tek spec.

Öz-eleştiri G1–G3 işlendi (2026-12-10, Okan Özkan, önerilerin tamamı kabul): eşleşen talep sayısı
bütün sayfaların toplamıdır ve filtre yokken de yazılır; detaydan dönüşte liste güncel veriyle yüklenir;
ekran metinleri 0009'daki gibidir.

## Requirements
- R-1 **Durum filtresi.** Bana Atanan İşler'de bir durum seçimi bulunur.
  - Seçenekler: "Tümü" ve sözlük sırasıyla Atandı, İşlemde, Ek Bilgi Bekleniyor, Tamamlandı, Kapatıldı.
  - Varsayılan "Tümü"dür; "Tümü" süzme yapmaz.
  - Bir durum seçilince listede yalnızca o durumdaki talepler kalır. Tek seferde tek durum seçilir.
- R-2 **Arama.** Bana Atanan İşler'de bir arama alanı bulunur. Kurallar 0009 R-2 ile aynıdır:
  - Talep No'da ya da Başlık'ta aranan ifadeyi içeren talepler bulunur (birinde geçmesi yeter).
    Açıklama ve talep sahibinin adı aramaya katılmaz.
  - Eşleşme Türkçe kurallarla büyük/küçük harfe duyarsızdır ("i"–"İ", "ı"–"I" eşleşir; "i"–"I" eşleşmez).
  - Baştaki ve sondaki boşluk yok sayılır; boş ya da yalnızca boşluktan oluşan arama, arama yokmuş gibidir.
  - En fazla 100 karakter (Türkçe harfler 1 karakter); alan fazlasını kabul etmez.
  - Bütün karakterler yazıldığı gibi eşleşir; `%` ve `_` joker değildir.
- R-3 **Birlikte kullanım.** Durum ve arama birlikte (VE) uygulanır. Sütunlar, en yeni oluşturulan üstte
  sıralama, sayfada 20 talep ve tarih biçimi 0011 R-1'deki gibidir; sayfalama süzülmüş sonuç üzerinde
  çalışır. Liste küçülünce açık sayfa boş kalırsa son dolu sayfa gösterilir (0010 R-9).
- R-4 **Uygulanma anı.** 0009 R-4 ile aynı:
  - Durum seçimi hemen; arama yazmayı yaklaşık 300 ms bırakınca kendiliğinden, Enter ile hemen uygulanır.
  - Durum ya da arama değişince liste 1. sayfaya döner.
  - Liste her zaman en son girilen durum ve aramanın sonucunu gösterir; geç gelen eski sonuç yerine geçmez.
  - Liste güncellenince eşleşen talep sayısı (ör. "12 talep bulundu") görünür metin olarak yazılır ve ekran
    okuyucuya duyurulur. Sayı bütün sayfalardaki toplam eşleşmedir (açık sayfadaki satır sayısı değil) ve
    filtre yokken de yazılır (G1).
- R-5 **Adres çubuğu.** Uygulanan durum ve arama adres çubuğunda tutulur; sayfa numarası tutulmaz.
  - Detaya gidip geri dönen kullanıcı aynı süzülmüş listeyi görür; adres doğrudan açılınca aynı süzmeyle
    gelir.
  - Detaydan dönüşte liste güncel veriyle yüklenir: detayda durumu değişen ve artık filtreye uymayan talep
    listede görünmez; durum ve arama korunur (G2).
  - Adreste R-1'deki 5 durumdan biri olmayan değer "Tümü" sayılır; 100 karakterden uzun arama ilk 100
    karakterine kısaltılır; ekran hata göstermez.
  - Menüden **Bana Atanan İşler**'e tıklamak durumu "Tümü"ye, aramayı boşa döndürür.
- R-6 **Görünürlük.** Filtre ve arama yalnızca kullanıcıya şu an atanmış ve 0011 R-1'deki görünürlük
  kuralından geçen talepler içinde çalışır (BR-17).
  - Hiçbir durum ve arama birleşimi başka personele atanmış, atanmamış ya da kullanıcının göremediği bir
    talebi döndürmez.
  - Başkasına ait bir talebin Talep No'su ya da başlığıyla yapılan arama, var olmayan bir ifadeyle yapılan
    aramayla aynı boş sonucu verir.
  - Ekrana erişim kuralı değişmez (`assignments.view_own`); izni olmayan roller (Sistem Yöneticisi dahil)
    filtreli istekte de reddedilir.
- R-7 **Geçersiz girdi.** Doğrudan istekte:
  - Onay Bekliyor, Birime İletildi, Reddedildi ve İptal Edildi geçerli durum değerleridir; hata vermez,
    boş sonuç döner (atanmış talep bu durumlarda olamaz).
  - Tanınmayan durum değeri ya da 100 karakterden uzun arama Türkçe doğrulama hatasıyla reddedilir.

## User experience
- **Flow:**
  1. Personel menüden **Bana Atanan İşler**'i açar; durum "Tümü", arama boştur.
  2. Durum seçer ya da arama alanına Talep No'nun veya başlığın bir parçasını yazar.
  3. Liste 1. sayfadan, süzülmüş olarak güncellenir; eşleşen talep sayısı yazılır.
  4. Bir satırı açar, detaydan geri döner; durum, arama ve süzülmüş liste korunmuştur.
  5. Sonuç yoksa **Filtreleri temizle** ile listenin tamamına döner.
- **States:**
  - Yükleniyor: ilk açılışta yükleniyor bilgisi; filtre/arama değişikliğinde önceki liste yükleniyor
    göstergesiyle görünür kalır.
  - Hata: Türkçe, yeniden dene aynı durum ve aramayla yükler.
  - Hiç atanmış talep yok: "Size atanmış talep yok" — filtre ya da arama uygulanmış olsa da bu gösterilir.
  - Eşleşme yok: "Aramanızla eşleşen talep yok" ve **Filtreleri temizle**.
  - Süzülmüş liste ve eşleşen talep sayısı.
  - Sayfalama: süzülmüş sonuç 20'den fazlaysa sonraki ve önceki sayfa.
  - Yetkisiz: izni olmayan rol adresi açınca yetkisiz sayfası (0011 AC-2, değişmez).
- **Design reference:** none — the flow above is the design. Taleplerim'deki (0009) durum seçimi, arama
  alanı ve boş durumlar örnek alınır. Metinler 0009'daki gibidir (G3): durum seçiminin etiketi "Durum",
  arama alanının etiketi "Ara" ve ipucu "Talep No ya da başlık", "Tümü", "<n> talep bulundu",
  "Aramanızla eşleşen talep yok", "Filtreleri temizle". Ekrana özgü tek metin "Size atanmış talep yok"
  (0011). Ekran görüntüleri VERIFY'da ajan tarafından alınır, SHIP'te
  değerlendirilir.
- **Accessibility:**
  - Durum seçiminin ve arama alanının görünür etiketi vardır.
  - Eşleşen talep sayısı ekran okuyucuya duyurulur.
  - Filtre, arama, Filtreleri temizle, liste ve sayfalama yalnızca klavyeyle kullanılabilir.
  - Odak görünürdür; kontrast spec 0001'deki kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — kayıt bazlı görünürlük (BR-17): filtre ve arama
  kullanıcıya atanmış ve görebildiği talepler dışına çıkamaz, başkasının talebinin varlığı sızmaz.
- Bugün atanmış talepler Atandı, İşlemde ve Tamamlandı durumlarına ulaşabiliyor; Ek Bilgi Bekleniyor ve
  Kapatıldı henüz uygulanmadı. Bu iki durum seçenek olarak gösterilir, o duruma talep yoksa "eşleşme yok"
  görünür; kriterler bu durumlardaki talepler test verisi olarak hazırlanarak kanıtlanır.
- Taleplerim (0009) ve Birim Talepleri (0010) davranışı değişmez.
- Out of scope:
  - Birim Talepleri'nde durum filtresi ve arama (spec onaylanınca backlog kaydı açılır).
  - Durum grupları ("açık işler"), birden çok durumu aynı anda seçme.
  - Sıralama değiştirme; tarih, BT birimi, kategori ve öncelik filtreleri.
  - Açıklamada, talep sahibi adında, geçmişte ya da yorumlarda arama.
  - Excel çıktısı.
- Split: değerlendirildi, gerekmedi — tek kullanıcı yeteneği (listeyi süzmek), 10 kabul kriteri (S7).

## Acceptance criteria
- [x] AC-1 — Bana Atanan İşler açıldığında durum "Tümü", arama boştur ve liste 0011'deki gibidir. Durum
  seçenekleri "Tümü", Atandı, İşlemde, Ek Bilgi Bekleniyor, Tamamlandı, Kapatıldı (bu sırayla). Bir durum
  seçilince yalnızca o durumdaki talepler listelenir; liste hemen ve 1. sayfadan güncellenir.
- [x] AC-2 — Arama Talep No'nun bir parçasıyla (ör. `000012`) ve başlığın bir parçasıyla talebi bulur.
  Yalnızca açıklamada ya da talep sahibi adında geçen bir ifade talebi bulmaz. `%` ve `_` yazıldığı gibi
  eşleşir: bu karakterleri içermeyen talepler `%` ya da `_` aramasında listelenmez.
- [x] AC-3 — Arama Türkçe büyük/küçük harfe duyarsızdır: "istanbul" "İSTANBUL" başlığını, "ışık" "IŞIK"
  başlığını, "tlp-" Talep No'larını bulur. Baştaki/sondaki boşluklar yok sayılır; boş ya da yalnızca
  boşluktan oluşan arama listenin tamamını gösterir. Arama alanına 100 karakterden fazlası girilemez.
- [x] AC-4 — Durum ve arama birlikte uygulandığında yalnızca ikisine de uyan talepler listelenir.
  Süzülmüş sonuç en yeni üstte ve sayfada 20 taleptir: 21 eşleşmede 2. sayfada 1 talep görünür, tam 20
  eşleşmede sonraki sayfa yoktur. Süzülmüş listede açık sayfa boş kalırsa son dolu sayfa gösterilir.
- [x] AC-5 — Arama yazmayı bıraktıktan kısa süre sonra kendiliğinden, Enter'a basılınca hemen uygulanır.
  2. sayfadayken durum ya da arama değişirse liste 1. sayfaya döner. Önceki aramanın yanıtı sonrakinden
  geç gelse de liste son aramanın sonucunu gösterir. Liste güncellenince eşleşen talep sayısı görünür ve
  ekran okuyucuya duyurulur; sayı bütün sayfaların toplamıdır (25 eşleşmede 2. sayfada da "25 talep
  bulundu") ve filtre yokken de yazılır.
- [x] AC-6 — Uygulanan durum ve arama adres çubuğunda görünür: detaydan tarayıcının geri tuşuyla dönen
  kullanıcı aynı durum, arama ve listeyi görür; "Atandı" filtresiyle açılıp detayda işleme alınan talep
  dönüşte listede yer almaz. Adres yeni sekmede açılınca aynı süzmeyle gelir. Sayfa
  numarası adreste yer almaz. Adreste tanınmayan ya da R-1'de olmayan bir durum değeri (ör. Onay Bekliyor)
  olan sayfa "Tümü" ile, 101 karakterlik arama ilk 100 karakteriyle hatasız açılır. Menüden Bana Atanan
  İşler'e tıklamak durumu "Tümü"ye, aramayı boşa döndürür.
- [x] AC-7 — Eşleşme yoksa "Aramanızla eşleşen talep yok" ve **Filtreleri temizle** görünür; düğme durumu
  "Tümü"ye, aramayı boşa döndürür ve listenin tamamını gösterir. Hiç atanmış talebi olmayan kullanıcı
  (personel rolü olmayan BT Birim Yöneticisi dahil), filtre uygulansa da "Size atanmış talep yok" görür.
- [x] AC-8 — Başka personele atanmış ya da atanmamış bir talebin Talep No'su veya başlığıyla yapılan arama
  (ekranda da doğrudan istekte de) var olmayan bir ifadeyle yapılan aramayla aynı boş sonucu verir.
  Yeniden atanan talep eski personelin hiçbir durum/arama birleşiminde görünmez; personel rolü kaldırılan
  kullanıcı eski birimindeki talepleri hiçbir birleşimde görmez. `assignments.view_own` izni olmayan roller
  (Talep Sahibi, Departman Yöneticisi, Sistem Yöneticisi) filtreli doğrudan istekte de 403 alır.
- [x] AC-9 — Doğrudan istekte tanınmayan bir durum değeri ve 101 karakterlik arama Türkçe doğrulama
  hatasıyla reddedilir; 100 karakterlik arama (Türkçe harflerle de) kabul edilir. Onay Bekliyor, Birime
  İletildi, Reddedildi ve İptal Edildi değerleri hata vermez, boş sonuç döner.
- [x] AC-10 — Filtre ya da arama değişince önceki liste yükleniyor göstergesiyle görünür kalır; yükleme
  başarısız olursa Türkçe hata ve yeniden dene görünür, yeniden dene aynı durum ve aramayla yükler. Durum
  seçiminin ve arama alanının görünür etiketi vardır; filtre, arama, Filtreleri temizle, liste ve sayfalama
  yalnızca klavyeyle kullanılabilir.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed (`docs/security.md`: Bana Atanan İşler süzmesi görünürlük ve atama filtresinden sonra)
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 3 (fix-1 review r1 I-1, fix-2 VERIFY F-1, fix-3 review r3 Info-1; üçü de yalnızca test) |
| Review findings: real / noise / deferred | 3 / 0 / 0 (round 1: 1 real, round 2: temiz, VERIFY r1: 1 real, round 3: 1 real, round 4: temiz, VERIFY r2: temiz) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
