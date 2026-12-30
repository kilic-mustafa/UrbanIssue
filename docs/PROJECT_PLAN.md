# UrbanIssue — Proje Planı ve Teknik Şartname

> **Şehrindeki sorunlar artık tek yerde.** (EN: Urban issues, all in one place.)
> Vatandaşların kentsel sorunları fotoğraf + konum ile bildirdiği, sistemin bildirimi sorumlu kuruma yönlendirdiği ve tüm sürecin tek platformdan takip edildiği web uygulaması.

Bu doküman projenin **tek doğruluk kaynağıdır**. Proje iki kişiyle (Mustafa ve Ertuğrul) geliştirilir; görev dağılımı Bölüm 12'dedir. Claude Code ile geliştirme yapılırken her görevin başında bu dosya okunur ve yalnızca istenen görev uygulanır.

---

## 0. Claude Code için çalışma kuralları

1. **Önce oku:** Her oturumda bu dosyanın tamamını oku. Kod yazmadan önce ilgili görevin (Faz 0, M1…M4, E1…E4) kapsamını ve kabul kriterlerini özetle.
2. **Tek görev:** Yalnızca istenen görevi uygula. Sonraki görevlere ait özellikleri "hazır olsun" diye ekleme.
3. **Sadelik önce gelir:** Bölüm 4'teki mimari ilkelere uy. Listede olmayan bir NuGet paketi, JS kütüphanesi veya tasarım deseni gerekiyorsa önce sor.
4. **Belirsizlikte sor:** Bu dokümanda cevabı olmayan bir iş kuralı çıkarsa varsayım yapıp ilerleme; kısa bir soru sor.
5. **Görev sonunda:**
   - `dotnet build` hatasız ve uyarısız geçmeli.
   - Uygulamayı çalıştırıp görevin kabul kriterlerini **tarayıcıda gerçek kullanıcı akışıyla** doğrula; yalnızca entegrasyon testleriyle yetinme. Yeni her akışta form gönderimini, doğrulama (validasyon) mesajlarını, yönlendirmeleri ve etkileşimleri (menü, zil, dil değiştirme vb.) hata yollarıyla birlikte dene (geçersiz giriş, yanlış şifre, yetkisiz sayfa); telefon genişliğini (375 px) ve 768–991 px aralığını da kontrol et. Bulduğun hataları düzelt, ilgisini test olarak ekle, `dotnet test`'i tekrarla; özette tarayıcıda nelerin denendiğini ve nelerin denenemediğini yaz.
   - Bölüm 12'deki ilgili kutucukları `[x]` yap.
   - Yapılanları, eklenen migration'ları ve varsa sapmaları kısaca özetle.
   - Yeni yazılan her kod için birim/entegrasyon testi yaz; `dotnet test` hatasız geçmeli.
   - Kendi kişisel dalında (`mustafa` / `ertugrul`) anlamlı commit'ler at: İngilizce, tek satır, tamamı küçük harf, en fazla 70 karakter; faz veya görev kodu belirtilebilir (`phase 0: identity and account pages`, `m1: incident creation wizard` gibi). `main` dalına doğrudan yazma; PR açılır (12.0).
   - Görev sonunda yapılanları, oluşturulan dosyaları, çalıştırılan testleri ve sonuçlarını açıkla; **bir sonraki göreve geçmeden kullanıcının onayını bekle.**
