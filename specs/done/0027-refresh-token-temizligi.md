# Spec 0027 — Süresi dolmuş oturum kayıtlarının temizlenmesi

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0027-plan.md`
- Self-critique: done (G1–G4, 2026-12-28, Okan Özkan, önerilerin tamamı ön onayla kabul; spec onayı: Okan Özkan, 2026-12-28, ön onay)

<!-- Ön onay (2026-12-28, Okan Özkan, sohbette): "Tamam 0027 için B-7 olur"; kalıcı kural (2026-12-24): analiz, plan ve
     test önerilerinin tamamı kabul, PR'a kadar hiçbir kapıda durulmaz. Hassas alan (Yetkilendirme: refresh token):
     netleştirme taslağa katlanmadı, ayrı adım olarak yürütüldü; K1–K7 soruları önerileriyle yazıldı ve bu ön onayla
     kayda geçti. PR'da kullanıcıya ayrıca listelenir. -->

## Intent
Her girişte ve her oturum yenilemede (en geç 15 dakikada bir) veritabanına yeni bir oturum kaydı (refresh token)
ekleniyor ve hiçbiri silinmiyor (B-7). Kullanıcı ve kullanım arttıkça tablo sınırsız büyür; yenileme ve parola
değişikliği sorguları yavaşlar, yedekler şişer. Bu spec ile işe yaramaz hâle gelmiş kayıtlar, yani oturumu çoktan
bitmiş olanlar, uygulama içinde düzenli olarak silinir. Başarı: süren hiçbir oturum ve güvenlik kuralı (döndürme,
yeniden kullanım tespiti, parola değişikliğinde öteki oturumların kapanması) etkilenmez; kullanıcı hiçbir fark görmez.
Bildirim temizliği (B-34) ve kişisel veri saklama süreleri (B-2) bu spec'te yok.

Netleştirme kararları (K1–K7, 2026-12-28, Okan Özkan, ön onayla kabul; her biri öneri ve gerekçesiyle):
- K1 — Ne silinir? Oturumunun bitişi (giriş + 7 gün; yenileme bitişi uzatmaz) üzerinden 7 günden fazla geçmiş
  kayıtlar; döndürülmüş, iptal edilmiş ya da hiç kullanılmamış olması fark etmez. Bitmemiş oturumların iptal edilmiş
  ve döndürülmüş kayıtları kalır, çünkü yeniden kullanım tespiti ve parola değişikliğindeki 30 sn tolerans onlara
  bakar. Gerekçe: bitmiş bir oturumun kaydı hiçbir kurala girdi değildir; 7 günlük tampon olası bir olayı geriye dönük
  incelemeye kısa bir pencere bırakır (backlog önerisi).
- K2 — Ne zaman? Uygulamanın içinde, açılıştan 1 dakika sonra ve sonra her 24 saatte bir. Harici zamanlayıcı ya da
  yeni bir kütüphane yok. Gerekçe: günlük birikim küçük; açılış yükünü artırmamak için ilk tur bekler.
- K3 — Veritabanına ulaşılamazsa? Uyarı log'u, uygulama çalışmaya devam eder, sonraki turda yeniden dener. Gerekçe:
  uygulama veritabanı olmadan da açılır (spec 0001, AC-5); temizlik bir yan iştir.
- K4 — Ne kaydedilir? Her tur silinen kayıt sayısını log'a yazar; token değeri, özeti ya da kullanıcı kimliği log'a
  girmez (docs/security.md). Denetim kaydı (AuditLog) tutulmaz: bir kullanıcının eylemi değildir.
- K5 — Kullanıcı ne görür? Hiçbir şey. Silinmiş bir kayıtla yenileme denemesi bugün süresi dolmuş bir kayıtla olduğu
  gibi "oturum süresi doldu" yanıtı alır.
- K6 — Birden çok sunucu? Bugün tek örnek çalışıyor. Silme aynı koşulla tekrarlanabilir; iki örnek aynı anda çalışsa da
  sonuç aynıdır, ek kilit gerekmez.
- K7 — Kapatılabilir mi? Evet, bir ayarla (varsayılan açık). Gerekçe: testler sahte saatle zamanı ileri sardığı için
  test sunucularında temizlik kapalı başlar, onu sınayan testler açar; işletmede bir sorunda yeniden dağıtım
  gerekmeden durdurulabilir.

## Requirements
- R-1 — Oturumunun bitişi üzerinden 7 günden fazla geçmiş oturum kayıtları silinir (K1).
- R-2 — Bitişi üzerinden 7 gün ya da daha az geçmiş kayıtlar ve bitmemiş oturumların bütün kayıtları kalır (K1).
- R-3 — Temizlik açılıştan 1 dakika sonra ve sonra her 24 saatte bir kendiliğinden çalışır; bir ayarla kapatılabilir (K2, K7).
- R-4 — Temizlik başarısız olursa uygulama çalışmaya devam eder ve sonraki turda yeniden denenir (K3).
- R-5 — Her tur silinen kayıt sayısını log'a yazar; gizli bilgi yazmaz (K4).
- R-6 — Oturum kuralları değişmez: döndürme, yeniden kullanımda ailenin iptali, 7 günlük üst sınır, parola
  değişikliğinde öteki oturumların kapanması, çıkış (K5).

## User experience
none — no user interface. Kullanıcı açısından davranış değişmez (K5).

## Constraints & out of scope
- Sensitive area: Yetkilendirme (`docs/domain.md`) — refresh token kayıtları silinir; süren oturumların ve
  yeniden kullanım tespitinin dokunulmadan kaldığı kanıtlanır.
- Yeni dış bağımlılık yok (ADR 0002); harici zamanlayıcı yok (K2).
- Kapsam dışı: bildirim temizliği (B-34), kişisel veri saklama süreleri (B-2), oturum süreleri ve kuralları,
  `FOR UPDATE` kilit testi (B-17).

## Acceptance criteria
- [x] AC-1 — Bitişi üzerinden 7 günden fazla geçmiş kayıtlar silinir: döndürülmüş, iptal edilmiş ve hiç kullanılmamış
  (R-1).
- [x] AC-2 — Sınır: bitişi üzerinden tam 7 gün geçmiş kayıt kalır; bitmemiş oturumların iptal edilmiş ve döndürülmüş
  kayıtları kalır (R-2, G1).
- [x] AC-3 — Temizlikten sonra süren bir oturum yenilenir; aynı oturumun döndürülmüş eski kaydı yeniden kullanılırsa
  bütün oturum yine iptal edilir; parola değişikliği öteki oturumları yine kapatır (R-6).
- [x] AC-4 — Temizlik açılıştan 1 dakika sonra ilk kez, sonra her 24 saatte bir çalışır; ayar kapalıyken hiç
  çalışmaz (R-3).
- [x] AC-5 — Bir tur veritabanı hatasıyla biterse uyarı log'u yazılır, uygulama yanıt vermeye devam eder ve sonraki tur
  yeniden çalışır (R-4).
- [x] AC-6 — Her tur silinen kayıt sayısını log'a yazar; log satırlarında token değeri, özeti ya da kullanıcı kimliği
  yoktur (R-5).
- [x] AC-7 — Silinmiş bir kayıtla yenileme denemesi "oturum süresi doldu" yanıtını alır (K5).

Öz-eleştiri G1–G4 (2026-12-28, Okan Özkan, ön onayla kabul): sınır "7 günden fazla"dır, tam 7 gün kalır (G1); bir
oturumun bütün kayıtları aynı bitişi taşıdığı için bir oturum ya tamamen silinir ya hiç silinmez, yarım zincir kalmaz —
testle kanıtlanır (AC-1, AC-3) (G2); temizlik kullanıcının hesabını, rollerini ya da öteki tablolarını etkilemez (G3);
uygulama kapanırken süren bir tur iptal edilir ve kapanışı bekletmez (G4).

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 2 (review r1 L-1, L-2; review r2 L2-1 — yalnızca test ve belge) |
| Review findings: real / noise / deferred | 3 / 2 / 1 (review: L-1, L-2, L2-1 real; VERIFY: 1 defer → B-46, 2 noise) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (ship anında) |
