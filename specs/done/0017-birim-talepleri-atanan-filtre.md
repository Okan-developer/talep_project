# Spec 0017 — Birim Talepleri'nde atanan kişiye göre süzme

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0017-plan.md`
- Self-critique: done (G1–G4, 2026-12-18, Okan Özkan, önerilerin tamamı kabul; spec onayı: Okan Özkan, 2026-12-18)

## Intent
BT Birim Yöneticisi, Birim Talepleri listesinde bir personelin elindeki işleri ya da kimseye verilmemiş
talepleri ayrı göremiyor; listeyi gözle tarıyor (B-36). Bu spec ile yönetici, durum ve aramanın (0016) yanında
bir **Atanan** seçimiyle listeyi süzer: "Tümü", "Atanmamış" ya da biriminin bir personeli. Başarı: yönetici tek
seçimle bir personelin şu anki işlerini ya da atanmayı bekleyenleri görür ve iş dağılımına buna bakarak karar
verir. Sonuçlar yine yalnızca yöneticisi olduğu birimin taleplerinden gelir. Bilerek yapılmayanlar: talep
sahibine göre süzme, geçmişte atanmış olana göre süzme, birden çok kişiyi aynı anda seçme, personel iş yükü
özeti, atama akışında değişiklik.

Netleştirme kararları (S1–S7, 2026-12-17, Okan Özkan, önerilerin tamamı kabul):
- S1: seçenekler "Tümü", "Atanmamış", sonra birimin şu anki aktif personeli (0010'daki atanabilecek kişiler).
  Birimin bir talebine şu an atanmış olup artık birimin aktif personeli olmayan kişi (pasifleşmiş ya da rolü
  kaldırılmış) da listede yer alır, adının yanında "(artık atanamaz)" notuyla.
- S2: "atanan" yalnızca talebin şu anki atanan kişisidir; yeniden atamadan önceki personel eşleşmez.
- S3: "Atanmamış", durumu ne olursa olsun atanan kişisi olmayan taleptir.
- S4: kişiler ada göre Türkçe alfabetik, aynı adlılar e-postaya göre sıralanır ve e-postalarıyla ayrılır
  (0010 R-4); "Tümü" ve "Atanmamış" en üsttedir. Etiket "Atanan", varsayılan "Tümü".
- S5: atanan, durum ve arama birlikte (VE) uygulanır; atanan seçimi hemen uygulanır, liste 1. sayfaya döner;
  seçim adres çubuğunda tutulur; menüden açınca ve **Filtreleri temizle** ile "Tümü"ye döner. Sayı ve boş
  durum kuralları 0016'daki gibidir.
- S6: adreste listede olmayan bir kişi hatasız "Tümü" sayılır. Doğrudan istekte biçimi bozuk değer Türkçe
  doğrulama hatası alır; biçimi doğru ama birimle ilgisi olmayan kişi, var olmayan bir kişiyle aynı boş sonucu
  verir. Birimi olmayan kullanıcı "birim yok" sonucunu, izni olmayan rol 403 alır.
- S7: tek spec. Taleplerim, Bana Atanan İşler ve atama akışı değişmez; talep sahibine göre süzme ve birden çok
  kişi seçimi kapsam dışıdır, backlog'a yazılmaz.

Öz-eleştiri G1–G4 işlendi (2026-12-18, Okan Özkan, önerilerin tamamı kabul): öbür birimin personeli, bu
birimde kendisine şu an atanmış talep varsa "(artık atanamaz)" notuyla listededir, yoksa değildir (G1);
seçenekler talep listesiyle aynı anlarda (açılış, filtre değişikliği, detaydan dönüş) ve onunla birlikte
güncellenir, ayrı yükleme ya da hata durumu yoktur (G2, G3); seçili kişi seçeneklerden düşerse seçim hatasız
"Tümü" sayılır (G4).

## Requirements
- R-1 **Atanan seçimi.** Birim Talepleri'nde durum seçiminin ve aramanın yanında "Atanan" etiketli bir seçim
  bulunur. Tek seferde tek seçenek seçilir; varsayılan "Tümü"dür ve süzme yapmaz.
- R-2 **Seçenekler.** Sırayla:
  - "Tümü";
  - "Atanmamış": atanan kişisi olmayan talepler, durumu ne olursa olsun;
  - yöneticinin biriminin şu anki aktif personeli (0010 R-1, R-4'teki atanabilecek kişiler; personel rolü de
    olan yönetici dahil);
  - birimin bir talebine şu an atanmış olup artık birimin aktif personeli olmayan kişiler (pasifleşmiş ya da
    o birimin personel rolü kaldırılmış), adının yanında "(artık atanamaz)" notuyla. Öbür birimin personeli
    yalnızca bu birimde kendisine şu an atanmış talep varsa ve bu notla yer alır (G1).
  - Kişiler tek listede ada göre Türkçe alfabetik sıradadır; aynı adlılar e-postaya göre sıralanır ve
    seçenekte e-postalarıyla ayrılır. Hiçbir talebe atanmamış eski personel listede yer almaz.
  - Birimde aktif personel ve atanmış talep yoksa yalnızca "Tümü" ve "Atanmamış" görünür.
  - Seçenekler talep listesiyle aynı anlarda ve onunla birlikte güncellenir: ekran açılınca, atanan, durum,
    arama ya da sayfa değişince ve detaydan dönünce. Seçeneklerin ayrı bir yükleniyor ya da hata durumu yoktur
    (G2, G3).
- R-3 **Eşleşme.** Bir kişi seçilince yalnızca şu anki atanan kişisi o kişi olan birim talepleri listelenir.
  Talebi yeniden atanmış eski personel o talep için eşleşmez.
- R-4 **Birlikte kullanım.** Atanan, durum ve arama birlikte (VE) uygulanır. Sıralama, sayfa boyu, sütunlar,
  sayfalama, son dolu sayfaya dönüş, eşleşen talep sayısı ve boş durumlar 0016 R-3, R-4'teki gibidir.
- R-5 **Uygulanma anı.** Atanan seçimi hemen uygulanır ve liste 1. sayfaya döner. Liste her zaman en son
  seçilen atanan, durum ve aramanın sonucunu gösterir.
- R-6 **Adres çubuğu.** Seçilen atanan, durum ve arama ile birlikte adres çubuğunda tutulur (0016 R-5).
  - Detaydan geri dönen kullanıcı aynı süzmeyi ve güncel listeyi görür: detayda başka personele yeniden
    atanan talep dönüşte o kişinin listesinde görünmez.
  - Adreste seçeneklerde olmayan bir atanan değeri (bozuk değer, öbür birimin personeli, var olmayan kişi)
    "Tümü" sayılır; ekran hata göstermez. Seçili kişi seçeneklerden düşerse (ör. "(artık atanamaz)" notlu
    kişinin son talebi detayda başkasına atandı) seçim de hatasız "Tümü" sayılır (G4).
  - Menüden **Birim Talepleri**'ne tıklamak ve **Filtreleri temizle** atananı da "Tümü"ye döndürür.
- R-7 **Görünürlük.** Atanan seçimi yalnızca kullanıcının şu an yöneticisi olduğu birimin talepleri içinde
  çalışır (0016 R-6; BR-17).
  - Hiçbir atanan, durum ve arama birleşimi öbür birimin bir talebini döndürmez.
  - Seçenek listesi yalnızca R-2'deki kişileri içerir; öbür birimin personeli, bu birimde kendisine şu an
    atanmış talep yoksa listede yer almaz (G1).
  - Öbür birimin personeliyle ya da birimin hiçbir talebiyle ilgisi olmayan bir kişiyle yapılan doğrudan
    istek, var olmayan bir kişiyle yapılan istekle aynı boş sonucu verir.
  - Departmanı değişen yönetici sonraki isteğinden itibaren yeni biriminin personelini ve taleplerini görür.
    Yönettiği birim olmayan kullanıcı filtreli istekte de "Yönettiğiniz bir BT birimi yok" sonucunu alır.
  - Ekrana erişim kuralı değişmez (`requests.view_unit`); izni olmayan roller filtreli istekte de reddedilir.
- R-8 **Geçersiz girdi.** Doğrudan istekte biçimi bozuk atanan değeri Türkçe doğrulama hatasıyla reddedilir.

## User experience
- **Flow:**
  1. BT Birim Yöneticisi menüden **Birim Talepleri**'ni açar; atanan "Tümü", durum "Tümü", arama boştur.
  2. Atanan seçiminden "Atanmamış"ı ya da bir personeli seçer.
  3. Liste 1. sayfadan, süzülmüş olarak hemen güncellenir; eşleşen talep sayısı yazılır.
  4. Gerekirse durum seçer ya da arar; üçü birlikte uygulanır.
  5. Bir talebi açar (ör. yeniden atar), detaydan geri döner; seçimler ve güncel liste korunmuştur.
  6. Sonuç yoksa **Filtreleri temizle** ile listenin tamamına döner.
- **States:** 0016'daki durumlar aynen geçerlidir (yükleniyor, hata ve yeniden dene, birimde hiç talep yok,
  yönetilen birim yok, eşleşme yok, süzülmüş liste ve sayı, sayfalama, yetkisiz). Ek olarak:
  - Atanan seçimi, durum seçimi ve aramayla aynı koşullarda görünür: birimde hiç talep yokken görünür,
    yönetilen birim yokken gösterilmez.
  - Birimde aktif personel yok: seçenekler yalnızca "Tümü" ve "Atanmamış" (ve varsa "(artık atanamaz)"
    notlu kişiler).
  - Seçenekler talep listesiyle birlikte gelir; ayrı yükleniyor ya da hata durumu yoktur. Liste yüklenemezse
    0016'daki hata ve yeniden dene geçerlidir; atanan seçimi son bilinen seçenekleriyle görünür kalır (G3).
- **Design reference:** none — the flow above is the design. 0016'daki filtre çubuğuna üçüncü seçim olarak
  eklenir. Metinler: etiket "Atanan", "Tümü", "Atanmamış", "<ad> (<e-posta>)" yalnızca aynı adlılarda,
  "(artık atanamaz)". Ekran görüntüleri VERIFY'da ajan tarafından alınır, SHIP'te değerlendirilir.
- **Accessibility:**
  - Atanan seçiminin görünür etiketi vardır; seçim yalnızca klavyeyle kullanılabilir.
  - Eşleşen talep sayısı ekran okuyucuya duyurulur (0016).
  - Odak görünürdür; kontrast spec 0001'deki kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — kayıt bazlı görünürlük (BR-17): süzme yöneticinin birimi
  dışına çıkamaz; öbür birimin personeli ve talepleri sızmaz.
- Taleplerim (0009), Bana Atanan İşler (0013), Birim Talepleri'nin sütunları, sırası, sayfa boyu, durum
  filtresi ve araması (0016) ile atama akışı (0010) değişmez.
- Bugün talepler yalnızca Birime İletildi, Atandı, İşlemde ve Tamamlandı durumlarına ulaşabiliyor; "Atanmamış"
  kriterleri öbür durumlar için test verisi hazırlanarak kanıtlanır.
- Out of scope (backlog'a yazılmaz, S7):
  - Talep sahibine göre süzme; geçmişte atanmış kişiye göre süzme.
  - Birden çok kişiyi aynı anda seçme; personel iş yükü özeti ya da sayıları.
  - Atanan kişinin adında arama.
- Split: değerlendirildi, gerekmedi — tek kullanıcı yeteneği (listeyi atanana göre süzmek).

## Acceptance criteria
- [x] AC-1 — Birim Talepleri açıldığında atanan "Tümü"dür ve liste 0016'daki gibidir. Seçenekler sırayla
  "Tümü", "Atanmamış" ve kişilerdir: birimin aktif personeli ve birimin bir talebine şu an atanmış eski
  personel, tek listede Türkçe alfabetik (ör. "Çağla" "Cem"den sonra, "Ömer" "Oya"dan sonra); aynı adlı iki
  kişi e-postalarıyla ayrılır. Bu birimde talebi olmayan öbür birim personeli, birimin hiçbir talebine
  atanmamış pasif kullanıcı ve rolü olmayan kullanıcı listede yoktur; personel rolü de olan yönetici
  listededir. BT Yazılım rolü kaldırılıp yalnızca BT Sistem personeli kalan ve BT Yazılım'da hâlâ talebi olan
  kişi BT Yazılım yöneticisinin listesinde "(artık atanamaz)" notuyla yer alır (G1).
- [x] AC-2 — Bir personel seçilince yalnızca şu an ona atanmış birim talepleri, hemen ve 1. sayfadan
  listelenir; ondan başkasına yeniden atanmış talep listelenmez. "Atanmamış" seçilince yalnızca atanan kişisi
  olmayan talepler listelenir (Birime İletildi'nin yanında, test verisiyle hazırlanan atanmamış başka
  durumdaki talep dahil).
- [x] AC-3 — Pasifleşmiş ya da birimin personel rolü kaldırılmış, birimde hâlâ talebi olan kişi listede
  "(artık atanamaz)" notuyla görünür ve seçilince talepleri listelenir. Bu kişi seçiliyken son talebi detayda
  başka birine atanınca, detaydan dönüşte kişi seçeneklerden çıkmıştır ve seçim hatasız "Tümü"ye döner
  (G2, G4).
- [x] AC-4 — Atanan, durum ve arama birlikte uygulanınca yalnızca üçüne de uyan talepler listelenir; sayfada
  20, en yeni üstte (21 eşleşmede 2. sayfada 1). Eşleşen talep sayısı bütün sayfaların toplamıdır; eşleşme
  yokken "Aramanızla eşleşen talep yok", "0 talep bulundu" ve **Filtreleri temizle** görünür. 2. sayfadayken
  atanan değişirse liste 1. sayfaya döner.
- [x] AC-5 — Seçilen atanan adres çubuğundadır: detaydan geri dönen kullanıcı aynı atanan, durum ve aramayı
  görür; detayda başka personele yeniden atanan talep dönüşte önceki personelin listesinde yoktur. Adres yeni
  sekmede aynı süzmeyle açılır. Adreste bozuk değer, öbür birimin personeli ya da var olmayan kişi olan sayfa
  "Tümü" ile hatasız açılır. Menüden Birim Talepleri'ne tıklamak ve **Filtreleri temizle** atananı "Tümü"ye
  döndürür.
- [x] AC-6 — Biriminde hiç talep olmayan yönetici atanan seçimini görür ve seçenekler en az "Tümü" ile
  "Atanmamış"tır; seçim yapınca "Biriminizde henüz talep yok" görünür. Birimde aktif personel yoksa kişi
  seçeneği yoktur (varsa yalnızca "(artık atanamaz)" notlu kişiler). Yönettiği birim olmayan kullanıcı
  adreste atanan olsa da "Yönettiğiniz bir BT birimi yok" görür; atanan seçimi gösterilmez.
- [x] AC-7 — Hiçbir atanan/durum/arama birleşimi öbür birimin talebini döndürmez. Öbür birimin personeliyle
  ya da birimle ilgisi olmayan bir kişiyle yapılan doğrudan istek, var olmayan bir kişiyle yapılan istekle
  aynı boş sonucu verir; yöneticinin öbür birimde açtığı kendi talebi de hiçbir birleşimde gelmez. Departmanı
  BT Yazılım'dan BT Sistem'e geçen yönetici sonraki isteğinde BT Yazılım personelini seçeneklerde, taleplerini
  listede görmez. Yönettiği birim olmayan kullanıcı filtreli doğrudan istekte talep ve seçenek almaz;
  `requests.view_unit` izni olmayan roller filtreli istekte ve seçenek isteğinde 403 alır.
- [x] AC-8 — Doğrudan istekte biçimi bozuk atanan değeri Türkçe doğrulama hatasıyla reddedilir; "Atanmamış"
  değeri ve geçerli biçimdeki her kişi değeri kabul edilir.
- [x] AC-9 — Atanan değişince önceki liste ve seçenekler yükleniyor göstergesiyle görünür kalır; yükleme
  başarısız olursa 0016'daki Türkçe hata ve yeniden dene görünür, atanan seçimi son bilinen seçenekleriyle
  kalır ve yeniden dene aynı atanan, durum ve aramayla yükler. Atanan seçiminin görünür etiketi vardır ve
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
| Fix rounds | 3 (fix-1: review r1 M-1, M-2, L-1, I-1; fix-2: review r2 L-1, yalnızca test; fix-3: VERIFY r1 F-1, F-2, yalnızca test) |
| Review findings: real / noise / deferred | 7 / 3 / 1 (review r1: 4 real; r2: 1 real, 1 noise; r3: temiz; r4: 1 deferred → B-39; VERIFY r1: 2 real, 2 noise; VERIFY r2: temiz) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
