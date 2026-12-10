# Spec 0012 — Talep yorumları, dahili notlar ve çözüm notu

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0012-plan.md`
- Self-critique: done (G1–G7, 2026-12-10, Okan Özkan, önerilerin tamamı kabul; spec onayı: Okan Özkan, 2026-12-10)

## Intent
Bugün bir talep açıldıktan sonra talep sahibi, BT personeli ve birim yöneticisi talep üzerinden
birbirine yazamıyor. Personel işi tamamlarken ne yaptığını da kaydedemiyor. Bu spec ile talebi
görebilen kullanıcılar talebin detayında yorum yazar ve yorumları okur. BT rolleri, talep sahibinin
hiçbir zaman görmediği **dahili notlar** da bırakır. Atanan personel talebi tamamlarken isteğe bağlı
bir **çözüm notu** yazar ve talep sahibi bu notu görür.

Başarı ölçütü iki parçalı. Talep sahibi neyin yapıldığını talebin içinde okur. Dahili notlar hiçbir
yanıtta BT dışındaki bir kullanıcıya dönmez.

Bilerek yapılmayanlar:
- dosya ekleri;
- bildirimler (e-posta ya da uygulama içi);
- yorumu düzenleme ve silme;
- "Ek Bilgi Bekleniyor" durumu;
- yorumların denetim kaydına yazılması.

Netleştirme kararları (Q1–Q7, 2026-12-09, Okan Özkan, önerilerin tamamı kabul):
- Q1: kapsam normal yorumlar, dahili notlar ve tamamlarken yazılan çözüm notudur. Ekler ve
  bildirimler ayrı spec'lerdir.
- Q2: normal yorumu talebi görebilen herkes yazar ve okur (BR-17). Yeni bir izin yoktur. Talebi
  göremeyen 404 alır.
- Q3: dahili notu, talebi görebilen ve BT rolü olan kullanıcı yazar ve görür (SoftwareStaff,
  SystemStaff, ItUnitManager, Admin). Dahili notun geçmiş satırı da yalnızca bu kullanıcılara
  görünür. Kural role bağlıdır: BT rolü olan talep sahibi kendi talebindeki dahili notları görür.
- Q4: Kapatıldı, Reddedildi ve İptal Edildi dışında her durumda yorum yazılır; Tamamlandı dahil.
- Q5: yorumlar yalnızca eklenir; düzenleme ve silme yoktur.
- Q6: düz metin, 1–2000 karakter. Yalnızca boşluktan oluşan metin reddedilir, satır sonları
  korunur. Yorumlar eskiden yeniye sıralanır; her yorumda yazan, tarih ve gerekirse etiket görünür.
- Q7: çözüm notu "Tamamla" onay penceresinde isteğe bağlı bir alandır. Girilirse tamamlamayla aynı
  işlemde, talep sahibinin de gördüğü "Çözüm notu" etiketli bir yorum olarak kaydedilir.
- Denetim: yorumlar denetim kaydına yazılmaz (BR-14 yorumu yalnızca geçmişe yazılacaklar arasında
  sayar).

Self-critique kararları (G1–G7, 2026-12-10, Okan Özkan, önerilerin tamamı kabul):
- G1: yorum talebin sürümünü değiştirmez; açık ekrandaki atama ve durum işlemleri yorum yüzünden
  reddedilmez. Başkasının yeni yorumu ekrana kendiliğinden gelmez.
- G2: çözüm notu 2000'i aşarsa pencere açık kalır, alan hatası verir, hiçbir şey gönderilmez.
- G3: yalnızca boşluktan oluşan çözüm notu boş sayılır; talep tamamlanır, yorum eklenmez.
- G4: yorum alanında ve çözüm notunda "x / 2000" sayacı vardır; aşınca gönderim istemcide durur.
- G5: yorumların hepsi detayla birlikte gösterilir; sayfalama yoktur.
- G6: Sistem Yöneticisi bugün yalnızca kendi talebini gördüğünden yalnızca kendi talebine yorum ve
  dahili not yazar.
- G7: yazan sonradan pasifleşse de yorumda adı görünür; yorumlar yazıldıkları hâliyle kalır.

## Requirements
- R-1 **Yorum yazma.** Talebi görebilen kullanıcı talebin detayındaki **Yorumlar** bölümünde yorum
  yazar ve gönderir.
  - Bugün talebi görenler: talep sahibi, talebin biriminin BT Birim Yöneticisi ve talebe şu an
    atanmış personel (0010, 0011). Sistem Yöneticisi yalnızca kendi talebini görür.
  - Gönderilen yorum bölümde en sona eklenir. "Yorum eklendi" bilgisi gösterilir, metin alanı
    boşalır.
  - Yorumu, talebi görebilen herkes okur.
  - Sistem Yöneticisi bugün yalnızca kendi talebini gördüğünden yalnızca kendi talebine yorum yazar
    (G6).
  - Yorum talebin kendisini değiştirmiş sayılmaz: detay açıkken başka biri yorum yazsa da atama ve
    durum işlemleri "Talep bu arada değişti" ile reddedilmez. Başkasının yeni yorumu ekrana
    kendiliğinden gelmez; kullanıcı kendi yorumunu gönderince ya da detayı yeniden açınca görünür
    (G1).
- R-2 **Metin kuralları.** Yorum düz metindir; 1–2000 karakterdir.
  - Boş ya da yalnızca boşluktan oluşan yorum "Yorum boş olamaz." ile reddedilir.
  - 2000 karakteri aşan yorum "Yorum en fazla 2000 karakter olabilir." ile reddedilir.
  - Satır sonları korunur. Metin HTML olarak yorumlanmaz; yazıldığı gibi gösterilir
    (`docs/security.md`).
  - Metin alanının altında "x / 2000" sayacı vardır. 2000 aşılırsa gönderim ekranda alan hatasıyla
    durur ve hiçbir şey gönderilmez; sunucu kuralı doğrudan istekte de geçerlidir (G4).
- R-3 **Yorumların gösterimi.** Yorumlar eskiden yeniye sıralanır. Her yorumda yazanın adı,
  tarih (0004 R-7 biçimi) ve gerekirse "Dahili not" ya da "Çözüm notu" etiketi görünür. Yorum
  yoksa "Henüz yorum yok" yazılır.
  - Bütün yorumlar detayla birlikte gösterilir; sayfalama yoktur (G5).
  - Yazan sonradan pasifleşse de adı görünür. Yorumlar yazıldıkları hâliyle kalır (G7).
- R-4 **Dahili not.** BT rolü olan (SoftwareStaff, SystemStaff, ItUnitManager, Admin) ve talebi
  görebilen kullanıcı, yorumu **Dahili not** olarak işaretleyerek gönderir.
  - İşaretleme seçeneği yalnızca bu kullanıcılara görünür.
  - Dahili notu ve onun geçmiş satırını yalnızca bu kullanıcılar görür. BT rolü olmayan kullanıcıya
    hiçbir yanıtta dönmez; varlığı da anlaşılmaz.
  - BT rolü olmayan kullanıcının doğrudan istekle gönderdiği dahili not 403 ile reddedilir.
  - Kural role bağlıdır: BT rolü olan talep sahibi kendi talebindeki dahili notları görür.
- R-5 **Hangi durumda.** Kapatıldı, Reddedildi ve İptal Edildi durumlarında yorum ve dahili not
  yazılamaz; "Bu talebe yorum yazılamaz." ile reddedilir ve bölümde yazma alanı görünmez. Önceki
  yorumlar okunmaya devam eder. Diğer bütün durumlarda, Tamamlandı dahil, yazılır.
- R-6 **Yetki.** Talebi göremeyen kullanıcı (başka personel, eski personel, başka birimin
  yöneticisi, Sistem Yöneticisi) yorum yazamaz ve okuyamaz; talep 404 ile gizlenir (0010 R-2).
- R-7 **Çözüm notu.** "Tamamla" onay penceresinde isteğe bağlı bir **Çözüm notu** alanı vardır.
  - Not yazılırsa tamamlamayla aynı işlemde, "Çözüm notu" etiketli normal bir yorum olarak
    kaydedilir; talep sahibi de görür.
  - Boş ya da yalnızca boşluktan oluşan not boş sayılır: tamamlama 0011'deki gibi çalışır, yorum
    eklenmez (G3).
  - Alanın altında "x / 2000" sayacı vardır. Not 2000'i aşarsa onay pencerede alan hatası verir,
    pencere açık kalır ve hiçbir şey gönderilmez (G2). Doğrudan istekte 2000'i aşan notla talep
    tamamlanmaz.
  - 0011'in diğer bütün tamamlama kuralları (kim, hangi durumda, eşzamanlılık) değişmez.
- R-8 **Geçmiş.** Her yorum geçmişe "Yorum eklendi", her dahili not "Dahili not eklendi" satırıyla,
  yazan ve tarihle yazılır (BR-14). Yorumun metni geçmişte tekrarlanmaz.
  - Yorum ve geçmiş satırı aynı transaction'da yazılır; biri yazılamazsa hiçbiri yazılmaz.
  - Çözüm notu, tamamlamanın "Tamamlandı" geçmiş satırı ve denetim kaydıyla aynı transaction'da
    yazılır.
  - Yorumlar denetim kaydına yazılmaz.

## User experience
- **Flow:**
  1. Kullanıcı talebin detayını açar. **Yorumlar** bölümünde önceki yorumları okur.
  2. Metin alanına yorumunu yazar; BT rolündeyse isterse **Dahili not** seçeneğini işaretler.
  3. **Gönder**'e basar. Yorum listenin sonunda görünür, "Yorum eklendi" bilgisi gösterilir ve metin
     alanı boşalır. Geçmişte "Yorum eklendi" ya da "Dahili not eklendi" satırı görünür.
  4. Atanan personel **Tamamla**'ya bastığında açılan pencerede isterse çözüm notunu yazar ve
     onaylar. Talep "Tamamlandı" olur; not, Yorumlar bölümünde "Çözüm notu" etiketiyle görünür.
- **States:**
  - Yorumlar bölümü:
    - "Henüz yorum yok";
    - yorum listesi (etiketlerle);
    - yazma alanı; kapanmış talepte yazma alanı görünmez;
    - Gönderiliyor: düğme bekler, iki kez gönderilmez;
    - başarı bilgisi;
    - "x / 2000" sayacı; alan hatası (boş, 2000'i aşan);
    - hata: sunucuya ulaşılamadı, Türkçe ve yeniden denenebilir;
    - "Talep bulunamadı" (talep artık görülemiyor).
  - Tamamla penceresi: isteğe bağlı çözüm notu alanı ve sayacı; 2000'i aşınca alan hatası (pencere
    açık kalır); 0011'deki onayla / vazgeç.
- **Design reference:** none — the flow above is the design.
  - Detaydaki 0010 Atama ve 0011 İşlem bölümlerinin kart yapısı, ortak form alanı ve hata
    bileşenleri kullanılır.
  - Ekran görüntülerini VERIFY'da ajan alır, SHIP'te değerlendirilir.
- **Accessibility:**
  - Metin alanı, Dahili not seçeneği ve Gönder yalnızca klavyeyle kullanılabilir; her birinin
    görünür etiketi vardır.
  - Alan hatası alanla ilişkilendirilir ve ekran okuyucuya okunur.
  - Gönderimin sonucu ekran okuyucuya duyurulur. Başarıda odak başarı bilgisine, hatada yeniden
    dene düğmesine gider; sayfa gövdesine düşmez (spec 0008 odak kuralı).
  - Tamamla penceresinde çözüm notu alanı, pencerenin odak sırasına girer; 0011 AC-9 korunur.
  - Kontrast spec 0001'deki kurala uyar.

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`). Dahili notlar BT rolleri dışında hiçbir
  yanıtta dönmez; yorumlar BR-17 görünürlüğüne bağlıdır.
