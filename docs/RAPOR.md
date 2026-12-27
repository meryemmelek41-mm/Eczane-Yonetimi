# Eczane Yönetimi Otomasyonu — Dönem Projesi Yazılı Raporu

---

## 1. Kapak

- **Üniversite / Bölüm:** [Üniversite / Bölüm Adı]
- **Ders:** Nesne Tabanlı Programlama (2. Sınıf)
- **Proje Adı:** Eczane Yönetimi Otomasyonu (DevExpress WinForms, SQLite ve Gemini Yapay Zeka Destekli)
- **Öğrenci Adı Soyadı:** Meryem Melek Şimşek
- **Öğrenci Numarası:** [Öğrenci Numarası]
- **Teslim / Sunum Tarihi:** 30 Aralık 2026
- **GitHub Deposu:** https://github.com/meryemmelek41-mm/Eczane-Yonetimi

---

## 2. Özet ve Projenin Amacı

Bu projenin amacı, Nesne Tabanlı Programlama (OOP) dersinde öğrenilen sınıf tasarımı, kapsülleme, kalıtım, çok biçimlilik, arayüz (interface), soyut sınıf (abstract class), generic koleksiyonlar ve istisna yönetimi kavramlarını gerçek bir işletme problemi üzerinde bir araya getirmektir.

Konu olarak Türkiye’deki tek konumlu bir serbest eczanenin günlük iş akışları seçilmiştir. Proje; ürün kataloğundan GS1 DataMatrix karekodlu kutu takibine, ecza deposu mal kabulü ve fizikî sayımdan SKT/soğuk zincir kontrolüne, atomik sepet satışı ve karantinalı iadeden reçete inceleme, kurum bildirim takibi, kasa mutabakatı, çok biçimli raporlama, rol tabanlı güvenlik, SQLite trigger denetim izi, yedekleme ve **Google Gemini tabanlı yapay zeka karar destek asistanına** kadar uçtan uca çalışan bir **C# / .NET 10 + DevExpress WinForms** masaüstü uygulaması (ve aynı çekirdek katmanı paylaşan yardımcı bir Blazor web arayüzü) olarak geliştirilmiştir.

### Projeyi Benzerlerinden Ayıran Özgün Katkılar
1. **Finansal Miyad (SKT) Zarar Riski Analizi:** Yaklaşan son kullanma tarihlerini yalnızca gün sayısına göre değil, `Adet × Birim Fiyat` ile hesaplanan **tehlikedeki TL tutarına** göre önceliklendirerek aksiyon önerisi üretir.
2. **Kümülatif Soğuk Zincir İhlal Analizi:** İlaç dolabı bazında tekrarlayan `2–8 °C` sıcaklık sapmalarını ve maksimum derece aşımını kümülatif olarak izler.
3. **Yok İlaç (Bulunamayan Ürün) Talep Radarı:** Stokta olmadığı için karşılanamayan talepleri KVKK’ya uygun olarak (kişisel hasta verisi tutmadan) kaydeder; mal kabul veya kutu girişinde ürün stoğa girdiği anda talebi otomatik **`Karşılandı`** durumuna çekip eczacıya bildirim verir.
4. **Mutabakat Açığı Radarı:** Tamamlanmış satışları ve kapatılmış reçeteleri kurum bildirim tablosuyla çapraz tarayarak bildirimi unutulmuş işlemleri tek tıkla kuyruğa alır.
5. **Hibrit (Bulut + Çevrimdışı Yedekli) Yapay Zeka Asistanı:** Canlı SQLite verilerini okuyarak günlük eczacı aksiyon planı ve reçete bazlı sade Türkçe hasta bilgilendirme/saklama kartı üretir.

> **Güvenlik ve KVKK Notu:** Uygulama tamamen **sentetik (demo)** verilerle çalışır. Gerçek hasta verisi, resmî kurum parolası veya API anahtarı kaynak kodda ve GitHub deposunda tutulmaz.

---

## 3. Kullanılan Teknolojiler

