# Backlog — deferred findings

Findings a human triaged as **defer**: real, but fixed later by decision (`workflows/feature-development.md`,
step 7). Nothing lands here without that decision; noise is rejected in the triage record, not parked here.

- A criterion moved out at the ship gate (R-08, `→ moved to B-<n>`) lands here too, by the
  human's ship decision; the entry names the spec and criterion.
- One entry per finding, newest last. Delete the entry in the commit of the work that closes it.
- An entry that grows into new behavior becomes a spec (`specs/active/`), not a fix.

<!-- Format (labels stay English):
- **B-<n>** — <finding, one line> — Source: spec <NNNN>, review round <n> (<file:line>) — Severity: <…>
  — Recommendation: <the reviewer's action> — Deferred by: <name>, <YYYY-MM-DD>, <why>
  A decision deferred at bootstrap (its REPORT) uses Source: bootstrap <YYYY-MM-DD>.
-->

- **B-2** — Kişisel veri (KVKK) hassas alanı: gerçek kullanıcı verisine geçilmeden önce
  `docs/domain.md` Sensitive areas'a eklenmeli — Source: bootstrap 2026-11-20 — Severity: Medium
  — Recommendation: gerçek veriye geçiş spec'inden önce eklemek — Deferred by: proje sahibi,
  2026-11-20, ilk aşama demo veriyle çalışıyor
- **B-4** — AC-10 görünür odak için otomatik test yok; kanıt yalnızca `theme.css` `:focus-visible`
  kuralı ve ekran görüntüsü — Source: spec 0001, VERIFY G-2 (frontend/src/styles/theme.css) —
  Severity: Low — Recommendation: `theme-contrast.test.ts` tarzında `:focus-visible` kuralının
  varlığını ve halka/arka plan kontrastını (≥ 3:1) ölçen test — Deferred by: Okan Özkan,
  2026-11-23, SHIP'te ekran görüntüsüyle kanıtlanıyor
  Ek (spec 0008 VERIFY G-1, 2026-12-03): halka/arka plan kontrastını artık `theme-contrast.test.ts` ölçüyor.
  Açık kalan: halkanın ekranda kırpılmadan göründüğünü ve odağın hiçbir karede sayfa gövdesine düşmediğini
  (Taleplerim, `useLayoutEffect`) yakalayan otomatik test yok; jsdom yerleşimi ve boyamayı göremez — kanıt
  bugün repo dışı tarayıcı ölçümü ve ekran görüntüsü
- **B-5** — Kontrast testi renk çifti listesi elle tutuluyor; yeni bir metin/arka plan çifti
  testten kaçabilir — Source: spec 0001, VERIFY G-3 (frontend/src/styles/theme-contrast.test.ts) —
  Severity: Info — Recommendation: review lens'e "yeni renk çifti → listeye ekle" maddesi —
  Deferred by: Okan Özkan, 2026-11-23, bugün hata yok; ilk yeni renk çiftinde ele alınır
- **B-6** — Bulunamadı sayfasında aynı metinle h1 ve h2 "Sayfa bulunamadı" (yinelenen başlık) —
  Source: spec 0001, VERIFY G-6 (frontend/src/app/pages/NotFoundPage.tsx) — Severity: Info —
  Recommendation: EmptyState başlığı bu sayfada başlık rolü taşımasın ya da farklı metin kullansın
  — Deferred by: Okan Özkan, 2026-11-23, üretim kodu değişikliği; sayfalar işlendiğinde ele alınır
- **B-7** — `refresh_token` tablosu temizlenmiyor; her yenileme yeni satır ekliyor — Source: spec 0002,
  review round 1 L-5 (backend/src/Modules/TalepYonetim.Identity/Infrastructure/RefreshTokenStore.cs) —
  Severity: Low — Recommendation: süresi 7 günden fazla geçmiş satırları silen periyodik temizlik —
  Deferred by: Okan Özkan, 2026-11-27, hiçbir kriteri etkilemiyor; üretime geçiş spec'inde ele alınır
- **B-8** — Login girdisi endpoint'te elle doğrulanıyor; docs/security.md FluentValidation ya da
  DataAnnotations diyor — Source: spec 0002, review round 1 I-3
  (backend/src/Modules/TalepYonetim.Identity/Endpoints/AuthEndpoints.cs) — Severity: Info —
  Recommendation: girdi alan bir sonraki uçla birlikte doğrulama mekanizmasına taşımak — Deferred by:
  Okan Özkan, 2026-11-27, doğrulama sunucuda var ve AC-3 karşılanıyor