- Sensitive area: Onay motoru (`docs/domain.md`). Çözüm notu Tamamlandı geçişiyle (BR-2, BR-12)
  aynı işlemde yazılır; geçişin kuralları değişmez.
- Out of scope:
  - dosya ekleri;
  - bildirimler (BR-15 yorumu bildirim olayı saymaz; sapma yoktur);
  - yorumu düzenleme, silme, yanıtlama ya da bahsetme (@);
  - "Ek Bilgi Bekleniyor" durumu ve ek bilgi isteme;
  - yorumların listelerde (Taleplerim, Birim Talepleri, Bana Atanan İşler) gösterilmesi ya da
    sayılması;
  - yorumlarda arama ve yorumların sayfalanması;
  - yeni yorumların ekrana kendiliğinden gelmesi;
  - Sistem Yöneticisinin başkalarının taleplerini görmesi (ayrı spec);
  - yorumların denetim kaydına yazılması;
  - zengin metin, biçimlendirme, bağlantıların tıklanabilir yapılması.
- Spec onaylanınca `specs/backlog.md`'deki B-30 kaydı "spec 0012" olarak işaretlenir.
- Split: tek bir kullanıcı yeteneğidir (talep üzerinde yazışma); çözüm notu bu yeteneğin tamamlama
  anındaki kullanımıdır.

