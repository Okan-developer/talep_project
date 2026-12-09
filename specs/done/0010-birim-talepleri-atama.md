# Spec 0010 — Birim Talepleri ve talep atama

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0010-plan.md`
- Self-critique: done (G1–G7, 2026-12-09, Okan Özkan, önerilerin tamamı kabul)

## Intent
BT Birim Yöneticisi bugün biriminin taleplerini göremiyor; talepler "Birime İletildi" durumunda
kalıyor ve kimseye verilemiyor. Bu spec ile BT Birim Yöneticisi **Birim Talepleri** ekranında
biriminin taleplerini görür, her birini biriminden bir personele atar ve gerektiğinde yeniden
atar. Başarı: "Birime İletildi" durumundaki bir talep birkaç tıklamayla bir personele verilir,
"Atandı" olur; kimin ne zaman atadığı talebin geçmişinde ve denetim kaydında görünür; bir yönetici
başka birimin talebini göremez ve atayamaz. Bilerek yapılmayanlar: personelin kendi listesi ve
"İşlemde"/"Tamamlandı" geçişleri (spec 0011), onay akışı, ek bilgi isteme, iptal, kapatma,
yorumlar, bildirimler.

Netleştirme kararları (S1–S7, 2026-12-08, Okan Özkan, önerilerin tamamı kabul):
- S1: bölündü — 0010 Birim Talepleri + atama/yeniden atama; 0011 Bana Atanan İşler +
  İşlemde/Tamamlandı, hemen ardından.
- S2: birim üyeliği — `SoftwareStaff` = BT Yazılım personeli, `SystemStaff` = BT Sistem personeli;
  `ItUnitManager` departmanı "BT Yazılım" ya da "BT Sistem" olan birimin yöneticisidir;
  departmanı BT birimi olmayan BT Birim Yöneticisi hiçbir birimi yönetmez.
- S3: görünürlük — BT Birim Yöneticisi biriminin tüm taleplerini görür; personel yalnızca şu an
  kendisine atanmış talepleri görür; liste ve detay aynı filtreden geçer; Admin'in tüm talepleri
  görmesi "Tüm Talepler" spec'ine kalır.
- S4: atanabilecek kişi — talebin biriminin personel rolüne sahip aktif kullanıcı; yönetici kendine
  ancak o rol de varsa atar; atandıktan sonra pasifleşen personelin talebi atanmış kalır; Admin
  atayamaz (BR-11).
- S5: yeniden atama — "Atandı" ve "İşlemde" durumunda; "İşlemde" ise "Atandı"ya döner; aynı
  kişiye yeniden atama reddedilir; gerekçe istenmez.
- S6: eşzamanlılık — talep bu arada değiştiyse ikinci işlem "Talep bu arada değişti" hatasıyla
  reddedilir, sessizce üzerine yazılmaz.
- S7: bildirimler kapsam dışı (backlog); liste küçüldüğünde boş kalan son sayfa sorunu (0009 ship
  review) bu spec'te çözülür.

## Requirements
- R-1 **Birim üyeliği.** Bir kullanıcının BT birimi rollerinden ve departmanından çıkar:
  - `SoftwareStaff` rolündeki aktif kullanıcı BT Yazılım personelidir; `SystemStaff` rolündeki
    aktif kullanıcı BT Sistem personelidir. İki rolü birden olan iki birimin de personelidir.
    Personel için departman bakılmaz; yalnızca rol belirler (departmanı Finans olan `SoftwareStaff`
    da BT Yazılım personelidir).
  - `ItUnitManager` rolündeki kullanıcı, departmanı "BT Yazılım" ise BT Yazılım biriminin,
    "BT Sistem" ise BT Sistem biriminin yöneticisidir. Departmanı bu ikisinden biri olmayan
    BT Birim Yöneticisi hiçbir birimin yöneticisi değildir.
  - Rol ya da departman değişikliği, kullanıcının sonraki isteğinden itibaren geçerlidir.
- R-2 **Görünürlük (BR-17).** Talep görünürlüğü şu kurallarla genişler; mevcut kural (talep sahibi
  kendi taleplerini görür, 0004) korunur. Bir kullanıcı kurallardan herhangi birine uyan talebi
  görür:
  - BT Birim Yöneticisi, yöneticisi olduğu birimin bütün taleplerini her durumda görür.
  - Personel, şu an kendisine atanmış talepleri görür. Yeniden atamadan sonra eski personel talebi
    görmez (kendi talebi değilse).
  - Liste ve detay aynı kurallardan geçer. Görme yetkisi olmayana talebin varlığı 404 ile gizlenir;
    görebilen ama işlem yetkisi olmayana 403 döner.
  - Sistem Yöneticisi bu spec'le yeni bir talep görmez (Tüm Talepler spec'i).
  - **Taleplerim değişmez:** rolden bağımsız olarak yalnızca kullanıcının kendi oluşturduğu
    talepleri listeler (spec 0009 AC-8 korunur). Genişleyen görünürlük Taleplerim'e yansımaz.
- R-3 **Birim Talepleri listesi.** Menüdeki **Birim Talepleri** ekranı, BT Birim Yöneticisine
  yöneticisi olduğu birimin taleplerini listeler.
  - Sütunlar: Talep No, Başlık, Kategori, Talep sahibi, Öncelik, Durum, Atanan, Oluşturma tarihi.
    Atanmamış talepte Atanan "—"dir.
  - Sıralama en yeni üstte; sayfada 20 talep; tarih biçimi 0004 R-7'deki gibidir.
  - Talep No'ya tıklayınca talebin detayı açılır.
  - Ekran yalnızca `requests.view_unit` izni olan rollere açıktır (bugün ItUnitManager ve Admin).
    İzni olup hiçbir birimin yöneticisi olmayan kullanıcı (Admin dahil) "Yönettiğiniz bir BT birimi
    yok" bilgisini görür.
- R-4 **Atama.** BT Birim Yöneticisi, biriminin "Birime İletildi" durumundaki talebini talep
  detayında bir personele atar (BR-11).
  - Seçilebilecek kişiler: talebin biriminin aktif personeli (R-1), ada göre alfabetik (Türkçe);
    aynı adlılar e-postaya göre sıralanır. Her seçenekte ad ve e-posta görünür.
  - Seçilen kişi gönderim anında artık atanamıyorsa (pasifleşti, rolü kaldırıldı) atama
    "Seçilen kişi bu talebe atanamaz." hatasıyla reddedilir ve personel listesi yenilenir.
  - Atama sonrası talep "Atandı" durumuna geçer ve atanan personel detayda görünür.
  - Atama yalnızca talebin biriminin yöneticisi tarafından yapılabilir; Sistem Yöneticisi dahil
    başka hiç kimse atayamaz. Talebin sahibi olan yönetici de kendi talebini atayabilir.
  - Birimde aktif personel yoksa atama yapılamaz ve "Bu birimde atanabilecek personel yok"
    gösterilir.
- R-5 **Yeniden atama.** "Atandı" ya da "İşlemde" durumundaki talep başka bir personele yeniden
  atanabilir; kurallar R-4'teki gibidir.
  - Yeniden atanan talep "Atandı" durumunda olur ("İşlemde" ise "Atandı"ya döner).
  - Talebin şu anki personeline yeniden atama reddedilir.
  - "Birime İletildi", "Atandı" ve "İşlemde" dışındaki durumlarda atama ve yeniden atama yapılamaz
    (BR-2).
  - Atanan personel sonradan pasifleşse de talep atanmış kalır; yönetici yeniden atayabilir.
- R-6 **Geçmiş ve denetim (BR-14).** Atama ve yeniden atama, işlemle aynı işlemin parçası olarak
  yazılır; biri yazılamazsa hiçbiri yazılmaz:
  - Geçmişe: "Atandı: <personel adı>" ya da "Yeniden atandı: <eski> → <yeni>", işlemi yapan ve
    tarih; durum değiştiyse yeni durum.
  - Denetim kaydına: işlemi yapan, talep, eski ve yeni personel, eski ve yeni durum, tarih.
- R-7 **Eşzamanlılık.** Detay ekranı açıldıktan sonra talep değiştiyse (başka bir atama ya da durum
  değişikliği), atama "Talep bu arada değişti. Güncel hâli gösteriliyor." hatasıyla reddedilir ve
  ekran güncel talebi gösterir. Aynı anda gönderilen iki atamadan yalnızca biri uygulanır.
- R-8 **Talep sahibinin görünümü.** Talep sahibi kendi talebinin detayında atanan personelin adını
  ve geçmişteki atama kayıtlarını görür; atama işlemini görmez.
- R-9 **Liste küçülünce sayfa.** Taleplerim'de ve Birim Talepleri'nde açık sayfa, liste küçüldüğü
  için boş kalırsa (ör. bir talep başka bir duruma geçtiği için süzmeden çıktı) liste son dolu
  sayfaya döner; boş tablo ve "Sayfa 2 / 1" gibi bir sayfa bilgisi gösterilmez.

## User experience
- **Flow:**
  1. BT Birim Yöneticisi menüden **Birim Talepleri**'ni açar; biriminin talepleri listelenir.
  2. "Birime İletildi" durumundaki bir talebi açar.
  3. Detaydaki **Atama** bölümünde personel seçer ve **Ata**'ya basar.
  4. Talep "Atandı" olur; detayda atanan personel ve geçmişte "Atandı: <ad>" görünür; "Talep
     atandı" bilgisi gösterilir.
  5. Gerekirse aynı bölümde başka bir personel seçip **Yeniden ata**'ya basar.
- **States:**
  - Birim Talepleri: yükleniyor; hata (yeniden dene); "Biriminizde henüz talep yok"; "Yönettiğiniz
    bir BT birimi yok"; liste; sayfalama (20'den fazlaysa).
  - Atama bölümü (yalnızca talebin biriminin yöneticisine ve R-4/R-5'teki durumlarda görünür):
    personel listesi yükleniyor; personel yok bilgisi; seçim yapılmadan gönderim yok (düğme
    seçim yapılana kadar pasif); gönderiliyor (düğme bekler, iki kez gönderilmez); başarı bilgisi;
    hata (sunucuya ulaşılamadı, Türkçe ve yeniden denenebilir); "Talep bu arada değişti".
  - Diğer durumlardaki talepte ve başka rollerde atama bölümü görünmez.
- **Design reference:** none — the flow above is the design. Mevcut liste (Taleplerim) ve detay
  sayfası ile ortak bileşenler (boş, yükleniyor, hata, seçim) kullanılır. Ekran görüntüleri
  VERIFY'da ajan tarafından alınır, SHIP'te değerlendirilir.
- **Accessibility:**
  - Personel seçiminin görünür etiketi vardır; Ata ve Yeniden ata yalnızca klavyeyle kullanılabilir.
  - Atamanın sonucu (başarı ya da hata) ekran okuyucuya duyurulur.
  - Atama sonrası odak sayfa gövdesine düşmez (spec 0008 odak kuralı): başarıda odak başarı
    bilgisine, hatada hata mesajının yeniden dene düğmesine gider.
  - Liste ve sayfalama 0004/0008'deki klavye ve odak kurallarına uyar; kontrast spec 0001'deki
    kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — kayıt bazlı görünürlük (BR-17) yeni rollere
  genişler; atama izni ve birim sınırı.
- Sensitive area: Onay motoru (`docs/domain.md`) — talep durum geçişleri (BR-2): Birime İletildi →
  Atandı, Atandı · İşlemde → Atandı.
- Bugün "Atandı" dışında "İşlemde" durumuna ulaşılamıyor (0011 getirir); R-5'in "İşlemde" kısmı
  test verisi olarak hazırlanan taleplerle kanıtlanır.
- Bilinçli sapma: BR-15 personel atamasını bildirim olayı sayar. Bildirim modülü olmadığından bu
  spec bildirim üretmez (backlog'a kayıt; 0004'teki sapmayla aynı).
- Out of scope:
  - Bana Atanan İşler ekranı; "İşlemde" ve "Tamamlandı" geçişleri (spec 0011).
  - Onay akışı ve onaycıların talepleri görmesi; Tüm Talepler; Admin'in bütün talepleri görmesi.
  - Birim Talepleri'nde durum filtresi, arama ve sıralama değiştirme.
  - Ek bilgi isteme, iptal, kapatma, yorumlar, dahili notlar, ekler, bildirimler.
  - Birden çok talebi aynı anda atama; personel iş yükü gösterimi.
- Bilinçli geçiş durumu: 0011 gelene kadar atanan personel talebi yalnızca doğrudan adresle
  (detay sayfası) görebilir; kendi listesi yoktur. 0011 hemen ardından gelir.
- Spec onaylanınca `specs/backlog.md`'ye "Bildirim modülü: BR-15 olayları (oluşturma, atama)"
  kaydı açılır.
- Split: S1'de bölündü (0010 + 0011).

## Acceptance criteria
- [x] AC-1 — BT Yazılım departmanındaki BT Birim Yöneticisi Birim Talepleri'nde yalnızca BT Yazılım
  taleplerini (her durumda, kendi talepleri dahil) R-3'teki sütunlarla, en yeni üstte ve sayfada
  20 talep olarak görür; 21 talepte 2. sayfada 1 talep vardır. BT Sistem için aynısı geçerlidir.
  Atanmamış talepte Atanan "—"dir.
- [x] AC-2 — Departmanı BT birimi olmayan BT Birim Yöneticisi ve Sistem Yöneticisi Birim
  Talepleri'nde "Yönettiğiniz bir BT birimi yok" görür; biriminde talep olmayan yönetici
  "Biriminizde henüz talep yok" görür. `requests.view_unit` izni olmayan roller menüde ekranı
  görmez, adresi açınca yetkisiz sayfasını, doğrudan istekte 403 alır.
- [x] AC-3 — Yönetici "Birime İletildi" talepte aktif bir birim personelini seçip atar: talep
  "Atandı" olur, detayda atanan personel görünür, "Talep atandı" duyurulur; Birim Talepleri'nde
  Atanan ve Durum güncellenir. Seçim listesinde yalnızca talebin biriminin aktif personeli, ad ve
  e-postasıyla, Türkçe alfabetik sırayla (aynı adlılar e-postaya göre) bulunur (pasif kullanıcı,
  diğer birimin personeli ve personel rolü olmayan yönetici listede yoktur). Birimde aktif personel yoksa "Bu birimde atanabilecek personel yok"
  görünür ve atama yapılamaz.
- [x] AC-4 — "Atandı" talep başka bir personele yeniden atanır ve "Atandı" kalır; "İşlemde" talep
  yeniden atanınca "Atandı"ya döner. Şu anki personele yeniden atama reddedilir. Tamamlandı,
  Kapatıldı, Reddedildi, İptal Edildi, Onay Bekliyor ve Ek Bilgi Bekleniyor durumlarındaki talepte
  atama bölümü görünmez; doğrudan istekte atama Türkçe hatayla reddedilir ve talep değişmez.
- [x] AC-5 — Doğrudan istekte (formu atlayarak) şu atamalar reddedilir ve talep, geçmiş ve denetim
  kaydı değişmez: başka birimin yöneticisi (talebi göremediği için 404; A-2), talebi görüp
  atayamayan talep sahibi ve atanan personel (403), talebi göremeyen kullanıcı (404), Sistem
  Yöneticisi (talebi göremediği için 404), pasif kullanıcıya, diğer birimin personeline, personel
  rolü olmayan kullanıcıya ya da var olmayan kullanıcıya atama (Türkçe doğrulama hatası). Ekran
  açıkken seçilen personel pasifleşir ya da rolü kaldırılırsa atama "Seçilen kişi bu talebe
  atanamaz." ile reddedilir ve personel listesi yenilenir.
- [x] AC-6 — Atama ve yeniden atamadan sonra geçmişte "Atandı: <ad>" / "Yeniden atandı: <eski> →
  <yeni>" kaydı, işlemi yapan ve tarihle görünür; denetim kaydında işlemi yapan, eski ve yeni
  personel, eski ve yeni durum yazılıdır. Kayıtlardan biri yazılamazsa atama da uygulanmaz.
- [x] AC-7 — Görünürlük: personel yalnızca şu an kendisine atanmış talebin detayını görür;
  yeniden atamadan sonra eski personel aynı talebe 404 alır. BT Birim Yöneticisi diğer birimin
  talebine 404 alır. Talep sahibinin kendi taleplerini görmesi değişmez; talep sahibi detayda
  atanan personeli ve atama geçmişini görür, atama bölümünü görmez. Taleplerim, BT Birim
  Yöneticisi ve personel için de yalnızca kendi oluşturdukları talepleri listeler.
- [x] AC-8 — Eşzamanlılık: iki yönetici aynı talebi aynı anda farklı personele atadığında yalnızca
  biri uygulanır; diğeri "Talep bu arada değişti. Güncel hâli gösteriliyor." alır, ekran güncel
  personeli gösterir ve geçmişte tek bir atama kaydı vardır. Detay açıldıktan sonra yeniden
  atanmış bir talebe eski ekrandan yapılan atama da aynı şekilde reddedilir.
- [x] AC-9 — Taleplerim ve Birim Talepleri'nde açık sayfa, liste küçüldüğü için boş kalırsa son
  dolu sayfa gösterilir; boş tablo ve "Sayfa 2 / 1" görünmez.
- [x] AC-10 — Birim Talepleri ve atama bölümünün yükleniyor ve hata durumları Türkçedir, hata
  yeniden denenebilir. Atama gönderilirken düğme bekler ve iki kez gönderilmez. Personel seçiminin
  görünür etiketi vardır; liste, seçim, Ata ve Yeniden ata yalnızca klavyeyle kullanılabilir;
  atama sonucu ekran okuyucuya duyurulur; atama sonrası odak başarıda başarı bilgisine, hatada
  yeniden dene düğmesine gider, sayfa gövdesine düşmez.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed (`docs/security.md` görünürlük kuralı, `docs/domain.md` birim üyeliği)
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 1 (A-2: AC-5'te başka birimin yöneticisine 404) |
| Fix rounds | 4 (fix-3 yalnızca doküman, fix-4 yalnızca test) |
| Review findings: real / noise / deferred | 11 / 0 / 1 (round 1: 6, round 2: 3, round 3: 1 real + 1 defer B-29, VERIFY: 1) |
| Regressions introduced | 1 (round 2 L-1: fix-1'in L-2 düzeltmesi odağı gövdeye düşürdü; fix-2'de düzeldi) |
| Bugs escaped to production | 0 (ship anında) |