- **B-9** — Development'taki demo kullanıcı listesinin (`GET /api/auth/demo-users`) 7 kullanıcıyı ve
  çalışan parolayı döndürdüğünü doğrulayan backend testi yok; frontend testi MSW fixture kullanıyor —
  Source: spec 0002, VERIFY F-1 (backend/src/Modules/TalepYonetim.Identity/Endpoints/AuthEndpoints.cs) —
  Severity: Low — Recommendation: Development host'ta "liste 7 kullanıcı döndürür ve her biri dönen
  parolayla giriş yapar" entegrasyon testi — Deferred by: Okan Özkan, 2026-11-30, AC-6 bu commit'te
  gerçek API gözlemiyle kanıtlandı; yalnızca regresyon koruması eksik
- **B-11** — snake_case dönüştürücü iki yerde: `SharedKernel/SnakeCase.cs` ve `IdentityDbContext.ToSnakeCase` —
  Source: spec 0004, review round 1 ek bulgular I-1 (backend/src/Modules/TalepYonetim.Identity/Infrastructure/IdentityDbContext.cs:76)
  — Severity: Info — Recommendation: Identity'yi `SharedKernel.SnakeCase`'e geçirmek — Deferred by: Okan Özkan,
  2026-12-01, davranış aynı; Identity'ye dokunan spec 0005'te kapatılabilir
- **B-13** — `main.tsx` içindeki `scopeCacheToUser` bağlantısını hiçbir test doğrudan korumuyor; testler `renderApp`
  içindeki kopyadan geçiyor — Source: spec 0004, review round 2 I-1 (frontend/src/main.tsx:14) — Severity: Info —
  Recommendation: `QueryClient` oluşturma ve bağlamayı tek fabrikada (`app/queryClient.ts`) toplamak; `main.tsx` ve
  `renderApp` aynı fonksiyonu çağırsın — Deferred by: Okan Özkan, 2026-12-01, bugün doğru çalışıyor; yapı iyileştirmesi
- **B-12** — Alan hatalarının ekran okuyucuya duyurulduğunu (`aria-describedby` hedefinin `role="alert"`
  taşıdığını) assert eden test yok; plan haritası bunu iddia ediyor — Source: spec 0004, VERIFY round 1 G-3
  (frontend/src/features/requests/NewRequestPage.test.tsx) — Severity: Low — Recommendation: Yeni Talep
  formunda dört alanın hata öğesinin `role="alert"` taşıdığını doğrulayan bileşen testi — Deferred by:
  Okan Özkan, 2026-12-01, QA probe testiyle doğrulandı; yalnızca regresyon koruması eksik
- **B-16** — `RemainingLockoutMinutesAsync` `LoginHandler` ve `ChangePasswordHandler`'da birebir kopya —
  Source: spec 0007, review round 1 (backend/src/Modules/TalepYonetim.Identity/Application/ChangePasswordHandler.cs:100)
  — Severity: Info — Recommendation: ortak yardımcıya taşımak — Deferred by: Okan Özkan, 2026-12-02,
  davranış doğru; ayrı bir refactor işi
- **B-17** — `RefreshTokenStore.RevokeOtherSessionsAsync` içindeki `FOR UPDATE` kilidinin (süren bir yenilemenin
  halefini de iptal etme güvencesi) testi yok; kilit kaldırılınca bütün testler yeşil — Source: spec 0007, VERIFY
  round 1, V-1 (backend/src/Modules/TalepYonetim.Identity/Infrastructure/RefreshTokenStore.cs) — Severity: Low
  — Recommendation: eşzamanlı yenileme + parola değişikliği entegrasyon testi (deterministik kilit sırası) —
  Deferred by: Okan Özkan, 2026-12-02, davranış 3 review turunda koddan doğrulandı; güvenilir eşzamanlılık testi ayrı iş
- **B-18** — `ChangePasswordTests` yorum düzeltmeleri: `DecodedStrings` özeti "JSON olmayan gövdede boş" yerine "boş
  gövdede boş" demeli; M-1 yorumu kaçışlamanın encoder ayarına bağlı olduğunu söylemeli — Source: spec 0007, review
  round 5, R5-1 / R5-2 (backend/tests/TalepYonetim.IntegrationTests/ChangePasswordTests.cs:131,144) — Severity: Info
  — Recommendation: dosyaya bir sonraki dokunuşta düzeltmek — Deferred by: Okan Özkan, 2026-12-02, yalnızca yorum;
  ayrı bir review turuna değmez
- **B-19** — `PasswordChangeAuditTests::AChange_WritesExactlyOneEntry_WithoutAnySecret` denetim satırında erişim
  token'ını aramıyor; AC-8'in bu parçası yalnızca dolaylı kanıtlı — Source: spec 0007, VERIFY round 2, V2-1
  (backend/tests/TalepYonetim.IntegrationTests/PasswordChangeAuditTests.cs) — Severity: Info — Recommendation: aranan
  sırlar listesine `access` eklemek — Deferred by: Okan Özkan, 2026-12-02, kayda yalnızca kullanıcı kimliği ve zaman
  yazılıyor; bugün yapısal sızıntı yolu yok
