# Spec 0009 — Taleplerim'de durum filtresi ve arama

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0009-plan.md`
- Self-critique: done

## Intent
Talep sahipleri Taleplerim listesi uzadıkça belirli bir talebi bulmak için sayfa sayfa geziyor.
Bu spec ile kullanıcı listesini talep durumuna göre süzebilir, Talep No ya da başlıkla arayabilir.
Başarı: kullanıcı bir talebi numarasının ya da başlığının bir parçasıyla birkaç saniyede bulur ve
tek bir durumdaki (ör. Onay Bekliyor) taleplerini ayrı görür; sonuçlar yine yalnızca kendi
taleplerinden gelir. Bilerek yapılmayanlar: diğer rollerin listeleri, sıralama değiştirme,
tarih/birim/kategori/öncelik filtreleri, açıklama içinde arama, Excel çıktısı.
Netleştirme kararları (S1–S7, 2026-12-03, Okan Özkan, önerilerin tamamı kabul):
- S1: durum filtresi tek seçimli; varsayılan "Tümü", seçenekler sözlükteki 9 durum.
- S2: arama Talep No ve Başlık'ta "içerir" eşleşmesiyle; Türkçe büyük/küçük harf duyarsız;
  baştaki/sondaki boşluk yok sayılır; boş arama = filtre yok; en fazla 100 karakter; açıklama hariç.
- S3: arama yazarken kısa bir beklemeyle ve Enter ile uygulanır; durum seçimi hemen uygulanır;
  her değişiklik 1. sayfaya döner.
- S4: durum ve arama adres çubuğunda tutulur; sayfa numarası tutulmaz (0004 R-7 korunur).
- S5: sonuç yoksa ayrı bir boş durum ve "Filtreleri temizle".
- S6: görünürlük kendi talepleriyle sınırlı, başkasının talebinin varlığı sızmaz; geçersiz girdi
  doğrudan istekte Türkçe doğrulama hatası; Sistem Yöneticisi dahil bütün roller.
- S7: tek spec; durum ve arama birlikte (VE) uygulanır; sütunlar ve sıralama 0004'teki gibi.

Öz-eleştiri G1–G6 işlendi (2026-12-03, Okan Özkan, önerilerin tamamı kabul): bozuk adres
çubuğu değerleri, arama alanında 100 karakter sınırı, joker karakterlerin düz eşleşmesi, geç gelen
eski sonucun yenisini ezmemesi, eşleşen talep sayısının duyurulması, menüden açılışta sıfırlama.

## Requirements
- R-1 **Durum filtresi.** Taleplerim'de bir durum seçimi bulunur.
  - Seçenekler: "Tümü" ve sözlükteki 9 Talep Durumu, sözlükteki sırayla (Onay Bekliyor, Birime
    İletildi, Atandı, İşlemde, Ek Bilgi Bekleniyor, Tamamlandı, Kapatıldı, Reddedildi, İptal Edildi).
  - Varsayılan "Tümü"dür; "Tümü" süzme yapmaz.
  - Bir durum seçilince listede yalnızca o durumdaki talepler kalır.
  - Tek seferde yalnızca bir durum seçilebilir.
- R-2 **Arama.** Taleplerim'de bir arama alanı bulunur.
  - Arama, Talep No'da ya da Başlık'ta aranan ifadeyi içeren talepleri bulur (iki alandan birinde
    geçmesi yeterlidir). Açıklama aramaya katılmaz.
  - Eşleşme büyük/küçük harfe duyarsızdır ve Türkçe kurallara uyar: "i" ile "İ", "ı" ile "I"
    eşleşir; "i" ile "I" eşleşmez.
  - Aranan ifadenin baştaki ve sondaki boşlukları yok sayılır. Boş ya da yalnızca boşluktan oluşan
    arama, arama yokmuş gibi davranır.
  - Aranan ifade en fazla 100 karakterdir (Türkçe harfler 1 karakter sayılır). Arama alanı
    100 karakterden fazlasını kabul etmez.
  - Bütün karakterler yazıldığı gibi eşleşir; `%` ya da `_` gibi karakterlerin joker anlamı
    yoktur.
- R-3 **Birlikte kullanım.** Durum ve arama birlikte uygulanır: listede ikisine de uyan talepler
  kalır. Sütunlar, en yeni üstte sıralama, sayfada 20 talep ve tarih biçimi 0004 R-7'deki gibidir;
  sayfalama süzülmüş sonuç üzerinde çalışır.
- R-4 **Uygulanma anı.**
  - Durum seçimi hemen uygulanır.
  - Arama, kullanıcı yazmayı kısa bir süre (yaklaşık 300 ms) bıraktığında kendiliğinden, Enter'a
    basılınca hemen uygulanır.
  - Durum ya da arama değiştiğinde liste 1. sayfaya döner.
  - Liste her zaman en son girilen durum ve aramanın sonucunu gösterir; daha önceki bir girdinin
    geç gelen sonucu bunun yerine geçmez.
  - Liste güncellenince eşleşen talep sayısı (ör. "12 talep bulundu") görünür metin olarak yazılır
    ve ekran okuyucuya duyurulur.
- R-5 **Adres çubuğu.** Uygulanan durum ve arama adres çubuğunda tutulur:
  - Talep detayına gidip geri dönen kullanıcı aynı süzülmüş listeyi görür.
  - Bu adres doğrudan açıldığında liste aynı durum ve aramayla açılır.
  - Sayfa numarası adreste tutulmaz (0004 R-7).
  - Adresteki tanınmayan bir durum değeri "Tümü" sayılır, 100 karakterden uzun arama ilk 100
    karakterine kısaltılır; ekran hata göstermez.
  - Menüden **Taleplerim**'e tıklamak durumu "Tümü"ye, aramayı boşa döndürür.
- R-6 **Görünürlük.** Filtre ve arama yalnızca kullanıcının kendi talepleri içinde çalışır
  (BR-17, Talep Sahibi kuralı).
  - Hiçbir durum ve arama birleşimi başka bir kullanıcının talebini döndürmez.
  - Başka bir kullanıcıya ait Talep No ya da başlıkla yapılan arama, hiç var olmayan bir ifadeyle
    yapılan aramayla aynı boş sonucu verir.
  - Kural Sistem Yöneticisi dahil bütün roller için geçerlidir.
- R-7 **Geçersiz girdi.** Doğrudan istekte tanınmayan bir durum değeri ya da 100 karakterden uzun
  arama Türkçe doğrulama hatasıyla reddedilir (0004'teki "1'den küçük sayfa" kuralı gibi).

## User experience
- **Flow:**
  1. Kullanıcı menüden **Taleplerim**'i açar; durum "Tümü", arama boştur.
  2. Durum seçer ya da arama alanına Talep No'nun veya başlığın bir parçasını yazar.
  3. Liste 1. sayfadan, süzülmüş olarak güncellenir.
  4. Bir satırı açar, detaydan geri döner; durum, arama ve süzülmüş liste korunmuştur.
  5. Sonuç yoksa **Filtreleri temizle** ile listenin tamamına döner.
- **States:**
  - Taleplerim (0004'teki durumlar korunur):
    - Yükleniyor: ilk açılışta yükleniyor bilgisi; filtre/arama değişikliğinde önceki liste
      yükleniyor göstergesiyle görünür kalır.
    - Hata (yeniden dene).
    - Hiç talebi yok: "Henüz talebiniz yok" ve **Yeni Talep** düğmesi. Kullanıcının hiç talebi
      yoksa filtre ya da arama uygulanmış olsa da bu durum gösterilir.
    - Eşleşme yok: "Aramanızla eşleşen talep yok" ve **Filtreleri temizle** düğmesi.
    - Süzülmüş liste.
    - Sayfalama: süzülmüş sonuç 20'den fazlaysa sonraki ve önceki sayfa.
- **Design reference:** none — the flow above is the design. Mevcut Taleplerim sayfası ve ortak
  bileşenler (boş, yükleniyor, hata) kullanılır. Ekran görüntüleri VERIFY'da ajan tarafından
  alınır, SHIP'te değerlendirilir.
- **Accessibility:**
  - Durum seçiminin ve arama alanının görünür etiketi vardır.
  - Eşleşen talep sayısı liste güncellenince ekran okuyucuya duyurulur.
  - Filtre, arama, Filtreleri temizle ve liste yalnızca klavyeyle kullanılabilir.
  - Odak görünürdür; kontrast spec 0001'deki kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — kayıt bazlı görünürlük (BR-17): filtre ve
  arama kullanıcının kendi talepleri dışına çıkamaz, başkasının talebinin varlığı sızmaz.
- Bugün yalnızca "Birime İletildi" durumuna ulaşılabiliyor (0 adımlı akışlar). Diğer 8 durum
  seçenek olarak gösterilir ve o duruma talep yoksa "eşleşme yok" görünür; kriterler diğer
  durumlardaki talepler test verisi olarak hazırlanarak kanıtlanır.
- Out of scope:
  - Birim talepleri, tüm talepler, onay bekleyenler, bana atananlar listeleri.
  - Sıralama değiştirme; tarih aralığı, BT birimi, kategori ve öncelik filtreleri.
  - Birden çok durumu aynı anda seçme; "açık talepler" gibi durum grupları.
  - Açıklamada, geçmişte ya da yorumlarda arama.
  - Excel çıktısı.
- Split: değerlendirildi, gerekmedi — tek kullanıcı yeteneği (listeyi süzmek), 10 kabul kriteri
  (S7).

## Acceptance criteria
- [ ] AC-1 — Taleplerim açıldığında durum "Tümü", arama boştur ve liste 0004'teki gibidir. Durum
  seçenekleri "Tümü" ve sözlük sırasıyla 9 Talep Durumudur. Bir durum seçilince yalnızca o
  durumdaki talepler listelenir, liste hemen ve 1. sayfadan güncellenir.
- [ ] AC-2 — Arama Talep No'nun bir parçasıyla (ör. `000012`) ve başlığın bir parçasıyla talebi
  bulur. Yalnızca açıklamada geçen bir ifade talebi bulmaz. `%` ve `_` yazıldığı gibi eşleşir:
  bu karakterleri başlığında içermeyen talepler `%` ya da `_` aramasında listelenmez.
- [ ] AC-3 — Arama Türkçe büyük/küçük harfe duyarsızdır: "istanbul", "İSTANBUL" başlığını; "ışık",
  "IŞIK" başlığını bulur; "tlp-" Talep No'larını bulur. Baştaki/sondaki boşluklar yok sayılır;
  boş ya da yalnızca boşluktan oluşan arama listenin tamamını gösterir. Arama alanına 100
  karakterden fazlası girilemez.
- [ ] AC-4 — Durum ve arama birlikte uygulandığında yalnızca ikisine de uyan talepler listelenir.
  Süzülmüş sonuç en yeni üstte ve sayfada 20 taleptir: 21 eşleşmede 2. sayfada 1 talep görünür,
  tam 20 eşleşmede sonraki sayfa yoktur.
- [ ] AC-5 — Arama yazmayı bıraktıktan kısa süre sonra kendiliğinden, Enter'a basılınca hemen
  uygulanır. 2. sayfadayken durum ya da arama değişirse liste 1. sayfaya döner. Önceki bir
  aramanın yanıtı sonrakinden geç gelse de liste son aramanın sonucunu gösterir. Liste
  güncellenince eşleşen talep sayısı görünür ve ekran okuyucuya duyurulur.
- [ ] AC-6 — Uygulanan durum ve arama adres çubuğunda görünür: detaya gidip tarayıcının geri
  tuşuyla dönen kullanıcı aynı durum, arama ve listeyi görür; bu adres yeni bir sekmede açıldığında
  liste aynı süzmeyle gelir. Sayfa numarası adreste yer almaz. Adreste tanınmayan durum değeri
  olan sayfa "Tümü" ile, 101 karakterlik arama ilk 100 karakteriyle hatasız açılır. Menüden
  Taleplerim'e tıklamak durumu "Tümü"ye, aramayı boşa döndürür.
- [ ] AC-7 — Eşleşme yoksa "Aramanızla eşleşen talep yok" ve **Filtreleri temizle** görünür;
  düğme durumu "Tümü"ye, aramayı boşa döndürür ve listenin tamamını gösterir. Hiç talebi olmayan
  kullanıcı, filtre uygulansa da "Henüz talebiniz yok" ve **Yeni Talep**'i görür.
- [ ] AC-8 — Başka bir kullanıcıya ait Talep No ya da başlıkla yapılan arama (ekranda da doğrudan
  istekte de) var olmayan bir ifadeyle yapılan aramayla aynı boş sonucu verir; hiçbir durum ve
  arama birleşimi başka bir kullanıcının talebini döndürmez. Sistem Yöneticisi dahil bütün roller
  için geçerlidir.
- [ ] AC-9 — Doğrudan istekte tanınmayan bir durum değeri ve 101 karakterlik arama Türkçe
  doğrulama hatasıyla reddedilir; 100 karakterlik arama (Türkçe harflerle de) kabul edilir.
- [ ] AC-10 — Filtre ya da arama değişince önceki liste yükleniyor göstergesiyle görünür kalır; yükleme başarısız
  olursa Türkçe hata ve yeniden dene görünür, yeniden dene aynı durum ve aramayla yükler. Durum
  seçiminin ve arama alanının görünür etiketi vardır; filtre, arama, Filtreleri temizle ve liste
  yalnızca klavyeyle kullanılabilir.

## Definition of Done
- [ ] Every acceptance criterion mapped to proof (test or reproducible observation)
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Docs / ADRs updated if behavior or architecture changed
- [ ] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 (onaydan sonra değişmedi) |
| Fix rounds | 3 (fix-3 yalnızca doküman) |
| Review findings: real / noise / deferred | 6 / 0 / 0 (round 1: 4, round 2: 1, round 3: 1; B-25 aynı açığın kullanıcı aramasındaki eşi) |
| Regressions introduced | 0 (round 2 L-1, fix-1'in getirdiği aşırı geniş red; ship'ten önce fix-2'de düzeldi) |
| Bugs escaped to production | 0 (ship anında) |