| Kategori | Teknoloji / Kütüphane | Kullanım Amacı |
| --- | --- | --- |
| **Programlama Dili & Platform** | C#, .NET 10 (`net10.0` ve `net10.0-windows`) | Çekirdek iş katmanı, masaüstü, web ve test projeleri |
| **Geliştirme Ortamı** | Visual Studio 2026 (`.slnx` çözüm yapısı) | Masaüstü form geliştirme, hata ayıklama ve çalıştırma |
| **Masaüstü Arayüz (Ana)** | **DevExpress WinForms 26.1** (`XtraForm`, `XtraUserControl`, `XtraTabControl`, `GridControl`, `LookUpEdit`, `DateEdit`, `SpinEdit`, `MemoEdit`, `SimpleButton`, `GroupControl`, `WXI` tema) | Zengin, filtrelenebilir ve modern masaüstü arayüzü |
| **Yardımcı Web Arayüz** | ASP.NET Core Blazor Interactive Server, DevExpress Blazor 26.1 | Aynı çekirdek katman (`Eczane.Core`) üzerinde tarayıcı arayüzü |
| **Veritabanı** | **SQLite** + **ADO.NET (`Microsoft.Data.Sqlite 10.0.8`)** | Kurulum gerektirmeyen ilişkisel veritabanı (WAL, Foreign Key, Trigger) |
| **Yapay Zeka** | **Google Gemini Interactions API (`gemini-4-hydrogen`)** via `HttpClient` + `LocalSmartAssistant` yedek motoru | Canlı stok/miyad/yok-ilaç aksiyon planı, hasta kartı ve soru-cevap |
| **Güvenlik** | `PBKDF2-SHA256` (100.000 iterasyon, 16 bayt rastgele Salt), `FixedTimeEquals` | Sabit parola olmadan iki rollü kimlik doğrulama |
| **Sürüm Kontrolü & CI** | Git, GitHub (12 Release), **GitHub Actions** (`.github/workflows/kontrol.yml`) | Süreç odaklı sürüm takibi ve otomatik derleme/test doğrulaması |

---

## 4. Veritabanı Tasarımı (Tablolar ve İlişkiler / ER Şeması)

Veritabanı **SQLite** üzerinde `PRAGMA foreign_keys = ON`, `PRAGMA journal_mode = WAL` ve uygulamaya özel `PRAGMA application_id = 0x455A4E31` (`EZN1`) ayarlarıyla çalışır. Tüm parasal tutarlar kayan nokta yuvarlama hatasını önlemek için **tam sayı kuruş (`INTEGER`)** olarak, sıcaklık ölçümleri ise **onda bir derece (`INTEGER`, ör. `4,5 °C = 45`)** olarak saklanır.

Toplam **18 ilişkili tablo** bulunmaktadır:

| Grup | Tablo | Açıklama / Kritik Kısıtlar |
| --- | --- | --- |
| Katalog | `products` | `gtin` PK, takip türü (`serialised IN (0,1)`), `price >= 0`, `minimum >= 0` |
| Stok | `stock`, `movements` | `UNIQUE(gtin, serial)`, durum (`Raf/Karantina/Kapalı`), tüm giriş/çıkış/karantina izi |
| Tedarik | `suppliers`, `receiving`, `stock_counts` | `UNIQUE(supplier, document, line)` ile çift fatura satırı engeli, sayım farkı |
| Kalite | `recalls`, `temperatures` | `PRIMARY KEY(gtin, lot)` parti geri çekme ve soğuk zincir ölçümleri |
| Satış | `sales`, `sale_lines`, `shortages` | Satış anındaki fiyat snapshot'ı, `void_day` iade tarihi, yok-ilaç talep listesi |
| Reçete | `prescriptions`, `prescription_lines` | `Taslak/İncelendi/Kapalı/İptal` durum kısıtı, `PRIMARY KEY(reference, gtin)` |
| Kurum | `official_tasks`, `official_task_events` | 13 bildirim türü, `Bekliyor/Demo teyit/Demo ret`, deneme zaman çizelgesi |
| Kasa | `expenses`, `cash_counts` | Nakit giderler, açılış/beklenen/sayılan kasa farkı |
| Denetim | `audit_events` | Trigger tabanlı `INSERT / UPDATE / DELETE` işlem günlüğü (`eczane_actor()`) |

### ER (Varlık-İlişki) Şeması