- **B-21** — İşaretli onay kutusunun odak halkası kutunun dolgusuyla aynı renkte; odaklı ve odaksız işaretli kutu
  yalnızca 2 px büyümeyle ayrılıyor (WCAG 1.4.11) — Source: spec 0005, VERIFY round 1, Y-1
  (frontend/src/shared/ui/checkbox.tsx:19) — Severity: Low — Recommendation: `focus-visible:ring-offset-2
  ring-offset-background` eklemek — Deferred by: Okan Özkan, 2026-12-03, kozmetik; boş kutularda halka net, davranış
  doğru
- **B-22** — Düzenleme sayfasında (`/yonetim/kullanicilar/:userId`) yan menüde "Kullanıcı Yönetimi" seçili görünmüyor;
  "Kullanıcı bulunamadı" ekranında aynı metin hem h1 hem h2 — Source: spec 0005, VERIFY round 1, Y-3
  (frontend/src/features/users/UserEditPage.tsx, uygulama kabuğu menüsü) — Severity: Info — Recommendation: menüde alt
  yolları da etkin saymak; bulunamadı ekranında tek başlık — Deferred by: Okan Özkan, 2026-12-03, kabuk/desen konusu,
  spec kriteri değil
- **B-23** — Taleplerim'de 1280×860'ta klavyeyle "Sonraki"ye basılınca sayfa altta kalıyor; odaktaki listenin
  halkasının üst kenarı yapışkan uygulama başlığının (`header.sticky.top-0`, h-14) altına giriyor — Source: spec 0008,
  VERIFY round 1 F-1 (frontend/src/app/AppShell.tsx, frontend/src/features/requests/MyRequestsPage.tsx) — Severity:
  Info — Recommendation: kaydırma alanına başlık yüksekliği kadar `scroll-padding-top` vermek ya da odaklanırken
  listeyi görünür alana kaydırmak — Deferred by: Okan Özkan, 2026-12-03, main'de de aynı; yukarı kaydırınca kenar
  görünüyor, CB-1 karşılanıyor
- **B-24** — Aynı tarayıcıda iki sekme "Parolanızı değiştirin" ekranındayken parola birinde değiştirilirse diğerinin
  bellekteki kullanıcısı token yenilenene (en fazla 15 dk) ya da sayfa yeniden yüklenene kadar `mustChangePassword:
  true` kalır; orada ilk parolayla yeniden deneme "Mevcut parola hatalı." alır ve kilit sayacını artırır — Source: spec
  0006, review round 1, I-1 (frontend/src/features/profile/ForcedPasswordChangePage.tsx:20-27,
  frontend/src/app/RequireAuth.tsx:22-27) — Severity: Info — Recommendation: başarılı değişiklikten sonra mevcut
  BroadcastChannel ile diğer sekmelere "oturumu yenile" sinyali göndermek — Deferred by: Okan Özkan, 2026-12-03, spec
  çoklu sekmeden söz etmiyor; güvenlik açığı değil