## Acceptance criteria
- [x] AC-1 — Talep sahibi, talebin biriminin yöneticisi ve atanan personel talebin detayında yorum
  yazar.
  - Yorum bölümün sonunda yazanın adı ve tarihle görünür; "Yorum eklendi" duyurulur, metin alanı
    boşalır.
  - Üçü de birbirinin yorumlarını eskiden yeniye sıralı okur.
  - Geçmişte "Yorum eklendi" satırı yazan ve tarihle görünür; yorumun metni geçmişte yoktur.
  - Yorum yoksa "Henüz yorum yok" görünür.
  - Sistem Yöneticisi kendi talebine yorum yazar.
  - Yazan sonradan pasifleşse de yorumda adı görünür.
- [x] AC-2 — Metin kuralları:
  - boş ve yalnızca boşluktan oluşan yorum "Yorum boş olamaz." ile reddedilir;
  - 2000 karakterlik yorum kabul edilir, 2001 karakterlik yorum "Yorum en fazla 2000 karakter
    olabilir." ile reddedilir;
  - satır sonları korunur; `<b>` gibi HTML yazıldığı gibi metin olarak görünür;
  - ekranda "x / 2000" sayacı görünür; 2000'i aşan metinde gönderim alan hatasıyla durur ve istek
    gitmez.
  - Reddedilen yorumda yorum ve geçmiş satırı yazılmaz.