6. **Dil:** Projede oluşturulan her şey **İngilizce** yazılır: dosya ve klasör adları, kod, sınıf, tablo ve değişken adları, kod içi yorumlar ve açıklamalar, `README.md`, `CLAUDE.md`, JSON tohum dosyalarındaki anahtarlar, commit ve PR mesajları. Kullanıcıya görünen tüm metinler resource dosyalarından (TR + EN) gelir; View içine sabit Türkçe/İngilizce metin yazma. Tek istisna bu plan dosyasıdır (Türkçe kalır).
7. **Bu dosyayı güncel tut:** Bir karar değişirse önce bu dokümanı güncelle, sonra kodu.
8. **Arayüz referansı:** Bir ekranı yazmadan önce `docs/ui-demo/` içindeki karşılığını aç ve aynı düzeni, bileşenleri ve metinleri kullan (bkz. Bölüm 8.0). Demo ile bu doküman çelişirse iş kuralında **bu doküman**, görünümde **demo** esas alınır; emin değilsen sor.
9. **Sahiplik:** Yalnızca görevin sahibine ait dosyaları değiştir (12.0'daki tablo). Ortak bir dosyada (`Models/`, `AppDbContext`, migration, `Views/Shared/`, ortak servisler, resx, CSS) değişiklik gerekiyorsa dur, gerekçesiyle sor; onaylanırsa ayrı ve küçük bir değişiklik olarak yap.

---

## 1. Proje özeti

### 1.1 Amaç
- Kentsel sorunların bildirilmesini kolaylaştırmak (vatandaşın hangi kurumun sorumlu olduğunu bilmesine gerek yok).
- Vatandaş ile kurumlar arasındaki iletişimi tek platformda toplamak.
- Çözüm sürecini düzenli, şeffaf ve takip edilebilir hale getirmek.

### 1.2 Temel akış
| Adım | Vatandaş ne yapar | Sistem ne yapar |
|---|---|---|
| **Çek** | Sorunu fotoğraflar, konum ve kısa açıklama ekler | Fotoğrafı saklar, konumdan il/ilçe bilgisini çıkarır |
| **Gönder** | Kategoriyi seçip gönderir | Kategori + konum + yol türüne göre sorumlu kurumu bulur ve atar |
| **Çöz** | Durumu takip eder, kurumla mesajlaşır, sonucu puanlar | Durum değişikliklerini kaydeder ve bildirim gönderir |

### 1.3 Sözlük (kod ↔ arayüz)
"Bildirim" kelimesi Türkçede iki anlama geldiği için terimler sabitlenmiştir:

| Kodda | TR arayüz | EN arayüz | Açıklama |
|---|---|---|---|
| `Incident` | **Sorun** (kurum panelinde "Talep") | Issue / Report | Vatandaşın bildirdiği kentsel sorun |
| `Notification` | **Bildirim** | Notification | Uygulama içi uyarı (zil ikonu) |
| `Institution` | Kurum | Institution | Belediye, su idaresi vb. sorumlu kuruluş |
| `Category` | Kategori | Category | Sorun türü |
| `RoutingRule` | Yönlendirme kuralı | Routing rule | Kategori + bölge (+ isteğe bağlı yol türü) → kurum eşlemesi |
| `RoadClass` | Yol türü | Road type | Devlet yolu / Ana cadde / Ara sokak; konumdan otomatik bulunur, vatandaşa gösterilmez |
| `Category.DefaultInstitutionId` | Koordinatör kurum | Fallback institution | Hiçbir kural uymazsa sorunun gittiği kurum |
| `Support` | Destek (yukarı ok) | Support (upvote) | Vatandaşın soruna verdiği "Destekle" işareti |
| `Comment` | Yorum | Comment | Keşfet'te herkese açık yorum |
| `Message` | Mesaj | Message | Vatandaş ↔ kurum arası özel yazışma |

**Durum adları:** Koddaki `IncidentStatus` değerleri arayüzde şöyle gösterilir: `New` → Yeni / New, `UnderReview` → İncelemede / Under review, `InProgress` → İşlemde / In progress, `Solved` → Çözüldü / Solved, `Rejected` → Reddedildi / Rejected. Resource anahtarları enum adlarıyla aynıdır (`Status_UnderReview` …).

### 1.4 İlk sürüm kapsamı dışında (bilerek)
- Yapay zekâ özellikleri (kategori tahmini, mükerrer tespiti) → Bölüm 13
- E-posta gönderimi, e-posta doğrulama, "şifremi unuttum" akışı (e-posta altyapısı gerektirir)
- Gerçek zamanlı mesajlaşma (SignalR), push bildirimleri
- Bulut dosya depolama, görsel yeniden boyutlandırma
- Alt kategoriler, kurum içi departman/personel ataması, dahili notlar
- Native mobil uygulama (responsive web yeterli)
- Ayrı bir REST API / SPA frontend

---

## 2. Roller ve yetkiler

Üç rol vardır (ASP.NET Core Identity rolleri): `Citizen`, `InstitutionUser`, `SuperAdmin`.

| İşlem | Ziyaretçi | Citizen | InstitutionUser | SuperAdmin |
|---|:-:|:-:|:-:|:-:|
| Açılış, SSS, İletişim sayfaları | ✔ | ✔ | ✔ | ✔ |
| Keşfet'i görüntüleme (yalnızca herkese açık sorunlar) | ✔ | ✔ | ✔ | ✔ |
| Kayıt olma (yalnızca vatandaş olarak) | ✔ | – | – | – |
| Sorun bildirme | – | ✔ | – | – |
| Kendi sorunlarını listeleme / takip | – | ✔ | – | – |
| Destekleme, yorum yapma | – | ✔ | – | – |
| Kendi sorununda kurumla mesajlaşma, puan verme | – | ✔ | – | – |
| Kurumuna atanmış talepleri görme / yönetme | – | – | ✔ (yalnız kendi kurumu) | ✔ (tümü) |
| Durum güncelleme, vatandaşla mesajlaşma | – | – | ✔ | ✔ (durum) |
| Talebi başka kuruma aktarma | – | – | ✔ | ✔ |
| Kurum istatistikleri | – | – | ✔ (kendi kurumu) | ✔ (tümü) |
| Kurum, kullanıcı, kategori, kural yönetimi | – | – | – | ✔ |

- Kurum kullanıcılarını **yalnızca SuperAdmin** oluşturur (geçici şifre ile). Kendi kendine kayıt yalnızca vatandaşlar içindir.
- Bir kurum kullanıcısı tam olarak **bir** kuruma bağlıdır (`ApplicationUser.InstitutionId`).

---

## 3. Teknoloji yığını

| Katman | Seçim | Not |
|---|---|---|
| Çalışma zamanı | **.NET 10 (LTS)** | Kasım 2028'e kadar destekli. .NET 11 çıktı ama Npgsql EF 11 henüz RC; paketler en son 10.0.x'e sabit |
| Web | ASP.NET Core MVC + Razor Views (`.cshtml`) | Tek proje, Areas ile paneller |
| Veritabanı | PostgreSQL 16+ | Geliştirmede yerel PostgreSQL 18; veritabanları `urbanissue` ve (testler için) `urbanissue_test` |
| ORM | Entity Framework Core 10 + `Npgsql.EntityFrameworkCore.PostgreSQL` | Code-first, migration'lar |
| Kimlik | ASP.NET Core Identity | Cookie tabanlı oturum, roller |
| Arayüz | Bootstrap 5.3.9 + özel CSS (CSS değişkenleri) + sade JavaScript | Ayrı frontend framework'ü yok. Yerel kopya (`wwwroot/lib/bootstrap`), demodaki dosyalarla aynı |
| İkonlar | Bootstrap Icons 1.13.2 | Yerel kopya (`wwwroot/lib/bootstrap-icons`) |
| Yazı tipi | Plus Jakarta Sans | Google Fonts (CSS ile yüklenir) |
| Harita | Leaflet 1.9.4 + OpenStreetMap karoları | Yerel kopya (`wwwroot/lib/leaflet`, `libman.json`); ısı haritası için `leaflet.heat` 0.2.0 eklentisi de yerel (`wwwroot/lib/leaflet-heat`); 2.0 hâlâ alfa/beta, kullanma. Karolar internetten gelir |
| Adres çözümleme | Nominatim (OSM) reverse geocoding | Tarayıcıdan `fetch`; düşük hacim için yeterli |
| Grafikler | Chart.js | Yalnızca istatistik sayfalarında, CDN |
| Çoklu dil | ASP.NET Core Localization (`.resx`) | TR (varsayılan) + EN |
| Dosya depolama | Yerel disk (`wwwroot/uploads`) | Tek servis sınıfı arkasında |
| Bildirim | Uygulama içi (veritabanı tablosu) | |
| Test | xUnit v3 + `Microsoft.AspNetCore.Mvc.Testing` + `Microsoft.Playwright` (uçtan uca) | Koşucu: Microsoft.Testing.Platform (`global.json`); entegrasyon testleri gerçek PostgreSQL `urbanissue_test` veritabanına karşı çalışır |

**NuGet paketleri (tam liste):**
- `Npgsql.EntityFrameworkCore.PostgreSQL` (10.0.3)
- `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (10.0.15)
- `Microsoft.EntityFrameworkCore.Design` (10.0.15)
- Yalnızca `UrbanIssue.Tests`: `xunit.v3`, `Microsoft.AspNetCore.Mvc.Testing`, `Microsoft.Playwright` (ilk E2E çalıştırmada Chromium indirilir)

Şablonla gelen jQuery ve jQuery Validation sayfalara **yüklenmez** (formlar `novalidate`; istemci doğrulaması `site.js` içindeki sade JS ile, asıl doğrulama sunucuda yapılır). Kendi yazdığımız JavaScript **sade (vanilla) JS + `fetch`** kullanır.

---

## 4. Mimari

### 4.1 Genel yapı
Tek bir ASP.NET Core MVC projesi (**monolit**). Katmanlar proje değil, klasördür:

```
Tarayıcı ──► Controller ──► (Service) ──► AppDbContext ──► PostgreSQL
                 │
                 └──► ViewModel ──► Razor View
```

- **Controller:** İsteği alır, yetkiyi kontrol eder, ViewModel doldurur, View döndürür.
- **Service:** Yalnızca gerçek iş kuralı olan yerlerde (birden fazla tabloya yazan veya birden fazla yerden çağrılan işlemler).
- **AppDbContext:** Doğrudan kullanılır. Basit listeleme/detay sorguları controller içinde `Select` ile ViewModel'e projekte edilebilir.

### 4.2 Mimari ilkeler (yapılacaklar / yapılmayacaklar)

**Kullan:**
- Areas: `Institution` (kurum paneli) ve `Admin` (yönetici paneli). Vatandaş ve herkese açık sayfalar kök `Controllers/` altında.
- Somut servis sınıfları (`IncidentReportService` gibi), `AddScoped` ile kayıt. Her modül kendi servislerini kendi kayıt dosyasında kaydeder (`AddCitizenModule()`, `AddPanelModule()`; bkz. 12.0); `Program.cs` yalnızca bu iki metodu ve ortak servisleri çağırır.
- ViewModel'ler ve elle eşleme (entity'yi doğrudan forma bağlama).
- Data Annotations ile doğrulama (`[Required]`, `[StringLength]` …).
- `async/await` tüm veritabanı çağrılarında.

**Kullanma:**
- Repository / Unit of Work deseni (EF Core zaten bunu sağlıyor)
- CQRS, MediatR, AutoMapper, FluentValidation
- Her servis için arayüz (`IXyzService`) — gerçekten ikinci bir uygulama gerekene kadar yok
- Clean/Onion Architecture, çoklu proje (Domain/Application/Infrastructure)
- Global query filter (veri izolasyonu açık `Where` ile yapılır; bkz. 6.7)
- Mikroservis, mesaj kuyruğu, önbellek sunucusu, arka plan iş kütüphanesi

### 4.3 Servisler

| Servis | Sorumluluk | Sahibi (12.0) |
|---|---|---|
| `RoutingService` | Kategori + il + ilçe + yol türü için sorumlu kurumu bulur; kural yoksa kategorinin koordinatör kurumuna düşer (bkz. 6.2). Sonucu ve kaynağını (`Rule` / `CategoryDefault`) döndürür | Mustafa |
| `IncidentReportService` | Vatandaş tarafı: sorun bildirme (yönlendirme + fotoğraf + geçmiş + bildirim), geri bildirim, destek | Mustafa |
| `IncidentManagementService` | Kurum ve yönetici tarafı: "İncelemede" geçişi, durum değiştirme, aktarma, kurum atama | Ertuğrul |
| `IncidentHistoryService` | Zaman çizelgesine kayıt ekleme (iki taraf da çağırır) | Ortak (iskelet) |
| `PhotoStorageService` | Fotoğraf ve kurum logosu doğrulama, kaydetme, silme (ileride bulut depolamaya geçiş yalnızca bu sınıfı değiştirir) | Ortak (iskelet) |
| `NotificationService` | Bildirim oluşturma, okundu işaretleme, okunmamış sayısı | Ortak (iskelet) |
| `StatsService` | Kurum ve yönetici panelleri için istatistik sorguları | Ertuğrul |

### 4.4 Klasör yapısı

```
UrbanIssue/
├── CLAUDE.md                      # Kısa; bu plana işaret eder (Faz 0'da oluşturulur)
├── docs/
│   ├── PROJECT_PLAN.md            # Bu dosya
│   └── ui-demo/                   # Statik arayüz demosu: görsel referans (bkz. 8.0), uygulamanın parçası değil
├── docker-compose.yml             # Yalnızca PostgreSQL (isteğe bağlı; şu an kullanılmıyor, yerel PostgreSQL var)
├── .gitignore
├── global.json                    # dotnet test için Microsoft.Testing.Platform
├── UrbanIssue.slnx
├── UrbanIssue.Tests/              # xUnit v3: Unit/, Integration/, Infrastructure/
└── UrbanIssue.Web/
    ├── Program.cs
    ├── appsettings.json
    ├── appsettings.Development.json          # git'e girmez (parola); şablon: appsettings.Development.example.json
    ├── Areas/
    │   ├── Institution/
    │   │   ├── Controllers/       # Dashboard, Incidents
    │   │   └── Views/
    │   └── Admin/
    │       ├── Controllers/       # Dashboard, Institutions, InstitutionUsers, Citizens,
    │       │                      # Categories, RoutingRules, Incidents, ContactMessages
    │       └── Views/
    ├── Controllers/               # Home, Account, Profile, Incidents, Explore,
    │                              # Notifications, Lookup
    ├── Data/
    │   ├── AppDbContext.cs
    │   ├── DbSeeder.cs
    │   ├── Seed/                  # cities.json, categories.json, demo-data.json (yalnızca Development örnek verisi)
    │   └── Migrations/
    ├── Models/                    # Entity sınıfları
    │   └── Enums/
    ├── ViewModels/                # Özelliğe göre alt klasörler (Incidents/, Explore/ …)
    ├── Services/                  # + CitizenModule.cs, PanelModule.cs (modül kayıtları)
    ├── Helpers/                   # Küçük yardımcılar: tarih, enum yerelleştirme, claims
    ├── Resources/                 # SharedResource.tr.resx, SharedResource.en.resx
    ├── Views/
    │   ├── Shared/                # _Layout, _AuthLayout, _PanelLayout, partial'lar
    │   ├── Home/ Account/ Profile/ Incidents/ Explore/ Notifications/
    │   └── _ViewImports.cshtml, _ViewStart.cshtml
    └── wwwroot/
        ├── css/                   # theme.css (değişkenler), site.css, panel.css
        ├── js/                    # site.js, incident-wizard.js, map-picker.js,
        │                          # explore.js, panel.js, notifications.js
        ├── img/
        ├── lib/                   # Şablonla gelen bootstrap, jquery
        └── uploads/               # Yüklenen fotoğraflar ve kurum logoları (git'e girmez)
```

---

## 5. Veri modeli

Genel kurallar:
- Birincil anahtarlar `int` (Identity kullanıcıları hariç: varsayılan `string` Id).
- Tüm tarihler **UTC** saklanır (`DateTime.UtcNow`); Npgsql `timestamp with time zone` için bunu zorunlu tutar. Gösterimde `Europe/Istanbul` saatine çevrilir (tek bir helper).
- Silme davranışı: bir `Incident` silinince fotoğraf, geçmiş, mesaj, yorum, destek ve bildirim kayıtları **cascade** silinir. Diğer ilişkilerde `Restrict`.
- Kurum, kategori ve kullanıcılar silinmez; `IsActive = false` yapılır.

### 5.1 Tablolar

**ApplicationUser** (`IdentityUser`'dan türer → `AspNetUsers`)
| Alan | Tip | Not |
|---|---|---|
| FullName | string(100) | Zorunlu |
| InstitutionId | int? | Yalnızca kurum kullanıcılarında dolu |
| PreferredLanguage | string(5) | `tr` / `en`, varsayılan `tr` |
| IsActive | bool | Pasif kullanıcı giriş yapamaz |
| CreatedAt | DateTime | |

**Institution**
| Alan | Tip | Not |
|---|---|---|
| Id | int | |
| Name | string(150) | Zorunlu, benzersiz |
| Description | string(500)? | |
| ContactEmail, ContactPhone | string? | |
| LogoPath | string? | Yöneticinin yüklediği logo (bkz. 6.8). Boşsa arayüzde kurum adının baş harfleri gösterilir |
| IsActive | bool | |
| CreatedAt | DateTime | |

**City** — `Id`, `Name`
**District** — `Id`, `CityId`, `Name`

**Category**
| Alan | Tip | Not |
|---|---|---|
| Id | int | |
| NameTr, NameEn | string(80) | İki dilde ad (içerik çevirisi için en basit yol) |
| Icon | string(50) | Bootstrap Icons sınıfı, ör. `bi-trash3` |
| ColorKey | string(20) | Tema renk anahtarı: `blue`, `coral`, `sun`, `mint`, `violet` |
| SortOrder | int | |
| DefaultInstitutionId | int? | **Koordinatör kurum.** Hiçbir yönlendirme kuralı uymazsa sorun bu kuruma gider (bkz. 6.2). `null` = yönetici kuyruğu. FK → Institution (`Restrict`) |
| IsActive | bool | |

**RoutingRule** — kurumların sorumluluk alanını ve yönlendirmeyi **tek tabloda** tanımlar
| Alan | Tip | Not |
|---|---|---|
| Id | int | |
| CategoryId | int | |
| CityId | int | |
| DistrictId | int? | `null` = ilin tamamı |
| RoadClass | RoadClass? | `null` = tüm yol türleri. Dolu ise kural yalnızca o tür yoldaki sorunlara uygulanır |
| InstitutionId | int | |
| CreatedAt | DateTime | |

Aynı `(CategoryId, CityId, DistrictId, RoadClass)` dörtlüsü için yalnızca bir kural olabilir. Kontrol **kayıt öncesi kodda** yapılır; veritabanında da `NULLS NOT DISTINCT` benzersiz indeks bu dört sütunu kapsar.

**Incident**
| Alan | Tip | Not |
|---|---|---|
| Id | int | Arayüzde takip numarası olarak `#1042` biçiminde gösterilir |
| CitizenId | string | FK → AspNetUsers |
| CategoryId | int | |
| InstitutionId | int? | `null` = kural bulunamadı, yönetici kuyruğunda |
| Description | string(3000) | Zorunlu |
| Latitude, Longitude | double | |
| Address | string(300) | Reverse geocoding sonucu, kullanıcı düzeltebilir |
| CityId | int | |
| DistrictId | int | |
| RoadClass | RoadClass? | Konumdan otomatik bulunan yol türü (bkz. 6.9). Vatandaşa gösterilmez; kurum panelinde yalnızca kategorinin yol türüne bağlı kuralı varsa görünür. `null` = belirlenemedi |
| RoutedVia | RoutingSource? | Kurumun nasıl bulunduğu: `Rule` veya `CategoryDefault`. `null` = atanamadı / yönetici atadı |
| IsPublic | bool | Keşfet'te görünür mü |
| Status | IncidentStatus | |
| CreatedAt, UpdatedAt | DateTime | |
| SolvedAt | DateTime? | |
| Rating | int? | 1–5, yalnızca `Solved` sonrası |
| FeedbackComment | string(500)? | |
| FeedbackAt | DateTime? | |

İndeksler: `(InstitutionId, Status)`, `CitizenId`, `(IsPublic, CreatedAt)`, `(CityId, DistrictId)`.

**IncidentPhoto** — `Id`, `IncidentId`, `FilePath`, `Type` (`Before` / `After`), `CreatedAt`
- `Before`: vatandaşın eklediği fotoğraflar. `After`: kurumun çözüm sırasında eklediği fotoğraf.

**IncidentHistory** — zaman çizelgesinin kaynağı
| Alan | Tip | Not |
|---|---|---|
| Id | int | |
| IncidentId | int | |
| Type | HistoryType | `Created`, `StatusChanged`, `Transferred` |
| OldStatus, NewStatus | IncidentStatus? | |
| FromInstitutionId, ToInstitutionId | int? | Aktarmalarda. `Created` kaydında yalnızca `ToInstitutionId` dolu olur (sorunun ilk gönderildiği kurum; `null` = yönetici kuyruğu). Zaman çizelgesindeki "{kurum} kurumuna iletildi" satırı buradan üretilir |
| Note | string(500)? | Vatandaşa görünür açıklama |
| UserId | string | İşlemi yapan |
| CreatedAt | DateTime | |

**Message** — `Id`, `IncidentId`, `SenderId`, `IsFromInstitution` (bool), `Body` (string 1000), `CreatedAt`
**Comment** — `Id`, `IncidentId`, `UserId`, `Body` (string 500), `CreatedAt`
**Support** — bileşik anahtar `(IncidentId, UserId)`, `CreatedAt`

**Notification**
| Alan | Tip | Not |
|---|---|---|
| Id | int | |
| UserId | string | Alıcı |
| Type | NotificationType | |
| IncidentId | int? | |
| Status | IncidentStatus? | Yalnızca `StatusChanged` bildiriminde: bildirimin duyurduğu durum (olay anındaki); diğer türlerde ve eski kayıtlarda null |
| IsRead | bool | |
| CreatedAt | DateTime | |

Bildirim metni veritabanında **saklanmaz**; `Type` + sorunun kategorisi kullanılarak gösterim anında kullanıcının diline göre resource'tan üretilir. Durum değişikliği bildirimi **olay anındaki durumu** söyler (`Status` alanı; sorun sonra başka duruma geçse de eski bildirim eski durumu söyler); `Status` boşsa (eski kayıt) sorunun güncel durumu kullanılır.

**ContactMessage** — `Id`, `Name`, `Email`, `Subject`, `Body`, `IsRead`, `CreatedAt`

### 5.2 Enum'lar

```csharp
public enum IncidentStatus { New = 0, UnderReview = 1, InProgress = 2, Solved = 3, Rejected = 4 }   // UnderReview = "İncelemede"
public enum RoadClass { State = 0, Main = 1, Local = 2 }   // Devlet yolu, Ana cadde / bulvar, Ara sokak
public enum RoutingSource { Rule = 0, CategoryDefault = 1 }
public enum HistoryType { Created = 0, StatusChanged = 1, Transferred = 2 }
public enum PhotoType { Before = 0, After = 1 }
public enum NotificationType
{
    IncidentAssigned = 0,   // kuruma yeni talep geldi
    StatusChanged = 1,      // vatandaşa: durum güncellendi
    Transferred = 2,        // vatandaşa ve yeni kuruma
    NewMessage = 3,
    NewComment = 4,         // sorun sahibine
    SupportedIncidentSolved = 5   // desteklediği sorun çözülünce destekleyenlere (sorun sahibi hariç; 6.5.1)
}
```

### 5.3 İlişki özeti

```
Institution 1─* ApplicationUser (kurum kullanıcıları)
Institution 1─* RoutingRule *─1 Category
Category *─0..1 Institution (DefaultInstitutionId, koordinatör kurum)
City 1─* District
Incident *─1 ApplicationUser (Citizen)   Incident *─1 Category
Incident *─0..1 Institution              Incident *─1 City, District
Incident 1─* IncidentPhoto | IncidentHistory | Message | Comment | Support | Notification
```

---

## 6. İş kuralları

### 6.1 Durum akışı

```
New ──(kurum ilk kez açar, otomatik)──► UnderReview ──► InProgress ──► Solved
  │                                        │            │            │
  └────────────────────────────────────────┴────────────┴──► Rejected
                       Solved / Rejected ──(yeniden aç)──► InProgress
```

- `New → UnderReview` (arayüzde **"İncelemede"**): Kurum kullanıcısı detay sayfasını ilk açtığında otomatik olur, geçmişe "Kurum talebi incelemeye aldı" olarak yazılır ve vatandaşa bildirim gider.
- Kurum kullanıcısı durumu `InProgress`, `Solved` veya `Rejected` yapabilir. `Rejected` için **not zorunludur**; diğerlerinde isteğe bağlıdır.
- `Solved` yapılırken isteğe bağlı bir "sonra" fotoğrafı eklenebilir; `SolvedAt` doldurulur.
- Her değişiklik `IncidentHistory`'ye yazılır ve vatandaşa bildirim gider.
- Vatandaş gönderdikten sonra sorunu düzenleyemez; ek bilgiyi mesajla iletir.

### 6.2 Yönlendirme (v1: kural tabanlı, yapay zekâ yok)

Neden yol türü: Aynı kategorideki bir sorunla (ör. yol çukuru) yolun türüne göre farklı kurumlar ilgilenir. Devlet yolunda Karayolları, ana caddede Büyükşehir, ara sokakta ilçe belediyesi.

1. Vatandaş kategoriyi kendisi seçer. İl/ilçe ve **yol türü** konumdan otomatik gelir (bkz. 6.9). Yol türü vatandaşa sorulmaz ve gösterilmez.
2. `RoutingService` önce sorunun kategorisine ve konumuna **uyan** kuralların hepsini bulur. Bir kural şu üç şartı birlikte sağlıyorsa uyar:
   - kategori aynı
   - ilçe aynı **ya da** kural ilin tamamı için yazılmış
   - yol türü aynı **ya da** kural tüm yol türleri için yazılmış
3. Birden fazla kural uyuyorsa **en özel** olan kazanır. Bunun için tek tek "önce şuna bak, yoksa buna bak" diye sorgu yapılmaz; uyan kurallar şu sırayla dizilip ilki alınır:
   1. yol türü + ilçe
   2. yol türü + il
   3. ilçe
   4. il
   - Yol türü belirtilmiş bir kural, ilçe belirtilmiş genel kuraldan daha özeldir. Çünkü aynı ilçede farklı yollarla farklı kurumlar ilgilenir.
   - Örnek, Yunusemre'de "Yol ve Çukur". Uyan kurallar: "Manisa (tümü) → Büyükşehir", "Manisa (tümü), Devlet yolu → Karayolları", "Yunusemre, Ara sokak → Yunusemre Belediyesi".

     | Çukurun olduğu yer | Uyan kurallar | Kazanan |
     |---|---|---|
     | Ara sokak | Büyükşehir (il), Yunusemre (yol türü + ilçe) | Yunusemre Belediyesi |
     | Devlet yolu | Büyükşehir (il), Karayolları (yol türü + il) | Karayolları |
     | Ana cadde | yalnızca Büyükşehir (il) | Büyükşehir |
     | Yol türü bulunamadı | yalnızca Büyükşehir (il) | Büyükşehir |

4. Hiçbir kural uymazsa kategorinin **koordinatör kurumu** (`Category.DefaultInstitutionId`) atanır (`RoutedVia = CategoryDefault`). Koordinatör kurum gerekirse talebi doğru kuruma aktarır (6.3); bunun için ek bir rol veya yetki yoktur.
5. Koordinatör kurum da yoksa (veya pasifse) `InstitutionId = null` kalır. Sorun yönetici panelindeki **"Atanmamış"** kuyruğuna düşer ve yöneticilere bildirim gider.

```csharp
var rule = await _db.RoutingRules
    .Where(r => r.CategoryId == categoryId
             && r.CityId == cityId
             && (r.DistrictId == districtId || r.DistrictId == null)
             && (r.RoadClass == null || r.RoadClass == roadClass)   // roadClass null ise yalnız genel kurallar uyar
             && r.Institution.IsActive)
    .OrderByDescending(r => r.RoadClass != null)    // yol türü kuralı önce
    .ThenByDescending(r => r.DistrictId != null)    // sonra ilçe kuralı
    .FirstOrDefaultAsync();
// rule yoksa: category.DefaultInstitution (aktifse) → RoutedVia = CategoryDefault; o da yoksa null
```

- Sihirbazın onay adımı sorumlu kurumu gösterir (`/Lookup/ResolveInstitution`). Koordinatör kuruma gidecekse "Bu konum için özel bir kural yok; sorun kategorinin koordinatör kurumuna iletilecek…" açıklaması da gösterilir.
- Zaman çizelgesindeki ilk kayıt "{kurum} kurumuna iletildi" der. Koordinatör kurumdan geldiyse "· koordinatör kurum olarak" eki gelir.

**Sorumluluk alanı = kuralların kurum bazlı görünümü.** Yönetici bir kurumun sayfasında "İl + (ilçe) + (yol türü) + bir veya birden çok kategori" seçer; sistem her kategori için bir `RoutingRule` satırı oluşturur. Çakışan kural varsa hangi kuruma ait olduğu belirtilerek hata gösterilir. Yol türü alanının altında açıklama bulunur: "Yol türü seçilirse kural yalnızca o tür yollardaki sorunlara uygulanır ve aynı bölgedeki genel kuraldan önce gelir."

### 6.3 Aktarma
- Kurum kullanıcısı yanlış gelen talebi başka bir aktif kuruma aktarabilir; **not zorunludur**.
- Sonuç: `InstitutionId` = hedef kurum, `Status = New`, geçmişe `Transferred` kaydı, vatandaşa ve hedef kurumun kullanıcılarına bildirim.
- Aktaran kurum talebe artık erişemez. Mesaj geçmişi talebe aittir; yeni kurum görebilir.

### 6.4 Görünürlük (herkese açık / özel)
- Vatandaş oluştururken seçer; varsayılan **herkese açık**.
- **Özel** sorunu yalnızca sahibi, atanmış kurum ve yönetici görür. Başka biri URL ile erişirse `404`.
- Keşfet'te herkese açık sorunlar için gösterilenler: kategori, açıklama, fotoğraflar, konum, durum, durum geçmişi (**notlar hariç**), destek sayısı, yorumlar. Bildiren kişi "Ad S." biçiminde gösterilir; e-posta/telefon asla gösterilmez.
- Mesajlar hiçbir zaman herkese açık değildir.

### 6.5 Keşfet, destek, yorum
- Keşfet'i giriş yapmamış ziyaretçiler de görebilir (salt okunur).
- Destek: giriş yapmış vatandaş (**kendi sorunu dahil**), **kapanmamış** (`Solved` veya `Rejected` olmayan) herkese açık soruna bir kez destek verebilir; tekrar tıklarsa geri alır.
  - Kapanmış sorunda düğme ve sayı görünür ama tıklanamaz; üzerine gelince "Bu sorun kapandı; artık destek verilemez." yazar (`Detail_SupportClosed`). Ok ikonu yerine kilit ikonu gösterilir; detay sayfasındaki destek düğmesi devre dışı olur ve "Destek kapandı" yazar (`Detail_SupportClosedBtn`). Uyarı, giriş kontrolünden önce gösterilir; ziyaretçi de giriş sayfasına yönlendirilmeden aynı uyarıyı görür. Daha önce verilmiş destekler sayıda kalır; geri alma da yapılamaz.
  - Kural sunucuda da uygulanır: `IncidentReportService` kapanmış soruna gelen destek isteğini reddeder (yalnızca arayüzde gizlemek yetmez).
  - Arayüzde Reddit tarzı **yukarı ok + sayı** hapı olarak gösterilir (kalp/beğeni değil). Desteklenmişse hap dolu renkte görünür.
  - Kartlarda ve detayda aynı bileşen kullanılır; tıklanınca sayfa yenilenmez.
- Yorum: giriş yapmış vatandaşlar herkese açık sorunlara yorum yazabilir. Vatandaş kendi yorumunu, yönetici her yorumu silebilir.
- **Sekmeler (demoda `#explore`):** Keşfet iki sekmeli açılır. **Aktif** (varsayılan): yalnızca açık sorunlar (`New`, `UnderReview`, `InProgress`). **Çözülenler**: yalnızca `Solved`, başarı hikâyelerini gösterir; sıralama seçicisi yoktur, sabit olarak en son çözülen (`SolvedAt`) üstte. `Rejected` sorunlar iki sekmede de listelenmez (doğrudan bağlantıyla açılır).
- Filtreler: il/ilçe, kategori (durum filtresinin yerini sekmeler alır). Telefonda filtreler küçük ve iki satırdadır: üstte Akış/Harita ile Aktif/Çözülenler yan yana, altta ilçe, kategori ve sıralama seçicileri tek satırda.
- Sıralama (yalnızca Aktif sekmesinde bir seçici vardır; seçenekler bu sırayla): **En yeni (varsayılan)** / **En çok desteklenen** (eşitlikte en yeni üstte). Ziyaretçiye ayrı bir "Desteklemek için giriş yap" düğmesi gösterilmez (destek düğmesi girişe yönlendirir). Telefonda filtreler küçük ve iki sütunlu durur (sabit Manisa şehir kutusu gizlenir).
- Görünümler: akış (kartlar, "Daha fazla yükle") ve harita. Filtre satırında **Aktif / Çözülenler** sekmeleri Akış / Harita anahtarının hemen sağındadır. Harita görünümünde satırın en sağında **İşaretçiler / Yoğunluk** anahtarı vardır (yoğunluk = ısı haritası, `leaflet-heat`; her sorun bir kez sayılır, açıklama haritanın altındadır; seçim tarayıcıda hatırlanır).
- Akış sayfa başına **12 kart** yükler. 12, ızgaranın 1/2/3/4 sütunlu hallerine tam bölündüğü için "Daha fazla yükle" düğmesinin üstündeki satır her ekran genişliğinde dolu kalır (Bölüm 10'daki 20 kayıt kuralının istisnası).

#### 6.5.1 Desteğin amacı: mükerrer önleme, önceliklendirme, bildirim
Destek tek bir veridir (`Support`). Sayı Keşfet'te, sihirbazdaki uyarıda, sorun detayında, kurum panelinde ve yönetici panelinde **aynı kayıttan** okunur; bir yerde verilen destek her yerde görünür. Desteğin üç işi vardır:
1. **Mükerrer bildirimi önler (sihirbaz).** 4. adımda kategori seçilince (konum 3. adımda belli) yakındaki benzer sorunlar sorgulanır:
   - **Ölçüt:** konuma **150 m** içinde, **aynı kategoride**, **açık** (`Solved` / `Rejected` değil) ve **herkese açık** (`IsPublic`) sorunlar. Vatandaşın kendi sorunları hariçtir (kendi sorununu destekleyemez); özel sorunlar gösterilmez (varlığı sızdırılmaz). Mesafe, enlem/boylam sınırlayıcı kutusu + Haversine ile hesaplanır; yapay zekâ ve PostGIS gerekmez. Uzaklığa göre en yakın **3** sorun gösterilir.
   - **Uyarı kartı:** "Bu sorun zaten bildirilmiş olabilir". Her sorun için kapak fotoğrafı, açıklamanın ilk satırı, adres, uzaklık, durum rozeti ve destek sayısı. İki eylem: **Destekle** (tek tık, `_SupportButton`) ve **"Hayır, farklı bir sorun"** (uyarıyı kapatır, forma devam eder). Uyarı engelleyici değildir; kategori değişirse yeniden sorgulanır; sonuç yoksa hiç gösterilmez.
   - **Destekle'ye basılınca:** destek kaydedilir (6.5 kuralları), sihirbaz yeni sorun açmadan "Desteğin kaydedildi" ekranıyla biter ve sorunun Keşfet sayfasına bağlantı verir.
   - **Uç nokta:** `GET /Lookup/NearbyIncidents?lat=&lng=&categoryId=` (JSON, Citizen). Mantık `IncidentReportService.FindNearbyAsync` içindedir.
   - **Kurum için sonuç:** aynı çukur için 10 ayrı kayıt yerine tek kayıt ve "10 kişi etkileniyor" bilgisi (destek sayısı) düşer.
2. **Kurumun iş sırasını belirler.** Kurum ve yönetici panelindeki talep listelerinde **Destek** sütunu bulunur ve filtre satırının başında **Aktif / Kapananlar** sekmesi vardır. **Aktif** sekmesinde yalnızca **açık** sorunlar (`New`, `UnderReview`, `InProgress`) listelenir ve bir sıralama seçicisi yer alır: **En öncelikli** (varsayılan; destek sayısı çoktan aza, eşitse en yeni üstte) / **En yeni**. **Kapananlar** sekmesi `Solved` ve `Rejected` sorunları listeler, her zaman en yeni önce sıralanır (sıralama seçicisi yoktur). Durum filtresi seçili sekmenin durumlarını sunar. Talep detayındaki "Destek" satırında yalnızca destek sayısı hapı görünür (yanında açıklama yazısı yoktur).
3. **Çözümde destekleyenleri bilgilendirir.** Bir sorun `Solved` yapılınca (kurum de olsa yönetici de olsa), destek verenlere `SupportedIncidentSolved` bildirimi gider ("Desteklediğin sorun çözüldü"; sorun sahibi hariç, kişi başına bir kez). Tıklayınca sorunun herkese açık Keşfet sayfasına gider. Bildirim, durum değişikliğiyle aynı `SaveChangesAsync` çağrısında eklenir (Faz 0 notlarındaki atomik kural).

### 6.6 Mesajlaşma, bildirim, geri bildirim
- Mesajlaşma sorun bazlıdır: sorun sahibi vatandaş ↔ atanmış kurumun kullanıcıları. Sayfa yenileme veya basit `fetch` ile çalışır (gerçek zamanlı değil). **Vatandaş tarafında ayrı bir "Mesajlar" sayfası vardır**: yalnızca **en az bir mesaj atılmış** (kuruma atanmış) sorunlar listelenir — mesajı olmayan sorun listede görünmez; ilk mesaj, sorun detay sayfasındaki "Kuruma mesaj gönder" düğmesinden açılan yazışma ekranından atılır ve sorun o andan sonra listeye girer (kurum tarafındaki Mesajlar listesi de aynıdır). Biri seçilince o sorunun sorumlu kurumuyla yazışılır; sohbeti açmak o sorunun okunmamış `NewMessage` bildirimlerini okundu yapar. Sorun detay sayfasında mesajlaşma **yoktur**. Çözülmüş veya reddedilmiş sorunlara yeni mesaj yazılamaz (sunucu da reddeder); kapanmış sorunlar da yazışması varsa listede "Kapanan sorunlar" başlığı altında görünür ve yazışma yalnızca okunabilir (yazma alanı yerine "Bu sorun kapandı; yazışma yalnızca okunabilir." notu).
- Geri bildirim: `Solved` olan sorun için sahibi bir kez 1–5 puan ve isteğe bağlı yorum verir.

| Olay | Bildirim alan |
|---|---|
| Sorun oluşturuldu ve kuruma atandı | Kurumun tüm aktif kullanıcıları |
| Sorun atanamadı | Tüm SuperAdmin'ler |
| Durum değişti | Sorun sahibi |
| Sorun `Solved` oldu | Ayrıca **destek verenler** (sorun sahibi hariç, tür `SupportedIncidentSolved`; 6.5.1) |
| Aktarıldı | Sorun sahibi + hedef kurumun kullanıcıları |
| Yönetici kurum atadı / değiştirdi | Sorun sahibi + atanan kurumun kullanıcıları (geçmişe `Transferred` olarak yazılır) |
| Kurumdan mesaj | Sorun sahibi |
| Vatandaştan mesaj | Kurumun kullanıcıları |
| Yeni yorum | Sorun sahibi (kendi yorumu değilse) |

Navbar'daki zil ikonu okunmamış sayısını gösterir (sayfa yüklenince + 60 sn'de bir `fetch`). Bildirime tıklanınca okundu işaretlenir ve kullanıcının rolüne göre doğru detay sayfasına yönlendirilir.

### 6.7 Kurumlar arası veri izolasyonu (kritik)
- Girişte kullanıcının `InstitutionId` değeri **claim** olarak eklenir (özel `UserClaimsPrincipalFactory`).
- `Institution` alanındaki tüm controller'lar `InstitutionBaseController`'dan türer; bu sınıf `CurrentInstitutionId` özelliğini claim'den okur.
- **Kural:** Kurum panelindeki her `Incident` sorgusu `Where(i => i.InstitutionId == CurrentInstitutionId)` içerir. Kurum kimliği **asla** formdan, query string'den veya route'tan alınmaz.
- Kimliği verilen kayıt başka kuruma aitse `NotFound()` döner (`Forbid` değil; kaydın varlığı sızdırılmaz).
- Aynı ilke vatandaş tarafında: `Where(i => i.CitizenId == currentUserId)`.

### 6.8 Fotoğraflar
- Sorun başına **en az 1, en fazla 4** fotoğraf; her biri en çok **5 MB**.
- İzin verilen türler: `.jpg`, `.jpeg`, `.png`, `.webp` (uzantı + content-type birlikte kontrol edilir).
- Kayıt yolu: `wwwroot/uploads/incidents/{yyyy}/{MM}/{guid}{uzantı}`. Kullanıcının gönderdiği dosya adı **hiçbir zaman** kullanılmaz.
- Bilinçli v1 tercihi: dosyalar statik sunulur; özel sorunların fotoğrafları tahmin edilemez GUID adıyla korunur. İleride yetki kontrollü bir action üzerinden sunuma geçilebilir.
- **Kurum logosu:** Yönetici, kurum formundan tek bir logo yükler.
  - Kurallar fotoğraflarla aynı: `.jpg/.jpeg/.png/.webp`, en çok 5 MB, uzantı + content-type kontrolü.
  - Kayıt yolu `wwwroot/uploads/logos/{guid}{uzantı}`. Logo değişince eski dosya silinir; "Logoyu kaldır" ile boşaltılabilir.
  - Logo, kurum panelinin üst barında (bağlam alanında), kurum listelerinde ve vatandaşın gördüğü kurum adlarının yanında arka plansız, `object-fit: contain` ile gösterilir.
  - Logo yoksa kurum adının baş harfleri renkli bir kutuda gösterilir.

### 6.9 Konum
- Leaflet haritasında sürüklenebilir işaretçi. "Konumumu kullan" düğmesi `navigator.geolocation` kullanır (yalnızca HTTPS veya `localhost`'ta çalışır).
- İşaretçi bırakılınca Nominatim reverse geocoding ile adres alınır; dönen il/ilçe adı açılır listelerdeki seçeneklerle eşleştirilir. Eşleşmezse kullanıcı il/ilçeyi elle seçer.
- İl ve ilçe zorunludur (yönlendirme bunlara dayanır).
- **Yol türü (otomatik, vatandaşa gösterilmez):** Aynı Nominatim reverse geocoding yanıtındaki en yakın yolun OSM türünden (`category=highway`, `type`) ve varsa yol numarasından (`ref`) çıkarılır. Eşleme tek bir helper'da (`RoadClassHelper`) tutulur:
  - `motorway`, `trunk` veya `D-`/`O-` ile başlayan `ref` → `State` (devlet yolu)
  - `primary`, `secondary`, `tertiary` → `Main` (ana cadde / bulvar)
  - `residential`, `unclassified`, `living_street`, `service`, `pedestrian` → `Local` (ara sokak)
  - Belirlenemezse `null`; bu durumda yalnızca yol türü belirtilmemiş genel kurallar uygulanır.
  - Değer formda gizli alanla gönderilir, sunucuda enum olarak doğrulanır.
  - Vatandaş yol türünü göremez ve değiştiremez. Sihirbazda ve özet ekranında yol türü alanı **yoktur**.
- **Hizmet bölgesi:** Haritalar varsayılan olarak Manisa merkezine odaklanır (yaklaşık `38.614, 27.429`, yakınlaştırma 12). Başlangıç konumu ve yakınlaştırma `appsettings.json` → `Map:DefaultLat / DefaultLng / DefaultZoom` değerlerinden okunur.
- **Manisa dışı:** Seçilen konumun ili `City` tablosunda yoksa (ör. İzmir'de bir nokta) form ilerlemez ve "UrbanIssue şu anda yalnızca Manisa'da hizmet veriyor" uyarısı gösterilir. Kontrol hem istemcide hem sunucuda yapılır; metin sabit yazılmaz, kayıtlı il adlarından üretilir. **Sunucu kontrolü:** gönderilen ilçe, gönderilen ile ait olmalıdır ve koordinat `appsettings.json` → `Map:Bounds` (`MinLat / MaxLat / MinLng / MaxLng`) ile tanımlı Manisa sınır kutusunun içinde kalmalıdır; aksi hâlde sorun kaydedilmez. Veritabanında ilçe sınırı tutulmaz, kutu yaklaşıktır.

---

## 7. Rotalar ve uç noktalar

Ayrı bir REST API yoktur. Uygulama klasik MVC rotaları (`{area}/{controller}/{action}/{id?}`) ve harita/etkileşim için birkaç **JSON döndüren action** kullanır. Tüm `POST` istekleri anti-forgery token doğrular.

### 7.1 Herkese açık ve vatandaş

| Yöntem | Rota | Açıklama | Yetki |
|---|---|---|---|
| GET | `/` | Açılış sayfası (slogan: "Şehrindeki sorunlar artık tek yerde.") | Herkes |
| GET | `/Home/Faq` | SSS | Herkes |
| GET/POST | `/Home/Contact` | İletişim formu + yanında e-posta kartı ("Her türlü soru ve öneriniz için e-posta adresimizden bize ulaşabilirsiniz.", adres `appsettings.json` → `Contact:Email`) | Herkes |
| POST | `/Home/SetLanguage` | Dil çerezi ayarla | Herkes |
| GET/POST | `/Account/Register` | Vatandaş kaydı | Ziyaretçi |
| GET/POST | `/Account/Login` | Giriş (role göre yönlendirir) | Ziyaretçi |
| POST | `/Account/Logout` | Çıkış | Giriş yapmış |
| GET/POST | `/Profile` | Ad, telefon, dil | Giriş yapmış |
| GET/POST | `/Profile/ChangePassword` | Şifre değiştir | Giriş yapmış |
| GET | `/Incidents?status=&page=` | Sorunlar (durum filtresi, sayfa başına 10) | Citizen |
| GET/POST | `/Incidents/Create` | Çok adımlı form | Citizen |
| GET | `/Incidents/Created/{id}` | "Gönderildi" ekranı | Citizen (sahibi) |
| GET | `/Incidents/Details/{id}` | Detay: yan yana Önce/Sonra fotoğrafları (üstlerinde bilgi yok), eylemler (kendi sayfada sayfa sonunda Kuruma mesaj gönder + Keşfet'te gör; Keşfet detayında fotoğrafların altında Destekle ve Paylaş, gövdenin en altında Sorunuma git), sekmeler (Detaylı bakış · Yorumlar · Durum geçmişi) | Citizen (sahibi) |
| GET | `/Messages` | Mesajlar: aktif sorunların listesi (en son hareket üstte, okunmamış işaretli); masaüstünde yanında seçili sohbet | Citizen |
| GET | `/Messages/Thread/{id}` | Seçilen sorunun sohbeti; kapanmış sorunda salt okunur (sahibi değilse, kurum yoksa veya kapanmış sorunda hiç mesaj yoksa 404) | Citizen (sahibi) |
| POST | `/Messages/Send/{id}` | Sorumlu kuruma mesaj | Citizen (sahibi) |
| POST | `/Incidents/Feedback/{id}` | Puan + yorum | Citizen (sahibi) |
| GET | `/Explore` | Akış (filtreli, sunucuda çizilir): `?tab=solved` (varsayılan: açık), `?district=`, `?category=`, `?sort=top` (yalnızca açık sekmede; varsayılan: en yeni), `?take=` (12'nin katı, en çok 240; "Daha fazla yükle" bağlantısı 12 artırır) | Herkes |
| GET | `/Explore/Map` | Harita görünümü, aynı filtreler; işaretçiler sayfaya JSON olarak gömülür (en çok 500, ayrı uç nokta yok) | Herkes |
| GET | `/Explore/Details/{id}` | Herkese açık detay (herkese açık sorunun her durumu; özel veya olmayan sorun 404) | Herkes |
| POST | `/Explore/Support/{id}` | **JSON** destek ver/geri al | Citizen |
| POST | `/Explore/Comment/{id}` | Yorum ekle | Citizen |
| POST | `/Explore/DeleteComment/{id}` | Kendi yorumunu sil | Citizen |
| GET | `/Notifications` | Bildirim listesi | Giriş yapmış |
| GET | `/Notifications/UnreadCount` | **JSON** | Giriş yapmış |
| GET | `/Notifications/Open/{id}` | Okundu yap + yönlendir | Giriş yapmış |
| POST | `/Notifications/MarkAllRead` | | Giriş yapmış |
| GET | `/Lookup/Districts?cityId=` | **JSON** ilçeler | Herkes |
| GET | `/Lookup/ResolveInstitution?categoryId=&cityId=&districtId=&roadClass=` | **JSON** sorumlu kurum adı, logosu ve kaynağı (`Rule` / `CategoryDefault` / atanamadı) | Citizen |
| GET | `/Lookup/RoadClass?highway=&ref=` | **JSON** `{ roadClass }`: Nominatim'in OSM yol türü ve numarasından yol türü (`State` / `Main` / `Local` / `null`). Eşleme yalnızca `RoadClassHelper`'da tutulur; sihirbaz sonucu gizli alana yazar (6.9) | Citizen |
| GET | `/Lookup/NearbyIncidents?lat=&lng=&categoryId=` | **JSON** konuma 150 m içindeki, aynı kategorideki, açık ve herkese açık sorunlar (en yakın 3; kendi sorunları hariç; 6.5.1) | Citizen |

### 7.2 Kurum paneli (`/Institution/...`, rol: `InstitutionUser`)

| Yöntem | Rota | Açıklama |
|---|---|---|
| GET | `/Institution` | Pano: durum sayıları + istatistikler |
| GET | `/Institution/Incidents/Map` | Harita görünümü: **Aktif / Kapananlar** sekmesi (`?state=solved`), işaretçiler / yoğunluk (ısı haritası) geçişi |
| GET | `/Institution/Incidents` | Liste: **Aktif / Kapananlar** sekmesi (`?state=active\|solved`, varsayılan `active`), kategori, durum, tarih aralığı filtresi, destek sütunu, `?sort=priority\|newest` (yalnızca Aktif sekmesinde; varsayılan `priority`), sayfalama |
| GET | `/Institution/Incidents/MapData` | **JSON** |
| GET | `/Institution/Incidents/Details/{id}` | Detay (ilk açılışta `UnderReview` = "İncelemede") |
| POST | `/Institution/Incidents/UpdateStatus/{id}` | Durum + not + (çözümde) fotoğraf |
| POST | `/Institution/Incidents/Transfer/{id}` | Başka kuruma aktar |
| GET | `/Institution/Messages` | Mesajlar: kuruma atanmış sorunların vatandaşlarla yazışma listesi |
| GET | `/Institution/Messages/Thread/{id}` | Bir sorunun yazışması (açınca "yeni mesaj" bildirimleri okunur) |
| POST | `/Institution/Messages/Send/{id}` | Vatandaşa mesaj (kapanmış sorunda yazışma yalnızca okunur) |

### 7.3 Yönetici paneli (`/Admin/...`, rol: `SuperAdmin`)

| Controller | İşlemler |
|---|---|
| `Dashboard` | Genel istatistikler |
| `Institutions` | Liste, oluştur, düzenle (logo yükle / kaldır, önizlemeli), aktif/pasif; detayda kullanıcılar + sorumluluk alanları |
| `InstitutionUsers` | Oluştur (geçici şifre), düzenle, şifre sıfırla, aktif/pasif |
| `Citizens` | Liste + arama, detay (sorunları), şifre sıfırlama, aktif/pasif |
| `Categories` | Liste (koordinatör kurum sütunu), oluştur, düzenle (koordinatör kurum seçimi), sırala, aktif/pasif |
| `RoutingRules` | Liste (kurum / kategori / il / **yol türü** filtresi; yol türü filtresinde "hepsi" ve "yalnız genel kurallar" seçenekleri), toplu oluştur (isteğe bağlı yol türüyle), sil |
| `Incidents` | Tüm sorunlar (liste / harita) + "Atanmamış" filtresi, detay, kurum ata, durum değiştir, görünürlüğü değiştir, sil, yorum sil. Harita: `/Admin/Incidents/Map` + `MapData` (JSON, en çok 500 işaretçi), kurum kullanıcısının haritasıyla aynı altyapı; iki haritada da "İşaretçiler / Yoğunluk" geçişi vardır. Liste ve harita **Aktif / Kapananlar** sekmeleriyle ayrılır (`?state=solved`; Kapananlar = `Solved` + `Rejected`) |
| `ContactMessages` | İletişim formundan gelenler |

---

## 8. Arayüz ve tasarım rehberi

Hedef: **gençlere hitap eden, açık zeminli, canlı renkli, temiz** bir arayüz. Paylaşılan örnek ekranlar (mobil bildirim akışı, Önce/Sonra'lı sorun detayı ve kurum web raporu) **ilham** içindir; marka, logo, illüstrasyon ve metinler kopyalanmaz. UrbanIssue kendi paletini kullanır.

### 8.0 Arayüz referansı: statik demo (`docs/ui-demo/`)
Danışman sunumu için hazırlanan statik demo, uygulamanın **onaylanmış arayüzüdür**. Bütün ekranlar ve üç rolün akışları demoda vardır. Geliştirme bu arayüzü temel alır.

**Demonun içeriği:**
- `index.html`: tek sayfalık kabuk.
- `css/`: `theme.css`, `site.css`, `panel.css`.
- `js/`:
  - `i18n.js`: TR/EN metinler
  - `data.js`: örnek veri
  - `core.js`: durum, yönlendirme, ortak bileşenler
  - `map.js`: harita
  - `views-public.js`, `views-citizen.js`, `views-panel.js`: ekranlar
- `img/logos/`: kurum logoları. `img/photos/`: örnek sorunların fotoğrafları, `incident-<numara>.jpg` (önce) ve `incident-<numara>-after.jpg` (sonra); numaralar `data.js` içindeki örnek sorunlarla aynıdır (1031–1053). Ayrıca kategori bazlı örnek fotoğraflar (`road-1.jpg`, `trash-2.jpg`, `road-after.jpg` …; `download-sample-photos.bat` ile indirilir) sunumda ve demoda yedek görsel olarak kullanılır. Fotoğrafçılar `PHOTO-CREDITS.txt` dosyasında.

Demo tarayıcıda dosyadan (`file://`) açılır; arka uç yoktur, veriler yenilemede sıfırlanır.

**Nasıl kullanılır:**
- **CSS doğrudan taşınır:** `theme.css`, `site.css`, `panel.css` başlangıç olarak `wwwroot/css/` altına kopyalanır. Sınıf adları (`ui-card`, `badge-pill`, `tone-*`, `vote`, `inst-logo`, `ph`, `ba-header`, `wiz-*`, `panel-*` …) Razor view'larda aynen kullanılır.
- **Düzen ve bileşenler birebir uygulanır:** Ekranların HTML yapısı Razor view ve partial'lara çevrilir. Yinelenen parçalar partial olur: sorun kartı, durum rozeti, destek hapı, kurum logosu, fotoğraf kutusu, zaman çizelgesi. Demoda bir ekran nasıl görünüyorsa uygulamada da öyle görünür.
- **Metinler resource'a taşınır:** `i18n.js` içindeki anahtarlar zaten Bölüm 9'daki `Alan_Öğe` adlandırmasına uyar. Aynı anahtar ve metinlerle `SharedResource.tr.resx` / `.en.resx` dosyalarına aktarılır.
- **JavaScript taşınmaz, yalnızca davranış referansıdır.** Hash yönlendirici, bellek içi veri deposu, `data.js` örnek verisi ve `UI.*` yardımcıları demo içindir. Uygulamada sayfalar sunucuda Razor ile üretilir; etkileşimler Bölüm 3'teki sade JS + `fetch` ile yazılır (`incident-wizard.js`, `map-picker.js`, `explore.js` …).
- **Yalnızca demoya ait olanlar (uygulamaya alınmaz):**
  - sağ kenardaki "rol değiştir" sekmesi ve demo paneli
  - internet yokken çizilen stilize SVG Manisa haritası (uygulamada her zaman OSM karoları)
  - yol türünün bu SVG haritadan okunması (uygulamada 6.9'daki Nominatim yöntemi)
  - demodaki fotoğraf yuvası mantığı (fotoğraflar ise uygulamanın örnek verisinde kullanılır; bkz. 11.2)
  - demodaki rol rehberi metinleri, gösterim senaryosu ve "demo verisini sıfırla" (`Demo_*` anahtarları). Rol değiştirme ihtiyacı gerçek uygulamada, yalnızca Development ortamında görünen "Demo hesaplar" paneliyle (giriş sayfasında) karşılanır; anahtarlar `DevLogin_*` adını taşır (bkz. 12, Faz 0 notları)
- **Çelişki:** İş kuralı, yetki ve veri konusunda bu doküman, görünüm ve metin konusunda demo esastır. Bir ekran demoda yoksa mevcut bileşenlerle aynı dilde tasarlanır.

**Tasarım güncellemesi v2 (Figma, 2026-11-22):** Demonun paleti, yazı tipi ve bileşen adları korunur; görünüm şu noktalarda yenilenmiştir. Referans: Figma dosyası "UrbanIssue — Redesign" (ana sayfa, sihirbaz 3–4. adım, sorun detayı, Keşfet, kurum panosu). Demo (`docs/ui-demo/`) bu güncellemeyi **içermez**; çelişkide görünüm için `wwwroot/css` dosyaları ve bu bölüm esas alınır.
- Kartlar `24px`, büyük yüzeyler (adım kartı, CTA bandı, istatistik kutusu) `32px` köşe; hafif gölge `--ui-shadow-lg` yalnızca yüzen kartlarda.
- Üst navbar beyaz zeminli, altında sürekli ince kenarlık. Hero başlığı daha büyük ve sıkı (`-0.04em`); "tek" kelimesi köşeli (hap değil) Güneş vurgusunda.
- Hero görseli: mavi → mor degrade zemin üzerinde örnek sorun kartı ve iki yüzen çip (kuruma iletildi, durum güncellendi). Telefon çerçevesi kullanılmaz.
- "Çek / Gönder / Çöz" kartları beyaz zeminli, yumuşak tonlu kare ikon kutusu ve silik büyük numara.
- Destek hapı (`.vote`): beyaz zemin + kenarlık; desteklenmişse mavi dolu (önceki mercan yerine).
- Panel iskeleti: koyu lacivert **kenar çubuğu** (logo, kurum bağlamı, menü); üstte açık renkli ince üst bar (menü düğmesi, dil, zil, hesap). Durum sayaçları (`stat-tile`) yumuşak tonlu, beyaz ikon kutulu ve büyük sayılıdır.

**Demo ekranı → uygulama rotası:**

| Demo (`index.html#…`) | Uygulama |
|---|---|
| `home`, `faq`, `contact` | `/`, `/Home/Faq`, `/Home/Contact` |
| `login`, `register` | `/Account/Login`, `/Account/Register` |
| `profile`, `password` | `/Profile`, `/Profile/ChangePassword` |
| `report` | `/Incidents/Create` |
| `issues`, `issue-{id}`, `created-{id}` | `/Incidents`, `/Incidents/Details/{id}`, `/Incidents/Created/{id}` |
| `explore`, `explore-map`, `explore-{id}` | `/Explore`, `/Explore/Map`, `/Explore/Details/{id}` |
| `notifications` | `/Notifications` |
| `inst`, `inst-issues`, `inst-map`, `inst-issue-{id}` | `/Institution`, `/Institution/Incidents`, `/Institution/Incidents/Map`, `/Institution/Incidents/Details/{id}` |
| `admin`, `admin-institutions`, `admin-institution-{id}`, `admin-users`, `admin-citizens`, `admin-categories`, `admin-rules`, `admin-issues`, `admin-issue-{id}`, `admin-messages` | `/Admin` ve Bölüm 7.3'teki controller'lar |

### 8.1 Renkler (`theme.css` içinde CSS değişkenleri)

Temel fikir: **açık zemin + yumuşak ton + aynı rengin canlı hali.** Bir öğe (rozet, kategori kutusu, ikon dairesi) yumuşak tonla doldurulur, içindeki ikon/metin aynı rengin koyu/canlı tonuyla yazılır.

| Rol | Canlı | Yumuşak ton | Ton üzerindeki metin |
|---|---|---|---|
| Mavi (birincil) | `#2F6BFF` | `#E5EDFF` | `#1D4ED8` |
| Mercan (vurgu/uyarı) | `#FF5C4D` | `#FFE8E5` | `#C2332A` |
| Güneş (vurgulama) | `#FFC531` | `#FFF4D1` | `#8A5A00` |
| Nane (başarı) | `#12B886` | `#DDF7EE` | `#0B7A58` |
| Mor (bilgi) | `#7C5CFF` | `#ECE7FF` | `#5B3FD6` |

| Nötr | Değer |
|---|---|
| Sayfa zemini | `#F6F5F1` (sıcak kırık beyaz) |
| Kart/yüzey | `#FFFFFF` |
| Ana metin | `#14161F` |
| İkincil metin | `#667085` |
| Kenarlık | `#E6E4DD` |
| Panel koyu (kenar çubuğu/üst bar) | `#101935` |

**Durum rozetleri:**

| Durum | Arayüzde | Renk | İkon |
|---|---|---|---|
| `New` | Yeni | Mavi | `bi-stars` |
| `UnderReview` | İncelemede | Mor | `bi-eye` |
| `InProgress` | İşlemde | Güneş | `bi-hourglass-split` |
| `Solved` | Çözüldü | Nane | `bi-check2-circle` |
| `Rejected` | Reddedildi | Mercan | `bi-x-circle` |
Bootstrap'in `--bs-primary` vb. değişkenleri bu palete eşlenir; renkler view içinde sabit yazılmaz.

### 8.2 Tipografi ve biçim
- Yazı tipi: **Plus Jakarta Sans** (Google Fonts; Türkçe karakter desteği var). Başlıklar 700–800, gövde 400–500.
- Büyük, kendinden emin başlıklar. Başlıkta tek bir kelime "Güneş" zeminli hap biçiminde vurgulanabilir (ör. başlıktaki bir kelime).
- Köşeler: kartlar `24px`, büyük yüzeyler `32px`, girişler `14px`, düğmeler ve rozetler hap (`999px`).
- Gölge yerine çoğunlukla ince kenarlık + yumuşak ton; gölge hafif ve tek seviye.
- Bol boşluk; mobilde dokunma hedefleri en az `48px`.
- Hareket: yalnızca kısa geçişler (`150–200ms`); `prefers-reduced-motion` desteklenir.

**Ölçek:** 992px ve üzeri ekranlarda arayüz %90 ölçekle gösterilir (`urban.css`, `zoom`); telefon ve tablet tam boyuttadır. Ekran yüksekliğine bağlı ölçüler 0,9'a bölünür.

### 8.3 Vatandaş arayüzü (mobil öncelikli)
- **Site üst çubuğu (telefon ve tablet, 992 px altı):** **Hamburger** düğmesi (`#navToggle`) herkeste (ziyaretçi, vatandaş, kurum ve yönetici kullanıcısı) **en solda**, hemen yanında logo bulunur; sağda dil seçici ve (giriş yapmışsa) zil, giriş yapmamışsa **"Giriş yap"** tek satırda durur. 420 px altında logonun **"UrbanIssue" yazısı gizlenir** (yalnızca logo kalır) ki üst çubuk tek satırda kalsın. Hamburger soldan açılan dar bir çekmece (en çok 240 px) açar: üst satırı navbar satırıdır (hamburger solda, logo yanında); altında gezinti bağlantıları (ziyaretçide ve panel kullanıcısında Keşfet, SSS, İletişim; **vatandaşta yalnızca SSS ve İletişim**, çünkü Keşfet, Sorunlar ve Mesajlar alt çubukta zaten vardır) (çekmecede çıkış düğmesi yoktur; bağlantıya basınca, Esc ile veya geniş ekrana geçince kapanır). **Giriş yapmış kullanıcının sağ üstünde avatar (profil simgesi) vardır**; basınca açılan kartta ad, e-posta ve **Çıkış yap** düğmesi bulunur (vatandaşta Profil yalnızca masaüstünde listelenir, telefonda alt çubuktadır). Panel kullanıcısında site sayfalarındayken hesap menüsü Panele git · Profil · Çıkış yap içerir. 576 px altında **"Kayıt ol" üst çubuktan çıkarılır**. 400 px altında zil biraz küçülür. Sayfa başında "İçeriğe geç" bağlantısı yoktur.
- **Açılış sayfası (telefon ve tablet, tek sütun):** başlık, açıklama, düğmeler, sayılar ve telefon maketi **ortalanır**.
- **Mobil alt gezinme çubuğu** (5 öğe): Keşfet · Sorunlar · **＋ Bildir** (ortada, büyük, birincil renk) · **Mesajlar** (okunmamış mesaj sayacıyla) · Profil. Bildirimler üst çubuktaki zil ikonundan açılır. Masaüstünde üst navbar (Keşfet · Sorunlar · Mesajlar · SSS · İletişim; ziyaretçide Keşfet · SSS · İletişim). **Giriş yapmamış ziyaretçi Sorunlar, Mesajlar ve Profil düğmelerini göremez** (ne navbar'da ne mobilde); mobil alt çubuk yalnızca giriş yapmış vatandaşa gösterilir ve ziyaretçide alt çubuk için boşluk bırakılmaz.
- **Altbilgi:** yalnızca logo (slogan yazısı yok; telefonda logo ve ad üst satırda, bağlantılar ve telif satırı altındaki satırda), Keşfet · SSS · İletişim bağlantıları, "© {yıl} UrbanIssue". E-posta adresi ve bölge yazısı altbilgide yer almaz.
- **Giriş ve kayıt sayfaları:** üst navbar ve mobil alt gezinme çubuğu **gösterilmez**, altbilgi gösterilir. Masaüstünde sol yarıda koyu tanıtım paneli (logo, slogan başlığı, kısa metin; adım etiketleri yok), sağda form; sağ üstte TR/EN dil seçici. Mobilde tanıtım paneli gizlenir; üstte logo (ana sayfaya bağlantı) ve dil seçici kalır. Bunun için ayrı bir `_AuthLayout` kullanılır.
- **Açılış sayfasındaki telefon maketi:** her zaman aynı örneği (önce / sonra fotoğrafı olan ilk çözülmüş herkese açık sorun) gösterir; etrafında üç yüzen kart vardır: **Yeni mesaj — Ekip yolda** (sarı ikonlu), **Otomatik iletildi** (mavi) ve **Durum güncellendi** (yeşil); üçü de aynı beyaz kart, yalnızca ikon rengi farklıdır; telefonda kartlar telefonun alt boş kısmında düğmelere binmeden dizilir. Üst çubuktaki **Sorun bildir** düğmesinin ikonu kameradır.
- **Açılış sayfası:** büyük başlık, "Çek / Gönder / Çöz" üç adım kartı (her biri farklı ton), "Sorun bildir" çağrısı, Keşfet'ten birkaç çözülmüş örnek. Sayfanın altında koyu bir çağrı bandı bulunur: rozet "Sıra sende", başlık "Gördüğün sorunu şimdi bildir", kısa açıklama ve iki düğme ("Sorun bildir", "Keşfet"). Band herkese seslenir; "vatandaşlar için" gibi bir etiket taşımaz ve kurumlara yönelik bir çağrı içermez (resx anahtarları `Home_Join*`).
- **Çok adımlı form (5 adım, tek sayfa, tek `<form>`):**
  1. **Fotoğraf**: büyük "Fotoğraf ekle" kutusu (galeri / dosya seçici), **dokunmatik cihazlarda (992 px altı veya `pointer: coarse`) kutunun altında "Fotoğraf çek" düğmesi** (kamerayı doğrudan açar: `capture="environment"`; çekilen fotoğraf seçilenlerle aynı kurallardan geçer), küçük önizlemeler, "kalan fotoğraf" sayacı; alttaki **İleri / Gönder düğmesi her adımda tam genişliktedir** ve içerikle birlikte akar, ekranın altına yapışık durmaz (altta ayrı Geri düğmesi yoktur; geri, sol üstteki ok ile yapılır)
  2. **Açıklama**: açıklama (karakter sayacı, en çok 1000 karakter; boşluklar sayılmaz), "Herkese açık / Özel" seçimi
  3. **Konum**: harita, "Konumumu kullan", adres ("otomatik bulundu, düzenleyebilirsiniz") + il/ilçe. Yol türü burada belirlenir ama **gösterilmez** (6.9).
  4. **Kategori**: ikonlu kart ızgarası (her kategori kendi tonunda). Kategori seçilince yakında benzer bir sorun varsa "Bu sorun zaten bildirilmiş olabilir" uyarı kartı çıkar ("Hayır, farklı bir sorun" düğmesi kartın tam genişliğindedir; 6.5.1; demoda `#report` 4. adımında ve "Desteğin kaydedildi" ekranında (`#supported-{id}`) vardır).
  5. **Onay**: özet + "Sorumlu kurum: …" (logosuyla; koordinatör kurumsa açıklamasıyla) + Gönder. Özette yol türü satırı yoktur.
  - **Sıranın gerekçesi:** Açıklama ve fotoğraf kategoriden önce alınır. İleride yapay zekâ bu ikisinden kategori önerebilir (Bölüm 13). O özellik gelene kadar kategori adımı elle seçimdir.
  - Üstte ince ilerleme çubuğu ve geri oku; altta sabit, tam genişlikte "İleri" düğmesi.
  - Adımlar JS ile göster/gizle yapılır; her adım geçişinde istemci doğrulaması, gönderimde sunucu doğrulaması.
  - Gönderim sonrası "Gönderildi!" ekranı (kurum adı + takip numarası).
- **Sorun kartı:** kapak fotoğrafı (üstünde durum rozeti ve fotoğraf sayısı), kategori ikonu + adı, açıklamanın ilk iki satırı, ilçe, göreli tarih ("5 gün önce"), destek hapı (yukarı ok + sayı).
- **Detay ekranı** (gövde, gezinti çubuğuyla aynı genişlikte ve hizada: dar `container-narrow` değil, normal `container`; vatandaşın kendi sayfası ve herkese açık sayfa aynı düzendedir). Yukarıdan aşağı:
  1. **Fotoğrafların üstünde yalnızca durum kartı vardır** (iki sayfada da, tam genişlikte, panelin durum şeridiyle aynı bileşen: durum ikonu, "Durum: İşlemde", "Son güncelleme: …", sağda #numara; rengi durumun tonudur). Sorun numarası, destek sayısı ve bildiren fotoğrafların üstünde ayrıca yazılmaz (bildiren ve diğer bilgiler Detaylı bakış sekmesinde, destek sayısı Keşfet detayındaki Destekle düğmesindedir). Sayfanın h1'i (kategori adı) ekranda görünmez, yalnızca okuyucular içindir.
  2. **Fotoğraflar yan yana:** solda ÖNCE, sağda SONRA paneli (etiketli; "Sonra" fotoğrafı yoksa koyu zeminli yer tutucu: kamera ikonu + "Çözüm fotoğrafı bekleniyor"; sorun kapandıysa "Çözüm fotoğrafı eklenmedi"). Fotoğrafların üstünde geri düğmesi yoktur (geri dönmek için tarayıcının geri düğmesi ve gezinti çubuğu kullanılır). Bir tarafta birden fazla fotoğraf varsa o panelde sağ/sol ok düğmeleri ve yalnızca bir "fotoğraflar" simgesi çıkar (sayı yazılmaz; telefonda yer kaplamasın diye); fotoğrafa dokunmak tam ekran görüntüleyiciyi açar (kaydırarak geçiş, sayaç, kapat; ek kütüphane yok).
  3. **Eylemler:** **Keşfet detayında** Destekle ve Paylaş satırı **fotoğrafların hemen altındadır, sabit (yapışkan olmayan) bir satırdır**; sahibine ayrıca **gövdenin en altında** (sekme içeriğinden sonra) tam genişlikte koyu `#14161F` **Sorunuma git** düğmesi gelir. Destekle yalnızca yukarı ok + destekleyen sayısıdır (yazı yok; gri hap; fare üzerine gelince yalnızca çerçeve ve ok pembe-kırmızıya döner (zemin gri kalır); desteklenmişse düğme tamamen dolu pembe-kırmızı zemin, beyaz dolu ok ve beyaz sayıdır, böylece "üzerine geldim" ile "destekledim" hiçbir zaman karışmaz; kapanmış sorunda kilit, tıklanmaz); Paylaş mavidir; ikisi eşit genişliktedir ve küçük boyludur (büyük `btn-lg` değil). Sorunun sahibi de herkesle aynı düğmeleri görür ve kendi sorununu destekleyebilir. Düğmelerin altında açıklama yazısı çıkmaz (uyarılar toast ile verilir). **Vatandaşın kendi sayfasında** düğmeler gövdenin sonunda alt alta durur: **Kuruma mesaj gönder** (mavi, Paylaş ile aynı renk; Mesajlar sayfasındaki yazışmayı açar; kurum atanmışsa ve sorun açıksa ya da yazışma varsa görünür) ve onun altında **Keşfet'te gör** (koyu `#14161F`; yalnızca herkese açık sorunda; Keşfet sayfasına gider). Hiçbir detay sayfasında ekrana yapışan çubuk yoktur.
  4. **Sekmeler:** **Detaylı bakış** (etiketli satırlar, bu sırayla: Açıklama · Konum = etkileşimsiz harita + adres · Kategori · **Bildiren** (avatar + "Ad S."; Sorumlu kurumun hemen üstünde) · Sorumlu kurum (logosuyla); en altta, yalnızca vatandaşın kendi sayfasında **Görünürlük** satırı: **Herkese açık** (yeşil globe simgeli daire) ya da **Özel** (mor kilit simgeli daire); uzun açıklama yazısı yoktur. Kategori satırı da kategorinin tonunda küçük bir ikon dairesiyle gösterilir; ayrı Konum sekmesi yoktur) · Yorumlar (n; yazma alanı, "Bildiren" rozeti, silme; özel sorunda bu sekme yoktur) · Durum geçmişi (dikey akış; vatandaşta kurumun notlarıyla, herkese açıkta notsuz). Adres `#comments` / `#history` ile ilgili sekmeyi açar (yorum gönderince Yorumlar sekmesi açık döner); betik kapalıysa tüm paneller görünür.
  5. **Benzer sorunlar (yalnızca herkese açık sayfada, sayfanın en altında):** "Benzer sorunlar" başlığı ve en fazla 4 kart (Keşfet kartıyla aynı bileşen; telefonda alt alta). Benzerlik: **aynı kategoride, herkese açık, reddedilmemiş** (açık ve çözülmüş olabilir), sayfadaki sorunun kendisi dışında; **konuma en yakın olandan başlayarak** sıralanır (eşitlikte en yeni üstte). Özel sorun asla listelenmez. Benzer sorun yoksa bölüm hiç gösterilmez. Vatandaşın kendi sayfasında bu bölüm yoktur. Uygulamada `ExploreService.GetSimilarAsync` (sıralama veritabanında düz bir mesafe yaklaşımıyla yapılır; aynı bölgedeki sorunları sıralamak için yeterlidir).
- **Çözüldü durumu:** durum `Solved` olunca detayın üstünde kutlama bloğu görünür: büyük, özgün bir illüstrasyon (ör. onay işareti + konfeti şekilleri, nane/güneş tonlarında), "Sorun çözüldü!" başlığı, puanlama yıldızları ve herkese açıksa "Çözümü paylaş" düğmesi. Referans görseldeki el/başparmak figürü kopyalanmaz.
- **Paylaş:** herkese açık sorunun Keşfet bağlantısını `navigator.share` ile paylaşır; desteklenmeyen tarayıcıda bağlantıyı panoya kopyalar.

### 8.4 Kurum ve yönetici paneli (masaüstü öncelikli, mobilde kullanılabilir)
- Ortak `_PanelLayout`: **tam genişlikte koyu lacivert üst bar** (yan menüyle aynı renk; sol blok yan menüyle aynı genişlikte: logo, ayraç (`|`) ve hemen sağında menü düğmesi, ardından kurumun **logosu** ve adı ya da yöneticide "Yönetici paneli"; sağda dil seçici, zil ve avatar + ad/rol) ve altında **koyu lacivert yan menü** (genişlik 236 px) ile açık zeminli içerik alanı. Menü düğmesi masaüstünde yan menüyü **yalnızca ikonlara** küçültür / açar (76 px; logo ve menü ikonları aynı dikey eksende; seçim tarayıcıda hatırlanır), telefonda menü soldan 232 px genişliğinde açılır. Yan menü sırası: Pano · Sorunlar · Harita · (kurumda Mesajlar [okunmamış rozetiyle]; yönetimde Yönetim grubu: Vatandaşlar ilk sırada, Kurumlar, Kurum kullanıcıları, Kategoriler, Kurallar; İletişim grubu: İletişim mesajları). **Keşfete git** yan menünün en altındadır. Bildirimler (zil) ve Profil (hesap menüsü) yan menüde tekrarlanmaz; hesap menüsünde yalnızca Profil ve Çıkış yap vardır. Sayfa başlıklarının üstünde kurum adı yazılmaz.
- **Liste:** filtre çubuğu + tablo (mobilde iki sütunlu kompakt kartlara dönüşür). Filtre çubuğunun başında **Aktif / Kapananlar** sekmesi vardır (Aktif = `New`, `UnderReview`, `InProgress`; Kapananlar = `Solved`, `Rejected`; durum seçici sekmeye göre ilgili durumları sunar). Liste / Harita anahtarı **yoktur** (ikisi de yan menüdedir); "Filtreleri temizle" düğmesi **yoktur**. Tabloda **Destek** sütunu (yukarı ok + sayı) bulunur; yalnızca Aktif sekmesinde satırın sağında sıralama seçicisi yer alır: "En öncelikli" (varsayılan) / "En yeni" (6.5.1); Kapananlar her zaman en yeni önce sıralanır. Kurum ve yönetici panellerinde liste aynı adı taşır: **"Sorunlar"** (menü bağlantısı ve sayfa başlığı).
- **Harita:** filtre satırının en sağında **İşaretçiler / Yoğunluk** anahtarı vardır (telefonda kendi satırında tam genişlik); haritanın altında durum renkleri, Yoğunluk seçiliyken "Az – Yoğun" renk çubuğu ve açıklama görünür. Pinler ve ısı katmanı seçili sekmeyi (Aktif / Kapananlar) izler; her sorun bir kez sayılır.
- **Talep detayı (iki sütun):**
  - Sol (yönetici detayıyla aynı): üstte durum şeridi, bilgi satırları (kategori, durum, destek, tarih, adres, koordinat; kategorinin yol türüne bağlı kuralı varsa **yol türü**, görünürlük), harita, fotoğraf ızgarası, açıklama, vatandaş kartı (**Mesajlar** düğmesiyle vatandaşın yazışmasını açar).
  - Sağ: **Yönet** kartı (yalnızca **Durum** ve **Aktar** sekmeleri; mesajlaşma ayrı **Mesajlar** sayfasındadır, detayda mesaj sekmesi yoktur) ve **Durum geçmişi** kartı. Sayfada "Geri" düğmesi yoktur.
- **Pano:** kurumda her durum için bir sayaç kutusu (`stat-box`: ikon + ad üstte, sayı altta; her biri kendi tonunda; Çözüldü / Reddedildi kutuları Kapananlar sekmesine götürür) + üç özet kutusu + Chart.js grafikleri; yönetici panosunda durum kutuları yoktur (dört özet kutusu + grafikler). Beş durum kutusu ve altındaki üç özet kutusu **her genişlikte tek satırda** durur (eşit sütunlu ızgara; telefonda kutular ikon + kısa ad + sayıya küçülür).
- **Mesajlar (kurum):** solda sorun listesi (açık olanlar ve yazışması olan kapalılar; okunmamışlar kalın + nokta), sağda seçili yazışma; telefonda biri görünür, yazışmada geri oku vardır. Not: "Yalnızca siz ve vatandaş görür". Kapanmış sorunun yazışması yalnızca okunur.

### 8.5 Erişilebilirlik ve genel kalite
- Tüm form alanlarında `<label>`, görsellerde `alt`, klavye ile gezilebilirlik, görünür odak halkası.
- Renk tek başına anlam taşımaz: durum rozetlerinde metin (ve mümkünse ikon) bulunur.
- Her liste için boş durum ekranı; hatalar için anlaşılır mesaj.
- **Sayfa genişliği:** Başlık ve içerik her ekran genişliğinde aynı hizada durur. Geniş sayfalar (Sorunlar listesi, Mesajlar, detay sayfaları) gezinti çubuğuyla birebir aynı genişlikte olsun diye düz `container` ile yazılır; yalnızca okuma ve form sayfaları (SSS, İletişim, Profil, Bildirimler, rapor formunun sonuç ekranları) `container container-narrow` ve `--narrow-width` ile dar tutulur; içerik, o genişlikteki Bootstrap container'ını (540 / 720 / 960 / 1140 / 1320 px) hiçbir zaman aşmaz. Satır içi `max-width` ile `container` kullanılmaz.

---

## 9. Çoklu dil (TR / EN)

- Desteklenen kültürler: `tr-TR` (varsayılan), `en-US`. Seçim çerezde tutulur (`CookieRequestCultureProvider`); giriş yapan kullanıcının `PreferredLanguage` değeri girişte çereze yazılır.
- Tek paylaşılan kaynak: `Resources/SharedResource.tr.resx` ve `SharedResource.en.resx`. View'larda `IStringLocalizer<SharedResource>`.
- Anahtar adlandırma: `Alan_Öğe` → `Nav_Explore`, `Incident_Create_Title`, `Status_InProgress`, `Notification_StatusChanged`, `Validation_Required`.
- Data Annotation mesajları ve Identity hata mesajları da yerelleştirilir (özel `IdentityErrorDescriber`).
- Veritabanı içeriği (kategori adı) `NameTr` / `NameEn` sütunlarından kültüre göre seçilir.

**Bilinen tuzaklar (mutlaka uygula):**
1. **Ondalık ayırıcı:** `tr-TR` kültüründe form alanlarından gelen `41.0082` değeri `double`'a hatalı bağlanır. Enlem/boylam formda nokta ile gönderilir; ViewModel'de `string` alınır ve `double.Parse(value, CultureInfo.InvariantCulture)` ile çevrilir. JS'e sayı basarken de `ToString(CultureInfo.InvariantCulture)` kullanılır.
2. **Türkçe I/İ:** Karşılaştırma ve normalleştirmelerde `ToUpperInvariant()` / `StringComparison.OrdinalIgnoreCase` kullanılır.
3. **Tarihler:** UTC saklanır, gösterimde yerel saate çevrilir (bkz. Bölüm 5).

---

## 10. Güvenlik ve kalite kontrol listesi

- Controller'larda `[Authorize(Roles = "...")]`; alan (area) temel sınıflarında rol zorunlu.
- Kaynak düzeyinde sahiplik kontrolü: vatandaş → kendi sorunu, kurum → kendi kurumunun talebi (bkz. 6.7).
- Anti-forgery: tüm `POST`'larda otomatik doğrulama (`AutoValidateAntiforgeryToken` global filtre); `fetch` isteklerinde token başlıkta gönderilir.
- Kullanıcı girdisi Razor tarafından otomatik kodlanır; `Html.Raw` kullanıcı içeriğinde **kullanılmaz**. JS ile DOM'a yazarken `textContent`.
- Dosya yükleme kuralları (6.8) + istek boyutu sınırı (~25 MB).
- Şifre politikası: en az 8 karakter, harf + rakam. 5 hatalı denemede geçici kilit.
- Pasif (`IsActive = false`) kullanıcı giriş yapamaz.
- Gizli bilgiler (bağlantı dizesi, yönetici tohum şifresi) üretimde ortam değişkenlerinden okunur.
- Kayıt formunda onay kutusu ve `/Home/Privacy` aydınlatma metni (KVKK; alt bilgide de bağlantı vardır). Metin taslaktır: yayından önce hukukçu incelemeli; yapay zekâ için yurt dışına aktarım ayrıca değerlendirilmelidir.
- Sayfalama: tüm listelerde sayfa başına 20 kayıt (istisna: Keşfet akışı 12 kart, bkz. 6.5); harita JSON'ları en çok 500 kayıt.
- Vatandaştan gelen `RoadClass` değeri yalnızca enum olarak kabul edilir; yönlendirme sonucu (kurum, `RoutedVia`) **her zaman sunucuda** hesaplanır, formdan alınmaz.

---

## 11. Kurulum ve başlangıç verisi

### 11.1 Geliştirme ortamı
```bash
# PostgreSQL (isteğe bağlı, Docker ile)
docker compose up -d

# İlk kurulum: şablonu kopyala ve parolayı yaz (dosya git'e girmez)
copy UrbanIssue.Web\appsettings.Development.example.json UrbanIssue.Web\appsettings.Development.json

# Migration ve çalıştırma
dotnet ef database update --project UrbanIssue.Web
dotnet run --project UrbanIssue.Web

# Testler (urbanissue_test veritabanını her çalıştırmada sıfırlar)
dotnet test --project UrbanIssue.Tests
```
`appsettings.Development.json` → `ConnectionStrings:Default` ve `Seed:AdminEmail` / `Seed:AdminPassword`. Test veritabanı bağlantısı bu dosyadan türetilir (`urbanissue_test`); istenirse `URBANISSUE_TEST_CONNECTION` ortam değişkeniyle değiştirilir (veritabanı adı `_test` ile bitmelidir).

### 11.2 Başlangıç verisi (`DbSeeder`, uygulama açılışında, yoksa ekler)
- **Roller:** `Citizen`, `InstitutionUser`, `SuperAdmin`
- **Yönetici:** yapılandırmadaki e-posta/şifre ile bir SuperAdmin
- **İl/ilçe:** `Data/Seed/cities.json` — hizmet verilen il **yalnızca Manisa** ve 17 ilçesi: Ahmetli, Akhisar, Alaşehir, Demirci, Gölmarmara, Gördes, Kırkağaç, Köprübaşı, Kula, Salihli, Sarıgöl, Saruhanlı, Selendi, Soma, Şehzadeler, Turgutlu, Yunusemre. `City` / `District` tabloları ve il seçimi yapısı korunur; yeni il eklemek için yalnızca bu dosya genişletilir, kod değişmez.
- **Kategoriler** (`Data/Seed/categories.json`):

| # | TR | EN | İkon (öneri) | Ton |
|---|---|---|---|---|
| 1 | Çöp ve Atık | Rubbish & Waste | `bi-trash3` | mint |
| 2 | Grafiti ve Vandalizm | Graffiti & Vandalism | `bi-brush` | violet |
| 3 | Yol ve Çukur | Roads & Potholes | `bi-cone-striped` | coral |
| 4 | Kaldırım ve Yaya Yolu | Pavement & Footpath | `bi-person-walking` | sun |
| 5 | Su ve Kanalizasyon | Water & Sewerage | `bi-droplet` | blue |
| 6 | Sokak Aydınlatması | Street Lighting | `bi-lightbulb` | sun |
| 7 | Park ve Yeşil Alan | Parks & Green Spaces | `bi-tree` | mint |
| 8 | Trafik İşareti ve Sinyalizasyon | Traffic Signs & Signals | `bi-sign-stop` | coral |
| 9 | Terk Edilmiş Araç | Abandoned Vehicle | `bi-car-front` | violet |
| 10 | Gürültü | Noise | `bi-volume-up` | blue |
| 11 | Diğer | Other | `bi-three-dots` | blue |

  (Bir ikon adı kullanılan Bootstrap Icons sürümünde yoksa en yakın eşdeğeri seç.)
- **Yalnızca Development ortamında demo veri** (kurumlar gerçek adlarıyla, ek ibare olmadan eklenir):

| Demo kurum | Örnek kurallar (Kategori → Bölge [→ Yol türü]) |
|---|---|
| Manisa Büyükşehir Belediyesi | Yol ve Çukur, Trafik İşareti → Manisa (tümü) · Kaldırım → Manisa (tümü) → Ana cadde · **Koordinatör kurum:** Terk Edilmiş Araç, Diğer |
| Karayolları Manisa Şube Şefliği | Yol ve Çukur, Trafik İşareti → Manisa (tümü) → Devlet yolu |
| Yunusemre Belediyesi | Çöp ve Atık, Kaldırım, Park, Grafiti → Manisa / Yunusemre · Yol ve Çukur → Manisa / Yunusemre → Ara sokak |
| Şehzadeler Belediyesi | Çöp ve Atık, Kaldırım, Park, Grafiti → Manisa / Şehzadeler · Yol ve Çukur → Manisa / Şehzadeler → Ara sokak |
| MASKİ | Su ve Kanalizasyon → Manisa (tümü) |
| GDZ Elektrik Dağıtım | Sokak Aydınlatması → Manisa (tümü) |

  - Kategorilerin koordinatör kurumu: Terk Edilmiş Araç ve Diğer → Manisa Büyükşehir. Diğer kategorilerde boş.
  - **İlk 23 örnek sorun demoyla birebir aynıdır** (`demo-data.json`, `docs/ui-demo/js/data.js` ile aynı içerik); üzerine aktarma, yönetici atama/yeniden atama, atanmamış kuyruk ve diğer durumlar için 19 ek sorun (fotoğraf no 1054–1072) ve daha fazla örnek için 24 ek sorun (1073–1096) eklenmiştir, toplam **66 sorun**. Toplamlar: 72 fotoğraf (66 ana "önce", 1 ikinci "önce" — `extraBeforePhotos` — ve 5 "sonra"), 57 mesaj, 116 yorum, 418 destek ve 85 bildirim (demo kullanıcılarına giden), 7 iletişim mesajı. Demo verisi değişirse JSON ve `SeederTests` sayıları aynı değişiklikle güncellenir. Seed yalnızca boş veritabanında çalışır; mevcut bir geliştirme veritabanına yeni örnek veriyi yüklemek için veritabanı silinip yeniden oluşturulur.


  - Ayrıca her kuruma birer kullanıcı, 4 vatandaş ve farklı durumlarda ~20 örnek sorun eklenir (Manisa içi koordinatlarla).
  - Örnek e-posta adresleri: vatandaşlar `@example.com` (ör. `elif@example.com`), kurum kullanıcıları `@<kurum-kısaltması>.urbanissue.io` (ör. `ahmet@mbb.urbanissue.io`). Yönetici e-postası yapılandırmadan gelir.
  - Örnek sorunlar şu yolları kapsar:
    - kural ile atanan
    - koordinatör kuruma düşüp ilçe belediyesine aktarılan
    - devlet yolu kuralıyla Karayolları'na giden
    - **Gürültü** kategorisinde kural ve koordinatör olmadığı için "Atanmamış" kuyruğunda kalan
  - Örnek senaryolar `docs/ui-demo/js/data.js` içindekilerle aynıdır. Farklar: (1) Demoda Turgutlu ve Salihli'deki iki sorun "atanmamış" görünüyordu; bu planda o iki sorun merkez ilçelere taşınmıştır (Turgutlu'daki çöp sorunu Şehzadeler'e, Salihli'deki kaldırım sorunu Yunusemre'ye) ve kendi ilçe belediyesine atanır, "Atanmamış" kuyruğunda yalnızca Gürültü sorunu kalır. (2) Demodaki "destek sayısı" sabit bir sayıydı; veritabanında destek yalnızca gerçek kullanıcılardan gelir (ilk 23 sorunda 8 kayıt; ek sorunlarla toplam 418).
  - **Karar (belediyeler):** Demo veride yalnızca merkez ilçelerin belediyeleri vardır: Manisa Büyükşehir, Şehzadeler ve Yunusemre. Diğer 15 ilçeye belediye, kural veya kullanıcı eklenmez. İlçeler (`cities.json`) coğrafya olarak kayıtlı kalır; bu ilçelerden gelen bir sorun kategoriye göre koordinatör kuruma (Büyükşehir) ya da "Atanmamış" kuyruğuna düşer. İleride yeni bir belediye yönetici panelinden eklenir.
  - Örnek veri `Data/Seed/demo-data.json` dosyasındadır (anahtarlar İngilizce); yalnızca `ASPNETCORE_ENVIRONMENT=Development` ve `Seed:DemoData=true` iken eklenir ve kurum tablosu boş değilse atlanır.
  - **Fotoğraflar:** Örnek sorunlar tohum dosyasında demodaki numaralarıyla (1031–1053) ve ek örneklerle (1054–1072 kategori bazlı yedek fotoğraflarla, 1073–1096 bu numarayla adlandırılmış Unsplash fotoğraflarıyla; toplam 66 sorun) tanımlanır. Seeder `docs/ui-demo/img/photos/incident-<numara>.jpg` dosyasını "önce", varsa `incident-<numara>-after.jpg` dosyasını "sonra" fotoğrafı olarak `PhotoStorageService` ile `wwwroot/uploads/` altına GUID adla kopyalar ve `IncidentPhoto` kayıtlarını oluşturur. Klasör yolu yapılandırmadan gelir (`Seed:DemoPhotosPath`, varsayılan `../docs/ui-demo/img/photos`). Numara yalnızca dosyayı bulmak içindir; veritabanında saklanmaz. Böylece uygulama ilk açılışta demodaki gibi görünür.
  - **Sonradan eklenen 36 örnek** (2001–2036, `addedLater`): son 30 güne yayılmış tarihlerle, her biri kendi Unsplash fotoğrafıyla. Daha önce tohumlanmış veritabanına bir sonraki açılışta bir kez eklenir.
  - **Not:** Bu eşlemeler demo amaçlıdır; gerçek kullanımda hangi işe hangi kurumun baktığı kurumlarla doğrulanıp yönetici panelinden girilmelidir.

---

## 12. Geliştirme fazları

Proje iki kişiyle geliştirilir. **Mustafa** ortak iskeleti ve vatandaş tarafını, **Ertuğrul** kurum ve yönetici tarafını yapar. İskelet bittikten sonra iki kişi birbirini beklemeden kendi görev sırasını izler. Her görev kendi başına çalışır durumda teslim edilir; ihtiyaç duyduğu veri başlangıç verisinden (11.2) gelir, diğer kişinin kodundan gelmez.

### 12.0 Ekip, sahiplik ve birleştirme kuralları

**Sıra:**
1. **Faz 0 (yalnızca Mustafa, `mustafa` dalı):** Ortak iskelet. `main` dalına birleştirilene kadar Ertuğrul kod yazmaz; bu sürede demoyu ve planı inceler.
2. **Paralel görevler:** Mustafa `M1 → M2 → M3 → M4`, Ertuğrul `E1 → E2 → E3 → E4` sırasıyla ilerler. İki sıra birbirine bağlı değildir.
3. **Son: Birleştirme ve cila** (ikisi birlikte).

**Sahiplik:** Herkes yalnızca kendi alanındaki dosyaları değiştirir.

| Alan | Mustafa | Ertuğrul | Ortak (iskelet; değişiklik ayrı PR ile) |
|---|---|---|---|
| Controller / View | kök `Controllers/`, `Views/Home`, `Account`, `Profile`, `Incidents`, `Explore`, `Notifications` | `Areas/Institution/`, `Areas/Admin/` | `Views/Shared/` (sayfa düzenleri, ortak partial'lar), `LookupController` |
| Servis | `RoutingService`, `IncidentReportService`, `CitizenModule.cs` | `IncidentManagementService`, `StatsService`, `PanelModule.cs` | `NotificationService`, `IncidentHistoryService`, `PhotoStorageService` |
| ViewModel | `ViewModels/` altında kendi özellik klasörleri | `ViewModels/Institution/`, `ViewModels/Admin/` | — |
| JavaScript | `incident-wizard.js`, `map-picker.js`, `explore.js` | `panel.js` | `site.js`, `notifications.js` |
| Veri | — | — | `Models/`, `AppDbContext`, migration'lar, `DbSeeder`, resx dosyaları, CSS dosyaları |

**Kurallar:**
- **`Program.cs`:** Faz 0'dan sonra değişmez. Yeni servis, sahibinin modül kayıt dosyasına eklenir (`AddCitizenModule()` / `AddPanelModule()`).
- **Veri modeli:** Bütün entity'ler Faz 0'da yazılır. Sonradan değişiklik gerekirse önce diğer kişiye haber verilir. Aynı anda iki migration açılmaz; migration'ı açan kişi önce güncel `main` dalını çeker.
- **Ortak dosyalar:** Ortak partial, servis, CSS veya resx değişikliği küçük ve ayrı bir PR ile yapılır. Yeni resx anahtarı dosyanın sonuna değil, alfabetik yerine eklenir.
- **Git akışı:** `main` korumalıdır; doğrudan yazılmaz. Her kişinin **kalıcı bir kişisel dalı** vardır: Mustafa `mustafa`, Ertuğrul `ertugrul`. Faz 0 ve sonraki bütün görevler bu dallarda yapılır. Dal `main`'e PR ile alınır. Onay zorunlu değildir (hızı düşürmemek için); herkes kendi PR'ını birleştirebilir, istediği değişiklikte diğer kişiden bakmasını ister. Korumada force push ve dal silme kapalıdır. Her PR'dan sonra kişisel dal güncel `main` ile eşitlenir. Commit mesajı: İngilizce, tek satır, küçük harf, en fazla 70 karakter; faz veya görev kodu yazılabilir (`phase 0: identity and account pages`, `m1: incident creation wizard`).
- **Sık birleştirme:** Her ekran ya da özellik bitince PR açılır; haftada en az birkaç kez. Herkes çalışmaya başlamadan önce güncel `main` dalını kendi dalına alır.
- **Uçtan uca kontrol** (her birleştirmeden sonra): vatandaş bildirir → doğru kuruma düşer → kurum açınca "İncelemede" olur → kurum çözer → vatandaş bildirimi ve sonucu görür, geri bildirim verir.

### Faz 0 — Ortak iskelet (Mustafa · ilk push)
**Amaç:** İki kişinin ortak kullandığı her şey çalışır halde `main` dalında.
- [x] Solution + `UrbanIssue.Web` MVC projesi (.NET 10), `.gitignore`, `global.json`, `appsettings.Development.example.json`
- [x] `docs/PROJECT_PLAN.md`, `docs/ui-demo/` (demonun tamamı, fotoğraflar dahil), kök dizinde kısa `CLAUDE.md` (proje tek cümle, çalıştırma komutları, "kurallar ve plan için `docs/PROJECT_PLAN.md` dosyasını oku")
- [x] Test projesi `UrbanIssue.Tests` (xUnit v3, gerçek PostgreSQL test veritabanı)
- [x] NuGet paketleri, `AppDbContext` (Identity ile), `ApplicationUser`, üç rol
- [x] Localization altyapısı (TR/EN, çerez, `SharedResource`), dil değiştirici; `docs/ui-demo/js/i18n.js` içindeki **bütün metinler** aynı anahtarlarla resx dosyalarına
- [x] **Bölüm 5'teki bütün entity'ler**, enum'lar (`IncidentStatus`, `RoadClass`, `RoutingSource`), EF yapılandırmaları, tek migration (`InitialCreate`; dörtlü kural indeksi dahil)
- [x] `DbSeeder`: roller + yönetici; il/ilçe (`cities.json`); kategoriler (`categories.json`; yalnızca tablo boşsa eklenir); Development demo verisi (11.2: kurumlar, kurallar, koordinatör kurumlar, kullanıcılar, 4 vatandaş, geçmişiyle ve demodaki fotoğraflarıyla ~20 örnek sorun; `Seed:DemoData` + `Seed:DemoPassword` + `Seed:DemoPhotosPath`)
- [x] Kimlik:
  - `AccountController`: vatandaş kaydı, giriş, çıkış, erişim engellendi; role göre yönlendirme
  - `InstitutionId` claim'i (`AppUserClaimsPrincipalFactory`), `InstitutionBaseController`, `AdminBaseController`
  - Yerelleştirilmiş Identity hataları, şifre politikası (8+ karakter, harf + rakam), 5 hatalı denemede 5 dk kilit, pasif kullanıcı engeli (giriş + açık oturum kontrolü)
- [x] `ProfileController`: ad, telefon, dil tercihi, şifre değiştirme
- [x] Arayüz iskeleti (Bölüm 8.0):
  - demonun `theme.css`, `site.css`, `panel.css` dosyaları
  - `_Layout` (üst navbar + mobil alt çubuk + altbilgi), `_AuthLayout` (8.3), `_PanelLayout` (kenar çubuğu, üst barda kurum logosu)
  - ortak partial'lar: sorun kartı, durum rozeti, kurum logosu, fotoğraf kutusu, zaman çizelgesi, destek (upvote) düğmesi
  - **menülerdeki bütün bağlantılar** (vatandaş, kurum, yönetici); sayfası henüz olmayanlar "Yakında" görünür. Böylece sonradan kimse sayfa düzenlerine dokunmaz.
- [x] Ortak servisler (çalışır halde, testleriyle): `PhotoStorageService` (fotoğraf + logo, 6.8), `NotificationService`, `IncidentHistoryService`
- [x] Modül iskeleti: `CitizenModule.cs` + `PanelModule.cs` (`Program.cs` ikisini çağırır); boş `RoutingService`, `IncidentReportService`, `IncidentManagementService`, `StatsService` sınıfları
- [x] `Institution` ve `Admin` alanları: rol korumalı boş pano sayfaları; `/Lookup/Districts`
- [x] Testler: seeder, yerelleştirme ve resx tamlığı, alan erişimi, ortak servisler
- [x] `README.md`: kurulum ve çalıştırma adımları, demo hesaplar
- [ ] `main` dalını koruma altına al ve push et (GitHub tarafında Mustafa yapar; kod tarafında yapılacak bir şey yok)

> Notlar: Açık oturumların `IsActive` kontrolü en geç 1 dakikada yapılır (`SecurityStampValidatorOptions.ValidationInterval`). Kayıtta rol, kurum ve aktiflik bilgisi isteğin içinden asla alınmaz. Örnek sorunlar demodaki fotoğraflarıyla eklenir (11.2); bir fotoğraf dosyası bulunamazsa sorun fotoğrafsız eklenir ve fotoğraf kutusu kategori ikonunu gösterir.

**Faz 0'da yapılanlar ve ortak kullanım notları** (iki geliştirici için; kodu yazmadan önce oku):
- **Veritabanı ve ilk çalıştırma:** `appsettings.Development.json` içinde `ConnectionStrings:Default` ve `Seed:*` değerleri yazılır (şablon: `appsettings.Development.example.json`). `Database:MigrateOnStartup=true` iken uygulama açılışta veritabanını oluşturur, migration'ı uygular ve `DbSeeder`'ı çalıştırır; ayrıca `dotnet ef database update` gerekmez. Migration: `InitialCreate`. Yeni migration: `dotnet ef migrations add <Ad> --project UrbanIssue.Web --output-dir Data/Migrations`.
- **Servis kullanımı (atomik işlem):** `NotificationService.Add(...)` ve `IncidentHistoryService.AddCreated / AddStatusChanged / AddTransferred` yalnızca bağlama satır ekler; kaydetmek çağıranın tek `SaveChangesAsync` çağrısıdır (sorun, geçmiş ve bildirimler birlikte kaydolur). Alıcılar için `NotificationService.GetInstitutionUserIdsAsync / GetAdminUserIdsAsync`. Okundu işaretleme, sayaç ve liste metodları kendi kaydını yapar. Bildirim **metni** M2 / E3'te kurulur (resx anahtarları hazır: `Notification_*`).
- **`PhotoStorageService`:** `SaveIncidentPhotoAsync / SaveLogoAsync(IFormFile)` bir `PhotoSaveResult` döndürür (`Ok / Empty / TooLarge / InvalidType` + yol). Yollar `wwwroot`'a göredir (`uploads/incidents/{yyyy}/{MM}/{guid}.jpg`, `uploads/logos/{guid}.png`); view'da `~/` + yol kullanılır. Uzantı ve content-type birlikte, ayrıca dosya imzası (JPEG/PNG/WebP) doğrulanır. Sorun başına 1–4 fotoğraf sınırı (`MaxIncidentPhotos`) çağıranın sorumluluğudur.
- **Ortak partial'lar** (`Views/Shared`): `_StatusBadge`, `_InstitutionLogo`, `_CategoryLine`, `_PhotoBox`, `_SupportButton`, `_IssueCard`, `_Timeline`, `_DetailTop` (fotoğraflar), `_DetailTabs` (sekme çubuğu; `detail-tabs.js`), `_DetailActions` (eylem satırı), `_CommentsPanel`, `_PhotoViewer`, `_PhotoArrows`, `_Avatar`, `_EmptyState`, `_PasswordRules`; modelleri `ViewModels/Shared/SharedViewModels.cs` içindedir. Zaman çizelgesi modeli `TimelineBuilder.Build(incident, L, showNotes)` ile üretilir (geçmişi kullanıcı + kurum bilgisiyle yükle). Development'ta `/Dev/Components` bunları örnek veriyle gösterir.
- **"Yakında" sayfaları:** Henüz yazılmamış sayfalar `this.ComingSoon("<başlık anahtarı>")` döndürür; controller dosyaları, rotalar ve menü bağlantıları hazırdır. Gerçek sayfayı yazan kişi aynı action'ın içeriğini değiştirir, menüye dokunmaz.
- **Alanlar:** `InstitutionBaseController` (`CurrentInstitutionId` claim'den okunur; claim yoksa `Forbid`) ve `AdminBaseController` rol korumalıdır. Yetkisiz kullanıcı `/Account/AccessDenied` (403) sayfasına, giriş yapmamış ziyaretçi giriş sayfasına yönlenir. 403 / 404 / 500 sayfaları `Views/Shared/StatusPage.cshtml` ile gösterilir.
- **Giriş sayfasındaki hızlı giriş paneli:** Yalnızca Development ve `Seed:DemoData=true` iken (demodaki rol değiştirme sekmesinin gerçek uygulamadaki karşılığı) bir vatandaş, bir kurum kullanıcısı ve yönetici ile tek tıkla giriş yapılır. Parola sayfaya yazılmaz; sunucu `Seed:DemoPassword` ile gerçek giriş akışından geçirir. Resx anahtarı: `DevLogin_Title`.
- **Resx kuralları:** Anahtarlar `Alan_Öğe` biçimindedir ve dosyada alfabetik (ordinal) sıradadır; TR ve EN dosyaları aynı anahtarlara sahip olmalıdır. `ResourceTests` bunu, her `L["Anahtar"]` kullanımının var olduğunu ve yer tutucuların (`{ad}`) iki dilde aynı olduğunu doğrular. Zaman metinleri `{0}` kullanır (`Time_*`).
- **Test altyapısı:** Entegrasyon testleri `[Collection(IntegrationCollection.Name)]` ile `AppFactory`'yi paylaşır (gerçek uygulama + `urbanissue_test` veritabanı, her çalıştırmada sıfırlanır; yüklenen dosyalar geçici klasöre gider). `HttpHelpers.SignedInClientAsync(factory, e-posta, parola)` giriş yapmış bir istemci verir; örnek hesapların parolası `AppFactory.DemoPassword`'dür.
- **Demo ile uygulama eşitliği:** Demoda eklenen veya çıkarılan metinler iki resx dosyasına da taşınır (yalnızca `Demo_*` ve `Auth_DemoAccounts` demoya özeldir; uygulamaya özel anahtarlar `Identity_*`, `Time_*`, `DevLogin_*` vb. resx'te kalır). Eşitlik `ResourceTests.Every_demo_text_exists_in_both_resource_files` testiyle denetlenir: demoda olup resx'te bulunmayan (ya da yer tutucuları farklı olan) her metin testi kırar. Arayüz değişikliğinin sırası: **demo → bu plan → resx / CSS / ortak partial → test**; demodaki yeni CSS blokları uygulamanın `wwwroot/css` dosyalarına aynı biçimde kopyalanır. Destek düğmesinin kapalı durumu (`SupportButtonViewModel.IsClosed`, kilit simgesi) ve demodaki yeni CSS blokları (`.vote.closed`, `.duplicate-*`, `.ex-filters`, `.sup-count`, filtre çubuğu kuralları) uygulamaya taşınmıştır; ilgili sayfalar kendi görevlerinde (M1 / M3 / E2) yazılır.
- **Favicon:** UrbanIssue logosu (mavi yuvarlatılmış kare, beyaz konum iğnesi, sağ üstte sarı nokta) `wwwroot/favicon.svg` ve çok boyutlu `wwwroot/favicon.ico` (16/32/48 px) olarak tutulur; `_Head.cshtml` ikisine de bağlanır. Demoda `docs/ui-demo/favicon.svg` / `.ico` aynı dosyalardır.
- **View component etiketleri:** `<vc:panel-context />` gibi etiketlerin çalışması için `Views/_ViewImports.cshtml` içinde `@addTagHelper *, UrbanIssue.Web` bulunmalıdır; yoksa etiket sayfaya ham metin olarak yazılır ve hata sessiz kalır. `AreaAccessTests.The_panel_top_bar_shows_...` bunu denetler. Yeni bir view component eklendiğinde ek kayıt gerekmez.
- **Panel üst barı ve ikon:** Üst barda kurum logosu UrbanIssue logosuyla aynı 34 px karedir (`PanelContextViewComponent` boyutu 34 verir; CSS `panel.css`). Favicon ve ayrıntıları yukarıdaki "Favicon" maddesindedir.
- **HTML kodlaması:** `Program.cs` Razor kodlayıcısını `UnicodeRanges.All` ile açar; sayfalarda Türkçe harfler olduğu gibi çıkar (`&#x15F;` gibi kodlar yok), testlerde metin doğrudan aranabilir.
- **Bildirim (toast):** `this.SetToast("Resx_Anahtari", kind, args)` metni değil **resx anahtarını** saklar; metin sayfa çizilirken (`_Toasts`) o sayfanın dilinde çevrilir. Böylece dil değiştiren işlemlerde (profil, giriş) mesaj yeni dilde çıkar. Yer tutucular anonim nesneyle verilir: `args: new { name = "Elif" }`.- **Sayfa sütunu:** Dar sayfalar (profil, "Yakında") satır içi `max-width` yerine `container container-narrow` sınıfını kullanır; 768–991 px arasında başlıkla aynı 720 px genişliğe iner (`site.css`).
- **Tarih ve saat:** Tüm tarihler UTC saklanır; `DateTimeHelper.Format / Relative` gösterimde Europe/Istanbul saatine çevirir.


**Kabul:** Boş bir veritabanıyla proje tek komutla açılır; açılış sayfası iki dilde görünür; vatandaş kayıt olup giriş yapar; üç örnek hesap kendi alanına yönlenir, kurum kullanıcısı boş kurum panosunu, yönetici boş yönetici panosunu görür; vatandaş `/Admin` veya `/Institution`'a giremez; veritabanında örnek sorunlar demodaki fotoğraflarıyla vardır; `dotnet test` geçer.

---

### Mustafa — Vatandaş tarafı

#### M1 — Sorun bildirme ve takip
**Amaç:** "Çek → Gönder" uçtan uca çalışır.
- [x] Açılış sayfası (demodaki `#home`; son çözülenler M3'te gelir)
- [x] `RoutingService`: yol türü önceliği + koordinatör kurum yedeği (6.2); sonuç kurumla birlikte kaynağı da döndürür. `/Lookup/ResolveInstitution`
- [x] `RoadClassHelper` (6.9)
- [x] `IncidentReportService.CreateAsync`: yönlendirme, fotoğraflar, ilk geçmiş kaydı, kuruma / yöneticiye bildirim
- [x] Çok adımlı form (Fotoğraf → Açıklama → Konum → Kategori → Onay; demodaki `#report`): fotoğraf önizleme, karakter sayacı, Leaflet konum seçici, konumumu kullan, reverse geocoding + otomatik yol türü (gizli), kategori ızgarası, özet, sorumlu kurum önizlemesi (logo + koordinatör açıklaması)
- [x] Destek servisi ve uç noktası (sihirbaz da kullandığı için M3'ten öne alındı): `IncidentReportService.ToggleSupportAsync` (6.5 kuralları: kapanmış sorun reddedilir, kendi sorunu dahil herkes destekleyebilir, tekrar tıklayınca geri alınır) + `POST /Explore/Support/{id}` (JSON). Keşfet arayüzü M3'tedir
- [x] Mükerrer sorun uyarısı (6.5.1): `IncidentReportService.FindNearbyAsync` (150 m + aynı kategori + açık + herkese açık, kendi sorunları hariç, en yakın 3) + `/Lookup/NearbyIncidents`; sihirbazın 4. adımında uyarı kartı: "Destekle" (destek verip yeni kayıt açmadan bitirir) ve "Hayır, farklı bir sorun" (devam). Resx anahtarları (`Duplicate_*`) hazırdır
- [x] "Gönderildi" ekranı, Sorunlar listesi (durum filtresi, sayfalama, boş durum)
- [x] Sorun detayı (8.3): Önce/Sonra başlığı, tam ekran fotoğraf görüntüleyici, özet satırı, harita kartı, zaman çizelgesi (kurumun yazdığı geçmiş kayıtları dahil)
- [x] Testler: yönlendirme önceliği (yol türü + ilçe > yol türü + il > ilçe > il > koordinatör > atanamadı), pasif kurumların atlanması, sahiplik kontrolü, dosya doğrulama, mükerrer uyarısı (150 m sınırı: 149 m görünür / 151 m görünmez; farklı kategori, kapalı, özel ve kendi sorunu hariç; en yakın 3), destek kuralları (kendi sorunu ve kapalı sorun reddedilir, ikinci tık geri alır, sayı her yerde aynı)

**Kabul:** Telefon genişliğinde bir sorun 5 adımda oluşturulur. Aynı ilçede ara sokaktaki çukur ilçe belediyesine, ana caddedeki Büyükşehir'e, devlet yolundaki Karayolları'na gider; kuralı olmayan "Terk Edilmiş Araç" Büyükşehir'e, "Gürültü" atanmamış kuyruğuna düşer. Vatandaş hiçbir ekranda yol türünü görmez. Manisa dışında bir konumda form ilerlemez ve uyarı gösterilir. Geçersiz dosya ve eksik alan reddedilir. Başka vatandaşın sorununa URL ile erişilemez. Konumun 150 m içinde aynı kategoride açık bir sorun varsa 4. adımda uyarı çıkar; "Destekle" yeni kayıt açmadan desteği kaydeder, "Hayır, farklı bir sorun" forma devam ettirir.

**M1 notları (uygulama kararları):**
- Sunucu doğrulaması hata verirse sihirbaz yazılan metin, adres ve konumla yeniden açılır; dosyalar tarayıcıya geri gönderilemediği için fotoğrafların yeniden eklenmesi gerektiği yazılır.
- Mükerrer uyarısında kullanıcı zaten destekliyorsa düğme "Desteklendi" olur ve desteği geri almadan "Desteğin kaydedildi" ekranına götürür.
- Sorun detayında mesajlaşma bağlantısı, kutlama/puan bloğu ve herkese açık sayfa bağlantısı sırasıyla M2 ve M3'te eklenir; açılış sayfasındaki "son çözülenler" de M3'tedir.
- Açılış sayfasındaki telefon örneği, en son çözülen herkese açık (önce ve sonra fotoğraflı) sorunu gösterir; özel sorunlar hiçbir zaman gösterilmez. Sayaçlar yalnızca sayıdır. Telefon örneği mobilde de görünür (metnin altında, ortalanmış).


#### M2 — Mesajlaşma, bildirimler, geri bildirim (vatandaş tarafı)
- [x] Mesajlaşma (vatandaş tarafı): ayrı Mesajlar sayfası (6.6); sorun detayında yalnızca sayfa sonunda "Kuruma mesaj gönder" düğmesi (o sorunun yazışmasını açar)
- [x] Zil ikonu ve okunmamış sayacı (ortak `notifications.js` ile), `/Notifications` listesi, tıklayınca yönlendirme
- [x] Çözülen sorun için kutlama bloğu + puan + yorum (`IncidentReportService`)
- [x] Bölüm 6.6'daki vatandaş tarafında oluşan olayların bildirimleri (destekleyene giden "Desteklediğin sorun çözüldü" metni ve tıklayınca Keşfet detayına yönlendirme dahil; `SupportedIncidentSolved` türü, `Notification_SupportedSolved` anahtarı ve `NotificationsController.Open` yönlendirmesi Faz 0 sonrası ortak değişiklik olarak hazırdır; burada yalnızca liste görünümü ve metin yer tutucuları ({id}, {cat}) doldurulur)

**Kabul:** Vatandaş yalnızca kendi sorununun mesajlarını görür ve yazar; örnek verideki bir durum değişikliği bildirimi zilde sayılır ve tıklanınca soruna götürür; geri bildirim yalnızca çözülmüş ve kendi sorununa bir kez verilir; bildirim metinleri seçili dilde görünür.

**M2 notları (uygulama kararları):**
- `/Notifications` listesi **tüm roller için tek sayfadır** (vatandaşta genel, kurum ve yönetici panelinde panel düzeniyle); metin, simge ve ton `NotificationTextBuilder` ile liste gösterilirken üretilir. Ertuğrul'un E3 görevinde ayrıca liste sayfası yazılmaz.
- Mesaj servisi (`IncidentMessageService`) şimdilik yalnızca vatandaş tarafını yazar; kurumun mesaj yazması E tarafındadır ve aynı servise eklenir (kurum yazınca sorun sahibine `NewMessage` bildirimi gider).
- Sorun detayındaki gömülü mesajlaşma kaldırıldı (kullanıcı kararı, 2026-11-22): mesajlaşma ayrı **Mesajlar** sayfasındadır (6.6); detayda yalnızca sayfanın sonunda **Kuruma mesaj gönder** düğmesi vardır. Detay sayfaları son hâliyle 8.3'te tarif edilir (yan yana Önce/Sonra fotoğrafları, Detaylı bakış · Yorumlar · Durum geçmişi sekmeleri; ekrana yapışan çubuk yoktur; Keşfet detayında Destekle ve Paylaş fotoğrafların altındaki sabit satırdadır). Kendi sorununu destekleyebilme kuralı 6.5'tedir. "Çözümü paylaş" M3'tedir.
- Geri bildirim bir kez verilir; "bir kez" kuralı güncelleme sorgusunun kendisinde uygulanır (aynı anda gelen iki istek iki puan kaydedemez). Geri bildirim için ayrı bir bildirim üretilmez (6.6 tablosunda yoktur).


#### M3 — Keşfet
- [x] Akış: "Aktif" (yalnızca açık sorunlar; varsayılan) ve "Çözülenler" (başarı hikâyeleri) sekmeleri, il/ilçe ve kategori filtreleri, yalnızca Aktif sekmesinde "En yeni (varsayılan) / En çok desteklenen" sıralaması (Çözülenler sabit: en son çözülen üstte), sayfa başına 12 kart ile "Daha fazla yükle" (6.5) — `ExploreService` (sorgular), `ExploreController.Index`, `Views/Explore/Index` + `_ExploreFilters`; süzgeçler GET formudur (seçiciler `explore.js` ile değişince gönderir, sekme ve görünüm anahtarları süzgeçleri koruyan bağlantılardır), "Daha fazla yükle" `?take=` bağlantısıdır (betiksiz de çalışır)
- [x] Harita görünümü, herkese açık detay sayfası (özel bilgiler hariç): kendi sayfasıyla aynı `_DetailTop`, sekmeler ve `_CommentsPanel` kullanılır; eylemler `_DetailActions`'a `ExtraPartial` olarak verilir: fotoğrafların altındaki satırda Destekle + Paylaş, sahibine gövdenin en altında koyu "Sorunuma git" (8.3). `/Explore/Details/{id}` şimdilik "yakında" yer tutucusudur; kendi sayfadaki "Keşfet'te gör" düğmesi buraya gider. Telefonda Keşfet filtreleri küçük ve iki satırdadır (6.5). Yapıldı: `ExploreController.Map` (+ `explore-map.js`, işaretçi balonu `textContent` ile kurulur), `ExploreController.Details` ve `Views/Explore/Details` (`IncidentDetailsService.GetPublicAsync`: bildiren "Ad S.", durum geçmişinde kurum notu yok, e-posta/telefon yok), `_PublicActions` (Destekle + Paylaş), sahibine "Sorunuma git"; yorumlarda kurum/yönetici hesabına "yalnızca vatandaşlar" notu
- [x] Destekle / geri al (servis ve `POST /Explore/Support/{id}` M1'de yazıldı; burada Keşfet kartları ve detayı): yukarı ok + sayı düğmesi, sayfa yenilenmeden; kapanmış sorunlarda kapalı (6.5; `Detail_SupportClosed` ve `Detail_SupportClosedBtn` anahtarları resx'te hazırdır; `_SupportButton` kapalı durumu (`IsClosed`) destekler); yorum ekleme ve silme — `explore.js`: kart hapı (`.vote`) ve detay düğmesi (`.support-btn`) aynı `data-vote` ile çalışır, `fetch` + `RequestVerificationToken`; ziyaretçi girişe yönlenir, kurum/yönetici uyarı alır, kapalı sorunda uyarı gösterilir; sayı kartlarda ve detayda anında güncellenir. Ayarlar ve metinler `_ExploreConfig` ile JSON olarak verilir
- [x] "Paylaş" / "Çözümü paylaş" düğmesi (`navigator.share`, yedek: bağlantıyı kopyala) — `explore.js` (`data-share`, `data-share-url`, `data-share-title`): sistem paylaşım penceresi, yoksa bağlantı kopyalanır; "Çözümü paylaş" hem herkese açık sayfadaki kutlama bloğunda hem vatandaşın kendi çözülmüş (herkese açık) sorununda vardır ve her zaman herkese açık sayfanın bağlantısını paylaşır
- [x] Açılış sayfasında son çözülenlerden örnekler — `ExploreService.GetRecentSolvedAsync(3)`; "Tümünü gör" `?tab=solved` ile açılır

**Kabul:** Özel sorunlar akışta, haritada ve doğrudan URL ile görünmez; ziyaretçi görüntüleyebilir ama destek/yorum için girişe yönlendirilir; kullanıcı çözülmüş/reddedilmiş bir sorunu destekleyemez (sunucu da reddeder); kendi sorununu destekleyebilir. Keşfet varsayılan olarak "Aktif" sekmesinde yalnızca açık sorunları, en yenisi üstte gösterir (sıralama seçicisinden "En çok desteklenen" seçilebilir); "Çözülenler" sekmesi yalnızca çözülmüşleri en son çözülen üstte listeler ve sıralama seçicisi yoktur. Bir yerde verilen destek (sihirbaz, Keşfet, detay) her yerde aynı sayıyı gösterir.

#### M4 — İçerik sayfaları
- [x] SSS sayfası (resource'tan, akordeon) — `HomeController.Faq`, `Views/Home/Faq` (Bootstrap akordeonu, bir seferde bir soru açık, ilki açık gelir; sekiz soru `Faq_Q1..8` / `Faq_A1..8` anahtarlarından)
- [x] İletişim formu + e-posta kartı (form ile aynı yükseklikte; `Contact:Email`) + `ContactMessage` kaydı — `HomeController.Contact` (GET/POST), `ContactViewModel` (ad 100, e-posta 256, konu 150, mesaj 2000 karakter; hepsi zorunlu). Başarılı gönderim `ContactMessage` olarak (kırpılmış metinle, `IsRead = false`) kaydedilir ve sayfa post/yönlendir/göster (PRG) ile "Mesajınız alındı" kartını gösterir (yenileme ikinci kayıt oluşturmaz). Giriş yapmış vatandaşın ad ve e-postası forma gelir. Hatada kullanıcının yazdığı metin kodlanarak geri gelir. **Spam önlemi:** CSRF jetonu, uzunluk sınırları ve görünmeyen bir tuzak alan (`Website`; doluysa kayıt yapılmaz ama bot "gönderildi" görür); istek sıklığı sınırı Bölüm 10'daki güvenlik taramasında değerlendirilir

**Kabul:** İletişim formu doğrulanır ve kaydedilir; iki sayfa iki dilde ve mobilde demodaki gibi görünür.

---

### Ertuğrul — Kurum ve yönetici tarafı

#### E1 — Yönetici çekirdeği
**Amaç:** Yönlendirmenin ihtiyaç duyduğu her şey panelden yönetilebilir.
- [x] Kurumlar: liste, oluştur, düzenle, aktif/pasif, logo yükle / kaldır (önizlemeli, 6.8)
- [x] Kurum kullanıcıları: oluştur (geçici şifre), düzenle, şifre sıfırla, aktif/pasif
- [x] Kategoriler: ad TR/EN, ikon, ton, yukarı/aşağı sıralama, aktif/pasif, koordinatör kurum seçimi
- [x] Yönlendirme kuralları: toplu ekleme (isteğe bağlı yol türüyle + açıklama metni), dörtlü çakışma kontrolü, liste (yol türü sütunu ve filtresi), silme
- [x] Testler: kural çakışması, logo doğrulaması, pasif kullanıcının oturumunun sonlandırılması

> Notlar: Kurum kullanıcısının geçici şifresini yönetici yazar (e-posta altyapısı yok). Şifre sıfırlama yeni şifreyi önce doğrular, hash'i tek güncellemeyle değiştirir, hesabı kilitten çıkarır ve açık oturumları sonlandırır. Pasif yapılan kullanıcının oturumu da sonlandırılır. Admin işlemlerinde kayıt kimliği yalnızca rotadan okunur (`[FromRoute]`). Kategori listesi el ile sıralandığı için sayfalanmaz; diğer listeler sayfa başına 20 kayıt gösterir.

**Kabul:** Yönetici bir kurum ve kullanıcısını oluşturur; kurum kullanıcısı giriş yapıp panosunu görür; çakışan kural eklenemez; yüklenen logo kurum panelinin üst barında görünür.

#### E2 — Kurum paneli
**Amaç:** "Çöz." kurum tarafında çalışır (örnek verideki sorunlarla).
- [x] Harita görünümü (duruma göre renkli işaretçiler)
- [x] Talep detayı (8.4); ilk açılışta otomatik `UnderReview` ("İncelemede") — `IncidentManagementService`
- [x] Talep listesi: kategori, durum, tarih filtresi, sayfalama, **Destek** sütunu ve sıralama seçicisi (satırın en sağında: "En öncelikli" varsayılan / "En yeni"; 6.5.1); talep detayında "Destek" satırı (yalnızca sayı hapı)
- [x] Durum güncelleme (+ not, çözümde "sonra" fotoğrafı), başka kuruma aktarma; her işlem `IncidentHistoryService` ile geçmişe yazılır ve vatandaşa `NotificationService` ile bildirim gider; `Solved` olunca destek verenlere de `SupportedIncidentSolved` bildirimi gider (6.5.1)
- [x] Testler: veri izolasyonu (başka kurumun talebi `404`), geçerli durum geçişleri, aktarma, "En öncelikli" sıralaması (yalnızca açık talepler, destek sayısı çoktan aza, eşitse en yeni; kapalı talepler Aktif sekmesinde listelenmez, Kapananlar sekmesinde görünür), `Solved` olunca destekleyenlere bildirim (sorun sahibi hariç, kişi başına bir kez)

**Kabul:** Kurum A kullanıcısı Kurum B'nin taleplerini listede göremez ve URL ile açamaz (`404`); her durum değişikliği geçmiş kaydı ve vatandaş bildirimi oluşturur; aktarılan talep eski kurumun listesinden çıkar; liste varsayılan olarak "En öncelikli" sırasında açılır (yalnızca açık talepler, en çok desteklenen üstte; çözülmüş ve reddedilmiş talepler burada görünmez) ve sıralama seçicisiyle "En yeni"ye geçer.

#### E3 — Mesajlaşma ve bildirimler (kurum tarafı)
- [x] Mesajlaşma (kurum tarafı): ayrı **Mesajlar** sayfası (`/Institution/Messages`, yan menüde okunmamış rozetiyle); talep detayında mesaj sekmesi yoktur, vatandaş kartındaki düğme yazışmaya götürür
- [x] Panelde zil, okunmamış sayacı ve bildirim listesi (ortak `notifications.js` ile)
- [x] Bölüm 6.6'daki kurum ve yönetici tarafında oluşan olayların bildirimleri: durum değişti, aktarıldı, yönetici kurum atadı / değiştirdi, kurumdan mesaj. Metinler okuyanın rolüne göre kurulur (`NotificationTextBuilder`).

**Kabul:** Mesajlar yalnızca sorun sahibi ve atanmış kurum tarafından görülür; kurum kullanıcısı yalnızca kendi bildirimlerini görür.

> **Mustafa'ya bağlı (M1 / M2 / M3; bu tabloda E3'ün parçası ama kod Mustafa'nın alanında):**
> - **Sorun oluşturuldu ve kuruma atandı → kurumun tüm aktif kullanıcıları** ve **Sorun atanamadı → tüm SuperAdmin'ler** (M1, `IncidentReportService.CreateAsync`). Hazır parçalar: `NotificationService.GetInstitutionUserIdsAsync` ve `GetAdminUserIdsAsync` ile `NotificationService.Add(..., NotificationType.IncidentAssigned, incident)`; iki tür de aynı kayıtla (`IncidentAssigned`) saklanır, metni okuyanın rolü belirler (kurum: "Kurumunuza yeni bir talep atandı", yönetici: "Kuruma atanamayan yeni sorun"). Bildirim, sorunla aynı `SaveChanges` içinde eklenmelidir.
> - **Vatandaştan mesaj → kurumun kullanıcıları** (M2, vatandaş tarafı mesaj gönderme): `NotificationType.NewMessage` kurum kullanıcılarına eklenmeli (`GetInstitutionUserIdsAsync`). Kurum panelinde `/Notifications` ve zil bu bildirimi şimdiden gösterir ve talep detayına götürür.
> - **Yeni yorum → sorun sahibi** (M3, yorum ekleme): `NotificationType.NewComment`, yorumu yazan sorun sahibi değilse. Yönetici yorumu silebilir (E4'te hazır); silinen yorumun bildirimi gerekmez.
> - **Çözülen sorun için puan ve yorum** (M2): kurum panelindeki "ortalama puan" bu verinin dolmasıyla görünür; şimdilik yalnızca demo verisi var.
> - **İletişim formu** (M4): `/Admin/ContactMessages` yalnızca `ContactMessage` kayıtlarını listeler; kaydı oluşturan form Mustafa'da.
> - **Herkese açık sayfalar** (M3): yönetici bir sorunu özel yaparsa Keşfet'te görünmemelidir (`IsPublic == false` → `404`). Yönetici silme / görünürlük değiştirme bu alana dayanır.

#### E4 — Yönetici tamamlayıcıları ve istatistikler
- [x] Vatandaş yönetimi (arama, detay, şifre sıfırlama, aktif/pasif)
- [x] İletişim mesajları listesi
- [x] `StatsService` + Chart.js
- [x] Tüm sorunlar (Destek sütunu ve kurum paneliyle aynı sıralama seçicisi: "En öncelikli" varsayılan / "En yeni"; 6.5.1), "Atanmamış" kuyruğu, kurum atama, durum ve görünürlük değiştirme, silme, yorum silme
  - Kurum: duruma ve kategoriye göre dağılım, son 30 gün eğilimi, ortalama çözüm süresi, ortalama puan
  - Yönetici: toplam kullanıcı/kurum/sorun, kuruma / kategoriye / ile göre dağılım, atanmamış sayısı

**Kabul:** Atanmamış bir sorun yönetici tarafından kuruma atanınca kurumun listesine düşer ve bildirim gider; istatistik sayıları listelerle tutarlıdır.

> Notlar: Yönetici her durumu seçebilir (sistem durumları da, düzeltme için); `Rejected` için not zorunlu, `Solved` `SolvedAt` yazar, çözümden çıkınca `SolvedAt` temizlenir. Kuruma atama / yeniden atama, kapalı (`Solved` / `Rejected`) sorunda yapılmaz (önce yeniden açılır); atanan sorun `New` olur, geçmişe `Transferred` yazılır (ilk atamada `FromInstitution` boş), `RoutedVia` boşalır. İlk atamada sorun sahibine ve kurum kullanıcılarına `IncidentAssigned`, yeniden atamada `Transferred` bildirimi gider. Yönetici mesaj içeriğini görmez, yalnızca sayısını görür (6.4). Silme, fotoğraf dosyalarını da siler; yorum silme rotası hem sorun hem yorum kimliğini rotadan alır. Vatandaş sayfaları yalnızca `Citizen` rolündeki kullanıcılara ulaşır (başka kimlik `404`).

> Destek ve sıralama (6.5.1, E2/E4): iki panelin listesi aynı koddan beslenir (`IncidentSort`, `Views/Shared/_SupportCount`). `?state=active` (varsayılan) açık talepleri, `?state=solved` kapalıları (`Solved`, `Rejected`) listeler; `?sort=priority` (varsayılan) ve `?sort=newest` yalnızca Aktif sekmesinde geçerlidir (Kapananlar her zaman en yeni önce). Durum filtresi seçili sekmenin durumlarını sunar, başka sekmenin durumu gelirse düşürülür. Harita sıralamayı uygulamaz ama seçili sekmeyi (`state`) izler (pinler yalnızca o sekmenin sorunlarıdır). `Solved` olunca destekleyenlere bildirim `NotificationService.AddSupportersSolvedAsync` ile kurum ve yönetici servislerinde aynı `SaveChanges` içinde eklenir; **özel (`IsPublic == false`) sorun için eklenmez**, çünkü bildirimin gittiği herkese açık sayfa `404` verirdi; kapalı sorun yeniden açılıp tekrar çözülürse destekleyenler yeniden bilgilendirilir.
> Isı haritası (plan dışı ek, E3/E1 haritalarının uzantısı): yönetici ve kurum haritasında "İşaretçiler / Yoğunluk" geçişi. Veri aynı `MapData` JSON'udur (filtreler ve veri izolasyonu aynen geçerli, ek endpoint yok); her talep bir kez sayılır (açık/kapanan ayrımını Aktif/Kapananlar sekmesi yapar). Yalnızca `Areas/Admin`, `Areas/Institution`, `panel.js`, `panel.css` ve yeni `Views/Shared/_MapModeToggle.cshtml` değişti; Keşfet haritası (M3) ve konum seçici (M1) etkilenmedi. Keşfet'e de istenirse eklenti hazırdır (`wwwroot/lib/leaflet-heat`), ama o M3'ün işidir.
> İngilizce: tüm yönetici ve kurum sayfaları `PanelEnglishAndHeatMapTests` ile İngilizce modda gezilip Türkçe arayüz metni kalmadığı doğrulanır.

---

### Son — Birleştirme ve cila (Mustafa + Ertuğrul)
- [x] Uçtan uca senaryo (1.2 akışı: bildir → kuruma ata → incele → işleme al → mesajlaş → çöz (sonra fotoğrafı) → puanla → Keşfet): Türkçe gezildi; İngilizcede Türkçe arayüz metni taraması yapıldı
- [x] Tüm sayfalarda boş durumlar, 404 / 403 / 500 hata sayfaları (500 sayfası canlı ortamda tetiklenmedi)
- [x] Çeviri taraması: iki dilde eksik anahtar kalmadığını doğrula (592 / 592 anahtar, yer tutucular eşleşiyor)
- [x] Responsive tarama (360px, 768px, 1280px): yatay taşma yok. **Erişilebilirlik kontrolü (Bölüm 8.5) hâlâ açık**
- [ ] Güvenlik taraması (Bölüm 10), özellikle veri izolasyonu ve dosya yükleme
- [ ] `README.md`: ekran görüntüleri; test kapsamı gözden geçirmesi

**Kabul:** Bölüm 10'daki tüm maddeler doğrulanmıştır; uygulama iki dilde, mobil ve masaüstünde eksiksiz gezilebilir.

---

### 12. Ek geliştirmeler (26–27 Aralık 2026)

- **Urban Asistan:** sağ alttaki robot düğmesi sayfanın üstünde sohbet kutusu açar; aynı sohbet Mesajlar içinde sabittir ve kurum mesajlarından ayrı tutulur (son 50 yazışma, yalnızca sahibi görür ve siler). Gemini anahtarı tanımlıysa yanıtlar kullanıcıya sorulmadan Gemini'den gelir (`gemini-3.5-flash-lite`, yanıt alınamazsa `gemini-flash-lite-latest`); yoksa hazır yerel yanıtlar kullanılır. Kullanıcıya hangisinin yanıtladığı gösterilmez. Talep durumu her zaman yerel olarak sorgulanır. Selamlaşma ve uygulamayla ilgili bilinen kısa sorular (şifre, harita, fotoğraf vb.) Gemini'ye gitmeden hazır yanıtla karşılanır; bir sorun anlatan mesaj Gemini'ye gider. "Yazıyor" göstergesi en az 0,4 saniye görünür; hazır soru düğmesi soruyu doğrudan gönderir.
- **Kategori önerisi:** sihirbazın kategori adımı açılınca açıklama ve ilk fotoğraf (küçültülmüş, EXIF'siz) kullanılarak öneri kartı gösterilir; karta dokunmak kategoriyi seçer. Kurumu yine RoutingService belirler.
- **Duyurular:** vatandaş tarafında ayrı sayfa (`/Announcements`) ve menü bağlantısı; ilçe aboneliği oradadır. Kurum duyuruları 1–720 saat yayında kalır ve geri çekilebilir. İngilizce çeviri isteğe bağlıdır. Geliştirme ortamında altı başlangıç duyurusu eklenir ve arayüzde ayrıca işaretlenmez.
- **Yakınımdaki sorunlar:** Keşfet sayfasındadır. Görünür sekmede dakikada bir konum alınır, 100 metreden kötü doğrulukta sorgu gönderilmez; sunucu koordinatı saklamadan 500 metre içindeki herkese açık ve aktif kayıtları listeler. HTTPS veya localhost gerekir.
- **Çözüm süreleri:** ana sayfada "Keşfet'ten" bölümünün üstünde, son 90 günde çözülen herkese açık taleplerin kurum bazında süresi ve puanı.
- **Kurum paneli:** panoda memnuniyet dağılımı ve son 30 günün gelen/çözülen özeti; kurum ve yönetici sorun listelerinde (ve haritalarında) numara, adres veya açıklama ile arama ve tarih aralığı filtresi vardır; ayrı bir arşiv sayfası yoktur, kapanan kayıtlar “Kapananlar” sekmesindedir. Haritada işaretçi ve yoğunluk birlikte açılabilir.
- Windows için `start.cmd` geliştirme ortamında migration'ları otomatik uygular.

---
- Yüklenen fotoğraflardaki çekim bilgileri (konum, cihaz, tarih) kaydedilmeden silinir; yalnızca yön bilgisi kalır.
- Ana sayfa: kurumların ortalama dönüş süresi (logolu kartlar) ve “Memnun kullanıcılar” bölümü. Yorum yalnızca sahibi izin verirse kısaltılmış adıyla yayımlanır.
- Giriş yapmamış ziyaretçi de asistanı (kayıt/kullanım soruları, kayıt tutulmaz, IP başına dakikada 10 soru) ve “Yakınımdaki sorunlar” kartını kullanır.
- Duyurular ilçe ve kuruma göre süzülür; ilçe bildirimi tercihi vatandaşın “Ayarlar” sayfasındadır.
- Profil resmi: kullanıcı Ayarlar sayfasından JPG/PNG/WebP yükler veya kaldırır; hesap menüsünde ve yayımlanan yorumlarda görünür. Yakınımdaki sorunlar kendi bildirimlerini de listeler. Ana sayfadaki memnuniyet oranı en fazla %99 gösterilir.
- Ayarlar, profil sayfasının üçüncü sekmesidir (yalnız vatandaş); yakınımdaki sorunlar Keşfet’tedir. Asistan düğmesi kapatılabilir, Ayarlar’dan geri açılır. Mobil alt barda Profil yerine Duyurular vardır.
- Yapay zekâ (Gemini; yanıt yoksa kurallar geçerlidir, form hiçbir zaman ona bağlı değildir):
  - Kategori önerisi açıklama adımından çıkınca istenir; kategori adımında “Önerilen” olarak seçili gelir, vatandaş değiştirebilir.
  - Çözüm (sonra) fotoğrafı: kurum, çözülen talepte fotoğrafı sonradan ekleyebilir (değiştirmek için kaldırıp yeniden ekler); kaldırmak onay ister ve yeniden açılan talepte de mümkündür.
  - Öncelik (Düşük / Normal / Yüksek / Acil): kayıtta kelime kurallarıyla belirlenir, arka planda yapay zekâ günceller; kurum ve yönetici değiştirebilir (rozete dokununca onay penceresi çıkar; elle seçilen korunur). Vatandaş görmez. “En öncelikli” sıralaması önce önceliğe, sonra destek sayısına bakar (6.5.1’deki yalnızca destek sıralamasının yerine).
  - 160 karakterden uzun açıklamaların özeti kurum ve yönetici ekranlarında gösterilir; asıl metin de durur.
  - Kurum her zaman yönlendirme kurallarıyla belirlenir. Kural yoksa yapay zekâ yöneticiye kurum önerir; atamayı yönetici yapar.
  - Benzer talep: 150 m içindeki açık ve herkese açık bildirimler yapay zekâya sorulur; yanıt yoksa 6.5.1 kuralı (aynı kategori) uygulanır.

## 13. Sonraki sürümler için fikirler (şimdi yapılmayacak)

- **Yapay zekâ:** mükerrer sorun tespitinin yapay zekâlı sürümü (fotoğraf ve açıklama benzerliği; yakın konum + aynı kategori kuralı 6.5.1 ile M1'de zaten vardır), açıklama özetleme, yanlış yönlendirme tahmini. Entegrasyon noktası hazır: `RoutingService` ve formun kategori adımı.
- Yol türünü Nominatim yerine OSM yol geometrisinden (Overpass veya yerel veri) daha kesin belirleme.
- E-posta bildirimleri, e-posta doğrulama, şifre sıfırlama
- SignalR ile canlı mesajlaşma ve bildirim
- Bulut depolama + küçük resim üretimi; fotoğrafların yetki kontrollü sunumu
- Alt kategoriler, kurum içi departman ataması, dahili notlar, SLA / hedef çözüm süresi
- Harita üzerinde poligon tabanlı sorumluluk alanları; işaretçi kümeleme
- "Yakınımdakiler" filtresi, PWA (ana ekrana ekleme, çevrimdışı taslak)
- Hesap silme ve veri dışa aktarma (KVKK)
- İstek sınırlama (rate limiting) ve kötüye kullanım bildirimi

### Yayına çıkmadan önce yapılacaklar (proje şu an canlıya alınmayacağı için ertelendi)
- Gizli bilgiler (bağlantı dizesi, yönetici şifresi) ortam değişkeni / gizli depodan okunur; `Seed:AdminPassword` üretimde güçlü ve benzersiz olmalı
- HTTPS/HSTS sıkılaştırması, güvenli çerez ayarları, güvenlik başlıkları
- Rate limiting, kilitleme ve kötüye kullanım koruması gözden geçirilir
- KVKK metinleri (hukuki), çerez/aydınlatma bilgilendirmesi
- Fotoğrafların yetki kontrollü sunumu (Bölüm 6.8) ve son aşamadaki (12, "Birleştirme ve cila") tam güvenlik taraması
- Leaflet ve diğer istemci kütüphanelerinin son kararlı sürüme güncellenmesi (Bootstrap 5.3.9 ve Bootstrap Icons 1.13.2 Faz 0'da güncellendi)
- Giriş formunda kullanıcı numaralandırma: 5 hatalı denemede hesap "kilitlendi" mesajı verdiği için o e-postanın kayıtlı olduğu anlaşılabilir (olmayan e-postalar hiç kilitlenmez). Yayın öncesinde IP/istek bazlı sınırlama (rate limiting) ve gerekirse sahte gecikme/aynı mesaj yaklaşımı değerlendirilir
- Pasif hesap mesajı yalnızca doğru şifreyle gösterilir (Faz 0); yönetici panelinde kullanıcıyı pasif yaparken güvenlik damgasının (security stamp) yenilendiği E1 ve E4'te doğrulanır

---

## 14. Varsayımlar (değiştirilebilir kararlar)

Gereksinimlerde açık olmayan noktalarda aşağıdaki sade varsayımlar yapılmıştır. Değiştirmek isterseniz ilgili bölümü güncelleyin:

1. Sorumluluk alanları **il/ilçe + isteğe bağlı yol türü** bazındadır (harita poligonu değil). Yol türü konumdan otomatik bulunur ve vatandaşa gösterilmez.
2. Kategoriler **tek seviyelidir**.
3. Her sorun için **en az bir fotoğraf zorunludur**.
4. Hizmet verilen il **yalnızca Manisa**'dır; başka konumlardan bildirim kabul edilmez. Yeni iller JSON dosyasına eklenerek açılır.
5. E-posta altyapısı olmadığı için "şifremi unuttum" akışı yoktur; unutulan şifreyi **yönetici sıfırlar**. Kullanıcılar mevcut şifrelerini profilden değiştirebilir.
6. Vatandaş gönderdiği sorunu **düzenleyemez / geri çekemez**.
7. Keşfet'te bildiren kişi **"Ad S."** biçiminde görünür.
8. Yüklenen fotoğraflar `wwwroot/uploads` altında statik sunulur (bkz. 6.8).
9. Proje yakın zamanda canlıya alınmayacak; üretim sıkılaştırması "Yayına çıkmadan önce yapılacaklar" (Bölüm 13) altında ertelendi. Yetkilendirme, sahiplik/izolasyon, anti-forgery, girdi doğrulama ve dosya yükleme kuralları ise her fazda uygulanır ve test edilir.
10. Yerel parolalar `appsettings.Development.json` içindedir ve dosya `.gitignore` ile git dışında tutulur.
11. Kural bulunamayan sorunlar için önce kategorinin **koordinatör kurumu** devreye girer (Büyükşehir gibi); koordinatör kurum ayrı bir rol değildir, yalnızca aktarma yetkisini (6.3) kullanır.
12. Arayüzün görünümü statik demoya (`docs/ui-demo/`) göre yapılır; demo onaylanmış tasarımdır (bkz. 8.0).

---

## 15. Claude Code'a verilecek hazır istemler

**İlk oturum (Faz 0, Mustafa):**
```
docs/PROJECT_PLAN.md dosyasını baştan sona oku. Önce projeyi ve Faz 0 kapsamını
kendi cümlelerinle kısaca özetle, belirsiz gördüğün noktaları sor. Onayımdan sonra
yalnızca Faz 0'ı uygula. Bölüm 0'daki çalışma kurallarına, Bölüm 4.2'deki mimari
ilkelere ve Bölüm 8.0'daki arayüz referansına uy. Bitince kabul kriterlerini doğrula
ve Bölüm 12'deki kutucukları işaretle.
```

**Görevler (X yerine görev kodu: M1…M4 veya E1…E4):**
```
docs/PROJECT_PLAN.md dosyasını oku. X görevini uygula. Ben bu görevin sahibiyim;
12.0'daki sahiplik tablosunun dışındaki dosyalara dokunma, gerekirse önce sor.
Başlamadan önce yapacağın işleri madde madde listele ve hangi dosyaları oluşturup
değiştireceğini söyle. Ekranları docs/ui-demo/ içindeki karşılıklarından al
(Bölüm 8.0); demonun JavaScript'ini değil, görünümünü ve metinlerini taşı.
Yalnızca bu görevin kapsamında kal; listede olmayan paket veya desen ekleme.
Bitince kabul kriterlerini tek tek doğrula, kutucukları işaretle ve özet ver.
```

**Görev sonu gözden geçirme:**
```
X görevinde yazdığın kodu docs/PROJECT_PLAN.md'deki Bölüm 6 (iş kuralları) ve
Bölüm 10 (güvenlik) açısından gözden geçir. Özellikle veri izolasyonu, sahiplik
kontrolleri ve yerelleştirilmemiş sabit metinleri kontrol et. Bulduklarını listele,
düzeltmeden önce bana göster.
```