- **B-25** — Kullanıcı Yönetimi aramasında (`GET /api/admin/users?search=`) kontrol karakteri (ör. `%00`) doğrulanmıyor;
  PostgreSQL NUL içeren text parametresini reddettiği için Türkçe doğrulama hatası yerine büyük olasılıkla 500 döner —
  Source: spec 0009, review round 1, L-1 (backend/src/Modules/TalepYonetim.Identity/Endpoints/UserAdminEndpoints.cs:35;
  Taleplerim araması fix-1'de düzeltildi) — Severity: Low — Recommendation: aramada yalnızca NUL'u
  `ValidationMessages.InvalidCharacter` ile 400'e çevirmek, diğer karakterleri yazıldığı gibi aramak, ekranda NUL'u
  atmak (Taleplerim'deki `normalizeSearch` gibi) ve bir entegrasyon testiyle kanıtlamak; bütün kontrol karakterlerini
  reddetmek sekmeyle kalıcı alan hatası açar (0009 review round 2 L-1, round 3 I-1) — Deferred by: Okan Özkan,
  2026-12-07, spec 0005'in alanı; spec 0009 kapsamı dışında
- **B-27** — `duringSearchDelay` test yardımcısı (arama gecikmesi penceresinde fake timer + TanStack bildirim
  zamanlayıcısı) iki test dosyasında kopya — Source: B-26 fix review round 1 I-4
  (frontend/src/features/users/UsersPage.test.tsx, frontend/src/features/requests/MyRequestsPage.test.tsx) —
  Severity: Info — Recommendation: yardımcıyı `src/test/` altına taşıyıp iki dosyadan çağırmak — Deferred by:
  Okan Özkan, 2026-12-08, ayrı temizlik işi; bug-fix yalnız kök nedenle ilgili dosyalara dokunur
- **B-32** — İstek sürerken odak sayfa gövdesine düşüyor: devre dışı kalan düğme odağı kaybediyor, Tab menünün başına
  gidiyor; sonuç gelince odak nota ya da "Tekrar dene"ye geçer — Source: spec 0011, review r1 I-5, VERIFY V-2 —
  Severity: Low — Recommendation: Atama (0010) ve İşlem (0011) bölümlerinde birlikte, `aria-disabled` ya da istek
  sürerken bölümün durum alanına odak — Deferred by: Okan Özkan, 2026-12-09, spec 0011 VERIFY triage
- **B-34** — Bildirimler hiç silinmiyor; kullanıcı ve olay sayısı arttıkça bildirim kayıtları sınırsız büyür —
  Source: spec 0015, netleştirme S5 — Severity: Info — Recommendation: okunmuş ve belirli bir süreden eski
  bildirimleri silen periyodik temizlik; süre KVKK (B-2) ve saklama kararıyla birlikte belirlenir — Deferred by:
  Okan Özkan, 2026-12-14, spec 0015 kapsamı dışında
- **B-35** — Bildirim zilinin 60 sn testinde "gizli sekmede sayı sorulmaz" yarısı kırmızıya düşemiyor: kontrol,
  yanıt gelmeden yapılıyor; `refetchIntervalInBackground: true` olsa da test yeşil kalır — Source: spec 0015,
  VERIFY F-1 (frontend/src/features/notifications/NotificationBell.test.tsx) — Severity: Low — Recommendation:
  gizli sekmede 60 sn ilerletip okunmamış sayısı isteklerini sayan bir assert eklemek ve
  `refetchIntervalInBackground: true` kırmasıyla kırmızıya döndüğünü göstermek — Deferred by: Okan Özkan,
  2026-12-15, spec 0015 SHIP; görünür sekmedeki yenileme kanıtlı, hiçbir AC kanıtsız değil
- **B-39** — frontend-test bir `--fast` koşusunda bir kez kırmızı oldu, çıktı kaydedilmedi; düşen test bilinmiyor,
  14 koşuda yeniden üretilemedi (ara sıra düşen bir test olabilir) — Source: spec 0017, review round 4
  (`specs/plans/0017-plan.md`, Build evidence Fix-3) — Severity: Info — Recommendation: frontend-test yeniden
  kırmızı olursa tam çıktıyı kaydet, testi belirle, R-03 ile düzelt; kanıt üst üste 5 yeşil koşu — Deferred by:
  Okan Özkan, 2026-12-18, adı bilinmeyen ve yeniden üretilemeyen bir hata şimdi düzeltilemez
- **B-41** — Üstlenilen talebi personel bırakamıyor; geri vermek yalnızca yöneticinin yeniden atamasıyla oluyor —
  Source: spec 0020, netleştirme S4 — Severity: Info — Recommendation: personelin üstlendiği (ya da kendisine
  atanan) talebi "Birime İletildi"ye geri bırakması için ayrı bir spec; BR-11 ve geçiş tablosu değişir,
  Yetkilendirme hassas alanıdır — Deferred by: Okan Özkan, 2026-12-22, spec 0020 kapsamı dışında
- **B-42** — Personel talebi üstlendiğinde birim yöneticisi bildirim almıyor — Source: spec 0020, netleştirme S5 —
  Severity: Info — Recommendation: üstlenmede birimin aktif BT Birim Yöneticilerine bildirim için ayrı bir spec
  (BR-15'e yeni alıcı) — Deferred by: Okan Özkan, 2026-12-22, spec 0020 kapsamı dışında
- **B-43** — Çift basış testleri sunucu yanıtını sabit 50 ms geciktirmeye dayanıyor; yük altında ikinci basış istek
  bittikten sonra düşebilir ve test ara ara kırmızı olur (`AssignmentSection.test.tsx`, `WorkSection.test.tsx`,
  `CommentsSection.test.tsx`, `slow: true` + `delay(50)`) — Source: spec 0020, fix-1 (`ClaimSection.test.tsx` aynı
  desenle `scripts/check`'te kırmızı oldu, 57587ff ile açık beklemeye geçti); B-39'daki adı bilinmeyen kırmızı da
  bu olabilir — Severity: Low — Recommendation: her testte gecikmeyi testin kendisinin bıraktığı bir beklemeyle
  (`hold` promise) değiştirmek; bileşenlerde 0020'deki "istek bitip detay çizilene dek düğme yeniden etkin" penceresi
  var mı bakmak; kanıt üst üste 5 yeşil tam frontend koşusu — Deferred by: Okan Özkan, 2026-12-23, spec 0020
  kapsamı dışında