- [x] AC-3 — BT rolü olan ve talebi gören kullanıcı (birim yöneticisi, atanan personel) yorumu
  "Dahili not" olarak gönderir.
  - Not "Dahili not" etiketiyle görünür; geçmişte "Dahili not eklendi" satırı vardır.
  - Dahili not seçeneği BT rolü olmayan kullanıcıya görünmez.
- [x] AC-4 — Dahili not gizliliği:
  - BT rolü olmayan talep sahibi detayda dahili notu ve "Dahili not eklendi" satırını görmez;
    yanıtta dahili nota ait hiçbir bilgi yoktur.
  - BT rolü olmayan kullanıcının doğrudan istekle gönderdiği dahili not 403 ile reddedilir;
    hiçbir şey yazılmaz.
  - BT rolü olan talep sahibi kendi talebindeki dahili notları görür.
- [x] AC-5 — Talebi göremeyen kullanıcı (aynı birimin başka personeli, yeniden atamadan sonra eski
  personel, başka birimin yöneticisi, Sistem Yöneticisi) doğrudan istekte yorum ve dahili not
  yazamaz; 404 alır ve hiçbir şey yazılmaz.
- [x] AC-6 — Durum:
  - Birime İletildi, Atandı, İşlemde ve Tamamlandı taleplere yorum yazılır.
  - Kapatıldı, Reddedildi ve İptal Edildi talepte doğrudan istek "Bu talebe yorum yazılamaz." ile
    reddedilir; detayda yazma alanı görünmez, önceki yorumlar görünür.
- [x] AC-7 — Çözüm notu:
  - Tamamla penceresinde not yazılıp onaylanınca talep "Tamamlandı" olur ve not Yorumlar
    bölümünde "Çözüm notu" etiketiyle görünür; talep sahibi de görür.
  - Not boş bırakılırsa ya da yalnızca boşluktan oluşursa talep tamamlanır, yorum eklenmez.
  - Ekranda 2000'i aşan notta onay alan hatası verir, pencere açık kalır ve istek gitmez.
  - Doğrudan istekte 2000 karakteri aşan notla talep tamamlanmaz; yorum, geçmiş satırı ve denetim
    kaydı yazılmaz.
  - 0011'in tamamlama kuralları korunur: atanan olmayan 403/404 alır, İşlemde dışındaki durumda
    reddedilir, eski sürümle gönderilen tamamlama "Talep bu arada değişti." alır; hiçbirinde not
    yazılmaz.
- [x] AC-8 — Bütünlük ve eşzamanlılık:
  - Yorum ile geçmiş satırı, çözüm notu ile tamamlama (durum, geçmiş, denetim) aynı işlemde
    yazılır. Biri yazılamazsa hiçbiri yazılmaz.
  - Detay açıldıktan sonra eklenen bir yorum, aynı ekrandan yapılan atamayı ya da durum işlemini
    "Talep bu arada değişti" ile reddettirmez.
- [x] AC-9 — Yorumlar bölümünün durumları Türkçedir:
  - Gönderilirken düğme bekler ve iki kez gönderilmez.
  - Sunucuya ulaşılamazsa Türkçe hata ve yeniden dene; yazılan metin kaybolmaz.
  - Talep artık görülemiyorsa ekran "Talep bulunamadı" gösterir.
  - Metin alanı, Dahili not seçeneği ve Gönder yalnızca klavyeyle kullanılabilir; alan hatası
    alanla ilişkilidir ve okunur.
  - Sonuç ekran okuyucuya duyurulur; odak başarıda başarı bilgisine, hatada yeniden dene düğmesine
    gider; sayfa gövdesine düşmez.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed (`docs/domain.md` yorum ve dahili not kuralları, `docs/security.md` dahili not görünürlüğü)
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 2 (fix-1 review r1, yalnızca test ve doküman; fix-2 VERIFY V-1/V-2, yalnızca test ve doküman) |
| Review findings: real / noise / deferred | 8 / 2 / 0 (round 1: 5 real, round 2: temiz, VERIFY: 2 real + 2 noise, round 3: 1 real) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