```mermaid
erDiagram
    products ||--o{ stock : "gtin"
    products ||--o{ recalls : "gtin"
    products ||--o{ shortages : "gtin"
    products ||--o{ prescription_lines : "gtin"
    stock ||--o{ movements : "stock_id"
    stock ||--o{ receiving : "stock_id"
    stock ||--o{ stock_counts : "stock_id"
    stock ||--o{ sale_lines : "stock_id"
    suppliers ||--o{ receiving : "supplier"
    sales ||--o{ sale_lines : "sale_id"
    prescriptions ||--o{ prescription_lines : "reference"
    official_tasks ||--o{ official_task_events : "task_id"

    products {
        TEXT gtin PK
        TEXT name
        TEXT form
        INTEGER minimum
        INTEGER price
        INTEGER serialised
    }
    stock {
        INTEGER id PK
        TEXT gtin FK
        TEXT serial
        TEXT lot
        TEXT expiry
        INTEGER quantity
        TEXT status
    }
    movements {
        INTEGER id PK
        INTEGER stock_id FK
        TEXT type
        INTEGER quantity
        TEXT reference
        TEXT time
    }
    suppliers {
        TEXT code PK
        TEXT name
    }
    receiving {
        INTEGER id PK
        TEXT supplier FK
        TEXT document
        TEXT line
        INTEGER stock_id FK
        INTEGER quantity
        INTEGER unit_cost
    }
    stock_counts {
        INTEGER id PK
        INTEGER stock_id FK
        INTEGER expected
        INTEGER counted
        TEXT reference
    }
    recalls {
        TEXT gtin PK,FK
        TEXT lot PK
        TEXT reference
        INTEGER active
    }
    temperatures {
        INTEGER id PK
        TEXT location
        INTEGER reading
        INTEGER minimum
        INTEGER maximum
        TEXT time
    }
    sales {
        INTEGER id PK
        TEXT reference
        TEXT payment
        INTEGER total
        TEXT day
        TEXT void_day
        TEXT void_reference
    }
    sale_lines {
        INTEGER sale_id PK,FK
        INTEGER stock_id PK,FK
        INTEGER quantity
        INTEGER price
    }
    shortages {
        INTEGER id PK
        TEXT reference
        TEXT gtin FK
        INTEGER quantity
        TEXT note
        TEXT status
        TEXT day
    }
    prescriptions {
        TEXT reference PK
        TEXT channel
        TEXT state
        TEXT day
    }
    prescription_lines {
        TEXT reference PK,FK
        TEXT gtin PK,FK
        INTEGER quantity
    }
    official_tasks {
        INTEGER id PK
        TEXT kind
        TEXT local_reference
        TEXT state
        TEXT simulated_reference
        TEXT updated
    }
    official_task_events {
        INTEGER id PK
        INTEGER task_id FK
        TEXT state
        TEXT simulated_reference
        TEXT time
    }
    expenses {
        TEXT reference PK
        TEXT category
        INTEGER amount
        TEXT day
    }
    cash_counts {
        TEXT reference PK
        TEXT day
        INTEGER opening
        INTEGER expected
        INTEGER counted
    }
    audit_events {
        INTEGER id PK
        TEXT actor
        TEXT area
        TEXT action
        TEXT key
        TEXT time
    }
```

---

## 5. Sınıf Yapısı ve Mimari

Çözüm **katmanlı mimari** ilkesiyle 4 projeye ayrılmıştır:
- `src/Eczane.Core` — İş kuralları, doğrulamalar, SQLite veri erişimi, güvenlik, yedekleme ve yapay zeka servisleri (arayüzden tamamen bağımsız).
- `src/Eczane.WinForms` — Ana **DevExpress WinForms** masaüstü uygulaması.
- `src/Eczane.Web` — Aynı çekirdek katmanı paylaşan yardımcı ASP.NET Core Blazor web arayüzü.
- `tests/Eczane.Checks` — 48 uçtan uca otomatik kabul kontrolü.

### UML Sınıf Diyagramı (Özet)

```mermaid
classDiagram
    class IModuleService {
        <<interface>>
        +string ModuleTitle
        +int CountRecords()
        +string BuildSummary()
    }
    class ICodeDeletable {
        <<interface>>
        +void Delete(string code)
    }
    class ModuleServiceBase {
        <<abstract>>
        #Database Database
        +abstract string ModuleTitle
        +abstract int CountRecords()
        +virtual string BuildSummary()
    }
    IModuleService <|.. ModuleServiceBase
    ModuleServiceBase <|-- Catalog
    ModuleServiceBase <|-- Inventory
    ModuleServiceBase <|-- Procurement
    ModuleServiceBase <|-- Quality
    ModuleServiceBase <|-- Sales
    ModuleServiceBase <|-- Prescriptions
    ModuleServiceBase <|-- Reconciliation
    ModuleServiceBase <|-- Finance
    ModuleServiceBase <|-- Reports
    ModuleServiceBase <|-- PharmacyAiService
    ModuleServiceBase <|-- Audit

    ICodeDeletable <|.. Catalog
    ICodeDeletable <|.. Procurement
    ICodeDeletable <|.. Sales
    ICodeDeletable <|.. Prescriptions
    ICodeDeletable <|.. Finance

    class IReportExporter {
        <<interface>>
        +string FormatName
        +string FileExtension
        +byte[] Export(levels, fefo)
    }
    IReportExporter <|.. CsvReportExporter
    IReportExporter <|.. TextSummaryReportExporter
    Reports --> IReportExporter

    class IAiAssistant {
        <<interface>>
        +string EngineName
        +bool IsConfigured
        +Task~AiResponse~ AskAsync(...)
    }
    IAiAssistant <|.. GeminiCloudAssistant
    IAiAssistant <|.. LocalSmartAssistant
    PharmacyAiService --> IAiAssistant

    class IAuthProvider {
        <<interface>>
        +UserSession Authenticate(user, pass)
    }
    IAuthProvider <|.. EphemeralAccountProvider

    class IBackupService {
        <<interface>>
        +string Backup(dest)
        +string Restore(src)
    }
    IBackupService <|.. Backups

    class ModuleViewBase {
        <<abstract>>
        +event Action DataChanged
        +abstract void ReloadData()
        #void RunAction(action, msg)
    }
    ModuleViewBase <|-- CatalogView
    ModuleViewBase <|-- StockView
    ModuleViewBase <|-- ProcurementView
    ModuleViewBase <|-- QualityView
    ModuleViewBase <|-- SalesView
    ModuleViewBase <|-- PrescriptionView
    ModuleViewBase <|-- ReconciliationView
    ModuleViewBase <|-- FinanceView
    ModuleViewBase <|-- ReportsView
    ModuleViewBase <|-- AiAssistantView
    ModuleViewBase <|-- AuditView
```

### OOP Kavramlarının Projedeki Karşılıkları

| OOP Kavramı | Uygulandığı Yer |
| --- | --- |
| **Sınıflar ve Nesneler** | `Catalog`, `Inventory`, `Sales`, `Quality`, `Prescriptions`, `Reconciliation`, `Finance`, `Reports`, `PharmacyAiService`, `Audit`, `Backups`, `Database`, `Barcode` ve `record` veri modelleri |
| **Kapsülleme (Encapsulation)** | `protected Database`, `private` alan/metotlar, `Gtin.Normalize`, `Money.Kuruş`, `Validate` doğrulamaları ve kontrollü erişim belirleyicileri |
| **Kalıtım (Inheritance)** | 11 iş servisi `ModuleServiceBase` soyut sınıfından; 11 masaüstü ekranı `ModuleViewBase : XtraUserControl` soyut sınıfından; web sayfaları `WorkPage : ComponentBase` sınıfından türetilmiştir |
| **Çok Biçimlilik (Polymorphism)** | `override BuildSummary()` ile `MainForm` üst çubuğunun `IReadOnlyList<IModuleService>` üzerinden dinamik güncellenmesi; `IReportExporter` ve `IAiAssistant` Strategy/Fallback uygulamaları |
| **Arayüzler ve Soyut Sınıflar** | 6 `interface` (`IModuleService`, `ICodeDeletable`, `IReportExporter`, `IAiAssistant`, `IAuthProvider`, `IBackupService`) ve 3 `abstract class` (`ModuleServiceBase`, `ModuleViewBase`, `WorkPage`) |
| **Koleksiyonlar ve Generic Yapılar** | `IReadOnlyList<T>`, `List<T>`, `Dictionary<TKey, TValue>`, `AsyncLocal<T>`, LINQ sorguları |
| **İstisna Yönetimi (`try/catch`)** | Özel `RuleException` sınıfı ile iş kuralı hatalarının `ModuleViewBase.RunAction` ve `WorkPage.Run` içinde merkezi olarak yakalanıp kullanıcıya Türkçe uyarı (`XtraMessageBox` / `StatusMessage`) verilmesi |

---

## 6. Ekran Görüntüleri ile Uygulamanın Tanıtımı

> **Not:** Windows bilgisayarında Visual Studio 2026 ile `Eczane.WinForms` çalıştırılıp `docs/ORNEK.md` senaryosu uygulandıktan sonra alınan ekran görüntüleri aşağıdaki yer tutuculara eklenecektir.

1. **Oturum Açma Penceresi (`LoginForm`):** Rastgele geçici parola ve tek tıkla rol seçimi (`Demo Eczacı Doldur` / `Demo Personel Doldur`).
   - *[Ekran Görüntüsü 1 — LoginForm]*
2. **Ürün Kataloğu (`CatalogView`):** GS1 GTIN doğrulamalı ekleme/güncelleme/silme formu ve otomatik filtreli DevExpress `GridControl`.
   - *[Ekran Görüntüsü 2 — Ürün Kataloğu]*
3. **Stok ve Karekod (`StockView`):** GS1 DataMatrix kutu kabulü, stok listesi ve hareket geçmişi.
   - *[Ekran Görüntüsü 3 — Stok ve Karekod]*
4. **SKT ve Soğuk Zincir (`QualityView`):** Parti geri çekme, karantina, Finansal Miyad Zarar Riski (TL) ve kümülatif soğuk zincir analizi.
   - *[Ekran Görüntüsü 4 — SKT ve Soğuk Zincir]*
5. **Satış, İade ve Yok İlaç Radarı (`SalesView`):** Sepet satışı, karantinalı tam iade ve mal kabulde otomatik eşleşen talep radarı.
   - *[Ekran Görüntüsü 5 — Satış, İade ve Yok İlaç Radarı]*
6. **Reçete, Bildirim ve Kasa (`PrescriptionView`, `ReconciliationView`, `FinanceView`):** Raf stoğu kontrolü, Mutabakat Açığı Radarı ve kasa farkı mutabakatı.
   - *[Ekran Görüntüsü 6 — Reçete / Bildirim / Kasa]*
7. **Raporlar ve Yapay Zeka Asistanı (`ReportsView`, `AiAssistantView`):** CSV/TXT dışa aktarma, Google Gemini günlük aksiyon planı ve hasta bilgilendirme kartı.
   - *[Ekran Görüntüsü 7 — Yapay Zeka Eczane Asistanı]*
8. **Denetim Kaydı ve Yedekleme (`AuditView` — yalnızca Eczacı rolü):** Trigger tabanlı işlem günlüğü ve tek tıkla doğrulanmış SQLite yedekleme/geri yükleme.
   - *[Ekran Görüntüsü 8 — Denetim ve Yedekleme]*

---

## 7. Karşılaşılan Zorluklar ve Çözümler

1. **Finansal Hesaplarda Yuvarlama Sapmaları:** Ondalıklı (`float/double`) aritmetik yerine tüm parasal tutarlar `Money.Kuruş` ile `INTEGER` (kuruş) olarak saklanmış, sıcaklıklar da `0,1 °C` hassasiyetinde tam sayı (`Tenths`) tutulmuştur.
2. **Fiziksel Karekod Okuyucu ve Parantezli Metin Uyumluluğu:** `Barcode.Parse`, hem gerçek okuyucuların gönderdiği `]d2` + görünmez `ASCII 29` (`\u001d`) biçimini hem de test/manuel giriş için parantezli `(01)(21)(17)(10)` biçimini destekleyecek şekilde tasarlanmıştır.
3. **Çapraz Platform Geliştirme (macOS Geliştirme → Windows Sunum):** `.NET 10` `EnableWindowsTargeting` özelliği ve katmanlı mimari sayesinde WinForms projesi macOS üzerinde sıfır derleme hatasıyla doğrulanmış, Windows’ta Visual Studio 2026 ile doğrudan açılacak şekilde hazırlanmıştır.
4. **Sunumda İnternet/API Kesintisi Riski:** Yapay zeka modülü `IAiAssistant` arayüzü arkasında Strategy/Fallback deseniyle kurgulanmış; `GEMINI_API_KEY` yoksa veya bağlantı kesilirse otomatik olarak canlı SQLite verilerini yorumlayan `LocalSmartAssistant` devreye alınmıştır.
5. **WAL Modunda Güvenli SQLite Yedekleme:** Düz `File.Copy` tutarsızlık riski oluşturacağı için SQLite `BackupDatabase` API’si, `PRAGMA application_id`, `quick_check`, `foreign_key_check`, bakım kilidi (`*.sqlite.lock`) ve geri yükleme öncesi otomatik güvenlik kopyası kullanılmıştır.
6. **CSV Injection Güvenliği ve Geçmiş Kasa Bütünlüğü:** Excel formül enjeksiyonuna karşı `=+-@` karakterleri kaçışlandırılmış; iadeler `void_day` gününe yazılarak kapanmış kasa raporlarının bozulması önlenmiştir.

---

## 8. Sonuç, GitHub Repo Bağlantısı, Akademik Dürüstlük ve Kaynaklar

### Sonuç
Proje **12 artımlı sürüm (`v0.1.0` – `v0.12.0`)** halinde geliştirilmiş, **48/48 otomatik kabul testi** başarıyla çalıştırılmış ve GitHub Actions sürekli entegrasyon (CI) hattından yeşil onayla geçmiştir. Katmanlı OOP mimarisi, 18 ilişkili SQLite tablosu, DevExpress WinForms masaüstü arayüzü, rol tabanlı güvenlik/denetim izi, özgün eczane modülleri ve Google Gemini yapay zeka entegrasyonuyla dönem projesi hedefleri eksiksiz karşılanmıştır.

### GitHub Deposu ve Sürümler
- **Depo:** https://github.com/meryemmelek41-mm/Eczane-Yonetimi
- **Sürümler (Releases):** https://github.com/meryemmelek41-mm/Eczane-Yonetimi/releases (`v0.1.0` – `v0.12.0`)

### Yapay Zeka Kullanım Beyanı
Yönergenin 8. maddesi uyarınca: projede yapay zeka hem **uygulama özelliği** olarak (Google Gemini `gemini-4-hydrogen` · `HttpClient` ile canlı stok/miyad/yok-ilaç aksiyon planı ve hasta bilgilendirme kartı üreten asistan modülü) hem de geliştirme sürecinde **kod inceleme, test senaryosu ve dokümantasyon yardımcısı** olarak kullanılmıştır. Tüm mimari kararlar, iş kuralları, doğrulamalar ve test çıktıları kontrol edilerek uygulanmıştır.

### Kaynaklar
1. TİTCK — İlaç Takip Sistemi (İTS) ve Karekod Kılavuzu: https://www.titck.gov.tr/faaliyetalanlari/ilac/ilac-takip-sistemi-its
2. SGK — MEDULA Eczane Uygulaması: https://e.sgk.gov.tr/Uygulamalar/Detay/Medula-Eczane-Uygulamasi-2022-10-31-10-10-16
3. TİTCK — Reçetem ve Ürün Takip Sistemi (ÜTS): https://titck.gov.tr/faaliyetalanlari/tibbicihaz/urun-takip-sistemi-uts
4. TİTCK — Soğuk Zincir Ürünler Duyurusu: https://titck.gov.tr/duyuru/soguk-zincir-urunler-27122018172903
5. KVKK — Özel Nitelikli Kişisel Veriler: https://www.kvkk.gov.tr/Icerik/2051/Ozel-Nitelikli-Kisisel-Veriler
6. Microsoft — .NET 10, Windows Forms ve `Microsoft.Data.Sqlite` Belgeleri: https://learn.microsoft.com/dotnet/
7. DevExpress — WinForms ve Blazor 26.1 Belgeleri: https://docs.devexpress.com/
8. Google AI Studio — Gemini API (Interactions API) Belgeleri: https://aistudio.google.com/docs/
