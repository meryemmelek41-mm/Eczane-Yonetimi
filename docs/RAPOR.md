# Eczane Yönetimi Otomasyonu — Proje Uygulaması ve Dokümantasyonu

---

## Kapak

**FIRAT ÜNİVERSİTESİ**  
**TEKNOLOJİ FAKÜLTESİ**  
**Yazılım Mühendisliği Bölümü**

**YMH219 – NESNE TABANLI PROGRAMLAMA**  
Dersi Proje Uygulaması ve Dokümantasyonu

**Proje Adı:** Eczane Yönetimi Otomasyonu

| Bilgi | Detay |
| --- | --- |
| **Geliştiren** | 250541017 — Meryem Melek ŞİMŞEK |
| **E-posta** | 250541017@firat.edu.tr |
| **Proje Yürütücüleri** | Dr. Öğr. Üyesi V. Cem BAYDOĞAN<br>Arş. Gör. Beyzanur DURMUŞ |
| **Tarih** | ARALIK – 2026 |
| **Sunum Tarihi** | 30 Aralık 2026 |
| **GitHub Deposu** | https://github.com/meryemmelek41-mm/Eczane-Yonetimi |

---

## ÖNSÖZ VE TEŞEKKÜR

Ders kapsamında bu projenin ortaya çıkmasında katkısı olan hocalarıma teşekkür ederim. Bu projeyi gerçekleştirme aşamasında yararlandığım her kaynağı kaynaklar kısmında bildirdiğimi taahhüt ederim.

**Meryem Melek ŞİMŞEK**

---

## 1. GİRİŞ

### 1.1. Projenin Tanıtılması
**Eczane Yönetimi Otomasyonu**, Türkiye’deki tek konumlu bir serbest eczanenin günlük operasyonlarını (ürün kataloğu, GS1 DataMatrix karekodlu kutu takibi, ecza deposu mal kabulü, fizikî sayım, SKT ve soğuk zincir kontrolü, sepet satışı, karantinalı iade, reçete iş akışı, resmî kurum bildirim takibi, kasa mutabakatı, çok biçimli raporlama, rol tabanlı erişim, işlem denetim izi, SQLite yedekleme ve yapay zeka karar destek asistanı) tek bir platformda yöneten **C# / .NET 10 ve DevExpress WinForms** tabanlı masaüstü otomasyon sistemidir. Aynı çekirdek iş katmanını (`Eczane.Core`) paylaşan yardımcı bir **DevExpress Blazor** web arayüzü de çözüm içerisinde yer almaktadır.

### 1.2. Projenin Amacı
Projenin temel amacı, Nesne Tabanlı Programlama (OOP) dersinde öğrenilen sınıf tasarımı, kapsülleme, kalıtım, çok biçimlilik, arayüz (`interface`), soyut sınıf (`abstract class`), generic koleksiyonlar ve istisna yönetimi kavramlarını gerçek bir işletme problemi üzerinde birleştirmektir. Bunun yanında, klasik stok-satış otomasyonlarından farklı olarak eczacının sahada gerçekten ihtiyaç duyduğu şu özgün karar destek özellikleri eklenmiştir:

1. **Finansal Miyad (SKT) Zarar Riski Analizi:** Yaklaşan son kullanma tarihlerini yalnızca gün sayısına göre değil, `Adet × Birim Fiyat` ile hesaplanan **tehlikedeki TL tutarına** göre önceliklendirir.
2. **Kümülatif Soğuk Zincir İhlal Analizi:** İlaç dolabı bazında tekrarlayan `2–8 °C` sıcaklık sapmalarını ve en yüksek derece aşımını kümülatif olarak raporlar.
3. **Yok İlaç (Bulunamayan Ürün) Talep Radarı:** Stokta olmadığı için karşılanamayan talepleri kişisel hasta verisi tutmadan (KVKK uyumlu) kaydeder; mal kabul veya kutu girişinde ürün stoğa girdiği anda talebi otomatik **`Karşılandı`** durumuna çeker.
4. **Mutabakat Açığı Radarı:** Tamamlanmış satışları ve kapatılmış reçeteleri resmî kurum bildirim tablosuyla çapraz tarayarak bildirimi unutulmuş işlemleri tespit eder.
5. **Hibrit Yapay Zeka Asistanı:** Canlı SQLite verilerini okuyarak günlük eczacı aksiyon planı ve reçete bazlı sade Türkçe hasta bilgilendirme/saklama kartı üretir; internet veya API anahtarı yoksa otomatik olarak çevrimdışı yedek motora geçer.

### 1.3. Projenin Kapsamı
Uygulama tek şubeli bir serbest eczanenin iç operasyonlarını ve sentetik (demo) verilerle simüle edilen iş akışlarını kapsar. Gerçek hasta verisi, T.C. kimlik numarası, resmî kurum (İTS, MEDULA, ÜTS, GİB) canlı parolaları ve API anahtarları kaynak kodda veya veritabanında tutulmaz.

Kapsam içinde yer alan 11 ana modül:
1. Ürün Kataloğu (`Catalog`)
2. Stok ve GS1 DataMatrix Karekod (`Inventory`, `Barcode`)
3. Tedarik, Mal Kabul ve Fizikî Sayım (`Procurement`)
4. SKT, Karantina, Parti Geri Çekme ve Soğuk Zincir (`Quality`)
5. Sepet Satışı, Karantinalı Tam İade ve Yok İlaç Radarı (`Sales`)
6. Reçete İş Akışı ve Polifarmasi Uyarısı (`Prescriptions`)
7. Resmî Kurum Bildirim Kuyruğu ve Mutabakat Açığı Radarı (`Reconciliation`)
8. Kasa Mutabakatı, Ödeme Özeti ve Nakit Giderler (`Finance`)
9. Stok/FEFO Raporları ve Çok Biçimli Dışa Aktarma — `.csv`, `.txt`, `.pdf` (`Reports`)
10. Google Gemini Tabanlı Hibrit Yapay Zeka Asistanı (`PharmacyAiService`)
11. Rol Tabanlı Güvenlik, SQLite Trigger Denetim İzi ve Yedekleme/Geri Yükleme (`Security`, `Audit`, `Backups`)

### 1.4. Kullanılacak Teknolojiler

| Kategori | Teknoloji / Kütüphane | Kullanım Amacı |
| --- | --- | --- |
| **Programlama Dili & Platform** | C#, .NET 10 (`net10.0`, `net10.0-windows`) | Çekirdek iş katmanı, masaüstü, web ve otomatik doğrulama testleri |
| **Geliştirme Ortamı** | Visual Studio 2026 (`.slnx` çözüm yapısı) | WinForms geliştirme, derleme, hata ayıklama ve yayınlama |
| **Masaüstü Arayüz (Ana)** | DevExpress WinForms 26.1 (`XtraForm`, `XtraUserControl`, `XtraTabControl`, `GridControl`, `LookUpEdit`, `DateEdit`, `SpinEdit`, `MemoEdit`, `SimpleButton`, `GroupControl`, `XtraPrinting`) | Filtrelenebilir tablolar, formlar, `WXI` tema ve Unicode destekli `.pdf` rapor dışa aktarma |
| **Yardımcı Web Arayüz** | ASP.NET Core Blazor Interactive Server, DevExpress Blazor 26.1 | Aynı çekirdek katmanı paylaşan tarayıcı tabanlı arayüz |
| **Veritabanı** | SQLite + ADO.NET (`Microsoft.Data.Sqlite 10.0.8`) | Kurulumsuz ilişkisel veritabanı (WAL modu, Foreign Key, Trigger, `application_id`) |
| **Yapay Zeka** | Google Gemini Interactions API (`gemini-4-hydrogen`) + `LocalSmartAssistant` | Canlı veriye dayalı aksiyon planı, hasta bilgilendirme kartı ve soru-cevap |
| **Güvenlik** | `PBKDF2-SHA256` (100.000 iterasyon, 16 bayt rastgele salt), `FixedTimeEquals` | Sabit parola barındırmayan iki rollü kimlik doğrulama |
| **Sürüm Kontrolü & CI** | Git, GitHub (`v0.1.0`–`v0.12.0` Releases), GitHub Actions | Artımlı sürüm takibi ve otomatik derleme/test doğrulaması |
| **Kurulum Paketleme** | `dotnet publish` + Inno Setup *(Windows’ta oluşturulacak)* | Tek dosyalık `setup (.exe)` kurulum paketi |

---

## 2. PROJE PLANI

### 2.1. Sistemin Kullanıcıları

Sistemde kimlik doğrulama ile giriş yapan **iki ana aktör** ve operasyonel açıdan dolaylı etkileşim kuran **iki dış aktör** tanımlanmıştır:

| Kullanıcı / Rol | Sistem Yetkisi | Yapabildiği İşlemler |
| --- | --- | --- |
| **Eczacı (`eczaci`)** | Tam Yetki (Yönetici) | 11 modülün tamamına erişir: katalog, stok, tedarik, SKT/soğuk zincir/geri çekme, satış/iade, reçete inceleme/kapama, kurum bildirim takibi, kasa ve gider yönetimi, raporlar (`.csv`/`.txt`/`.pdf`), yapay zeka asistanı, denetim izi ve veritabanı yedekleme/geri yükleme. |
| **Personel (`personel`)** | Kısıtlı Yetki | Yalnızca günlük tezgah ve depo operasyonlarını görür: Ürün Kataloğu, Stok ve Karekod, Tedarik ve Sayım, Satış/İade ve Yok İlaç, Raporlar ve Yapay Zeka Asistanı. Kritik yönetim sekmeleri (SKT/Geri Çekme, Reçete Onayı, Kurum Bildirimleri, Kasa, Denetim ve Yedekleme) gizlidir. |
| **Hasta / Müşteri** *(Dolaylı)* | Sistem dışı | Reçeteli/reçetesiz ürün talebi, satın alma, iade ve yapay zeka tarafından üretilen hasta bilgilendirme kartından yararlanır. Kişisel verisi sistemde tutulmaz. |
| **Ecza Deposu / Resmî Kurum** *(Dolaylı)* | Sistem dışı / Simüle | Mal kabul belgeleri ve 13 farklı resmî kurum bildirim türü (İTS, MEDULA, ÜTS, GİB vb.) sentetik referanslarla simüle edilir. |

### 2.2. GANT İş Akış Diyagramı

Projenin **12 artımlı iş paketi (`v0.1.0` – `v0.12.0`)**, raporlama ve teslim adımlarını kapsayan gerçek zaman çizelgesi aşağıdaki gibidir:

| İş Paketi / Aşama | Sürüm / Çıktı | Planlanan / Gerçekleşen Tarih | Durum |
| --- | --- | --- | --- |
| 01. Ürün Kataloğu ve Temel Altyapı | `v0.1.0` | 13 Aralık 2026 | Tamamlandı |
| 02. GS1 DataMatrix Karekod ve Stok Hareketleri | `v0.2.0` | 13 Aralık 2026 | Tamamlandı |
| 03. Tedarik, Sayım, OOP Mimarisi ve DevExpress WinForms | `v0.3.0` | 13 Aralık 2026 | Tamamlandı |
| 04. SKT, Karantina, Soğuk Zincir ve Finansal Miyad Riski | `v0.4.0` | 14 Aralık 2026 | Tamamlandı |
| 05. Sepet Satışı, Karantinalı İade ve Yok İlaç Radarı | `v0.5.0` | 15 Aralık 2026 | Tamamlandı |
| 06. Reçete İş Akışı, Raf Uygunluğu ve Polifarmasi Uyarısı | `v0.6.0` | 15 Aralık 2026 | Tamamlandı |
| 07. Resmî Kurum Bildirim Kuyruğu ve Mutabakat Radarı | `v0.7.0` | 15 Aralık 2026 | Tamamlandı |
| 08. Kasa Mutabakatı, Nakit Giderler ve Ödeme Özeti | `v0.8.0` | 16 Aralık 2026 | Tamamlandı |
| 09. Raporlar (`IReportExporter`) ve Gemini Yapay Zeka Asistanı | `v0.9.0` | 21 Aralık 2026 | Tamamlandı |
| 10. PBKDF2 İki Rollü Erişim ve Trigger Denetim İzi | `v0.10.0` | 21 Aralık 2026 | Tamamlandı |
| 11. SQLite Yedekleme, Bütünlük Kontrolü ve Geri Yükleme | `v0.11.0` | 23 Aralık 2026 | Tamamlandı |
| 12. 48 Otomatik Kabul Testi, CI ve Dokümantasyon | `v0.12.0` | 27 Aralık 2026 | Tamamlandı |
| 13. Final Raporu, PDF Rapor Çıktısı, Setup (`.exe`) ve Ekran Görüntüleri | Final Teslim | 28–29 Aralık 2026 | Devam Ediyor |
| 14. Proje Sunumu | Sunum | 30 Aralık 2026 | Planlandı |

```mermaid
flowchart LR
    P1["13 Ara: v0.1.0 - v0.3.0<br/>Katalog, GS1, Tedarik, WinForms"] --> P2["14 Ara: v0.4.0<br/>SKT, Soguk Zincir, Miyad Riski"]
    P2 --> P3["15 Ara: v0.5.0 - v0.7.0<br/>Satis, Recete, Kurum Bildirimleri"]
    P3 --> P4["16 Ara: v0.8.0<br/>Kasa ve Giderler"]
    P4 --> P5["21 Ara: v0.9.0 - v0.10.0<br/>Raporlar, AI, Guvenlik, Denetim"]
    P5 --> P6["23 Ara: v0.11.0<br/>Yedekleme ve Geri Yukleme"]
    P6 --> P7["27 Ara: v0.12.0<br/>48 Test, CI ve Dokumantasyon"]
    P7 --> P8["28-29 Ara: Final<br/>PDF Ciktisi, Rapor ve Setup.exe"]
    P8 --> P9["30 Ara<br/>Proje Sunumu"]
```

### 2.3. İşlevsel İhtiyaçlar (Olmazsa Olmazlar)
1. **Ürün Kataloğu CRUD:** GS1 GTIN-13/14 kontrol basamağı doğrulaması, ekleme, güncelleme, takip türü koruma ve stok kaydı olmayan ürünleri silme (`DELETE`).
2. **GS1 DataMatrix Ayrıştırma ve Stok Takibi:** Hem gerçek barkod okuyucunun `]d2` + `ASCII 29` biçimini hem parantezli `(01)(21)(17)(10)` biçimini ayrıştırma; çift seri numarası ve geçmiş SKT engeli.
3. **Tedarik ve Fizikî Sayım:** Tedarikçi yönetimi (bağlı belgesi yoksa silme), fatura satırı tekilliği (`UNIQUE(supplier, document, line)`), sayım farkı kaydı.
4. **Kalite, Karantina ve Soğuk Zincir:** Parti bazlı geri çekme, tekil kutu karantinası/serbest bırakma (aktif geri çekme korumalı), sıcaklık ölçümü ve `2–8 °C` sapma uyarısı.
5. **Atomik Sepet Satışı ve Tam İade:** Tüm satırlar SQLite transaction içinde işlenir; yetersiz stokta tüm sepet geri alınır. Tam iadede kutu tekrar rafa değil **karantinaya** alınır; çift iade engellenir.
6. **Yok İlaç Talep Radarı:** Karşılanamayan ürün taleplerini kaydetme ve mal kabulde otomatik `Karşılandı` işaretleme.
7. **Reçete İş Akışı:** `DEMO-` sentetik referanslı taslak oluşturma, satır ekleme/silme, raf stoğu uygunluk kontrolü, çoklu ilaç (polifarmasi) uyarısı ve durum geçişleri (`Taslak → İncelendi → Kapalı / İptal`).
8. **Resmî Kurum Bildirim Kuyruğu:** 13 farklı bildirim türü, deneme zaman çizelgesi (`Bekliyor / Demo ret / Demo teyit`), teyitsiz kayıt silme ve Mutabakat Açığı Radarı.
9. **Kasa Mutabakatı:** Nakit/kart ayrımı, `void_day` iade tarihiyle geçmiş gün kasa bütünlüğü, nakit gider kaydı (kapanış sonrası silme engeli) ve sayım farkı.
10. **Raporlama ve Dışa Aktarma:** Asgari stok altı ürünlerin sipariş önerisi, karantinasız FEFO listesi; `.csv`, `.txt` ve **`.pdf`** çıktıları.
11. **Yapay Zeka Karar Destek:** Canlı SQLite verilerinden günlük aksiyon planı ve reçete bazlı hasta bilgilendirme kartı üretme.
12. **Güvenlik, Denetim ve Yedekleme:** İki rollü PBKDF2 oturum açma, `AFTER INSERT / UPDATE / DELETE` SQLite trigger denetim izi, bakım kilitli ve bütünlük doğrulamalı SQLite yedekleme/geri yükleme.

### 2.4. İşlevsel Olmayan İhtiyaçlar (İlave Özellikler)
1. **Veri Doğruluğu ve Parasal Güvenlik:** Kayan nokta (`float/double`) yuvarlama hatasını önlemek için tüm tutarlar `INTEGER` kuruş, sıcaklıklar `INTEGER` onda bir derece olarak saklanır.
2. **Güvenlik ve Gizlilik (KVKK):** Gerçek hasta verisi, sabit parola veya API anahtarı saklanmaz; CSV çıktılarında Excel formül enjeksiyonuna (`=+-@`) karşı kaçış uygulanır; parolalar `FixedTimeEquals` ile doğrulanır.
3. **Süreklilik ve Hata Toleransı:** Yapay zeka API kesintisinde veya anahtar yokluğunda uygulama durmaz; `LocalSmartAssistant` devreye girer. WAL modunda düz dosya kopyalamak yerine SQLite `BackupDatabase` API’si ve geri yükleme öncesi güvenlik yedeği kullanılır.
4. **Sürdürülebilir OOP Mimarisi:** İş kuralları (`Eczane.Core`), masaüstü arayüzü (`Eczane.WinForms`), web arayüzü (`Eczane.Web`) ve test projesi (`Eczane.Checks`) birbirinden ayrılmıştır.
5. **Kullanılabilirlik ve Erişilebilirlik:** Türkçe kültür ayarı (`tr-TR`), `dd.MM.yyyy` tarih biçimi, otomatik filtre satırlı DevExpress `GridControl` tabloları ve `WXI` modern tema.
6. **Test Edilebilirlik ve Otomasyon:** 55 uçtan uca kabul kontrolü ve her push işleminde çalışan GitHub Actions sürekli entegrasyon (CI) hattı.

### 2.5. UML Diyagramları

#### 2.5.1. Class (Sınıf) Diyagramı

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

#### 2.5.2. Use-Case (Kullanım Senaryosu) Diyagramı

```mermaid
flowchart LR
    Eczaci(["Eczaci (Tam Yetki)"])
    Personel(["Personel (Kisitli)"])

    subgraph Sistem["Eczane Yonetimi Otomasyonu"]
        UC1["Oturum Ac / Rol Degistir"]
        UC2["Urun Katalogu CRUD"]
        UC3["GS1 Karekod Kabul ve Stok"]
        UC4["Tedarik, Mal Kabul ve Sayim"]
        UC5["Sepet Satisi, Iade ve Yok Ilac"]
        UC6["Raporlama (CSV / TXT / PDF)"]
        UC7["Yapay Zeka Asistani"]
        UC8["SKT, Karantina, Geri Cekme, Soguk Zincir"]
        UC9["Recete Is Akisi ve Polifarmasi"]
        UC10["Kurum Bildirim ve Mutabakat Radari"]
        UC11["Kasa Mutabakati ve Giderler"]
        UC12["Denetim Izi ve Yedekleme / Geri Yukleme"]
    end

    Personel --> UC1
    Personel --> UC2
    Personel --> UC3
    Personel --> UC4
    Personel --> UC5
    Personel --> UC6
    Personel --> UC7

    Eczaci --> UC1
    Eczaci --> UC2
    Eczaci --> UC3
    Eczaci --> UC4
    Eczaci --> UC5
    Eczaci --> UC6
    Eczaci --> UC7
    Eczaci --> UC8
    Eczaci --> UC9
    Eczaci --> UC10
    Eczaci --> UC11
    Eczaci --> UC12
```

#### 2.5.3. Activity (Aktivite) Diyagramı — Atomik Sepet Satışı ve İade Akışı

```mermaid
flowchart TD
    A(["Basla"]) --> B["Karekod veya stoktan urunleri sepete ekle"]
    B --> C["Odeme yontemini sec (Nakit / Kart)"]
    C --> D["SQLite Transaction baslat"]
    D --> E{"Tum satirlar icin raf stogu yeterli mi ve SKT gecerli mi?"}
    E -- "Hayir" --> F["Transaction geri al (Rollback)"]
    F --> G["Kullaniciya RuleException uyarisi goster"]
    G --> H(["Bitis (Satis Olusmadi)"])
    E -- "Evet" --> I["sales ve sale_lines kayitlarini olustur"]
    I --> J["stock miktarini dus ve movements kaydi yaz"]
    J --> K["Trigger ile audit_events kaydi ekle"]
    K --> L["Transaction onayla (Commit)"]
    L --> M{"Iade talep edildi mi?"}
    M -- "Hayir" --> N(["Bitis (Satis Tamamlandi)"])
    M -- "Evet" --> O["void_day ve void_reference ata"]
    O --> P["Urunu rafa degil Karantina durumuna al"]
    P --> N
```

#### 2.5.4. Sequence (Sıra) Diyagramı — Mal Kabul ve Yok İlaç Otomatik Eşleşmesi

```mermaid
sequenceDiagram
    actor U as Eczaci / Personel
    participant V as StockView / ProcurementView
    participant P as Procurement / Inventory
    participant B as Barcode.Parse
    participant DB as SQLite (WAL)
    participant T as SQLite Triggers

    U->>V: GS1 karekod ve belge bilgisi gir
    V->>P: Accept(...) / ReceiveBox(code, ref)
    P->>B: Parse(code)
    B-->>P: ParsedBarcode (GTIN, Serial, Lot, Expiry)
    P->>DB: Transaction baslat ve cift kayit/SKT kontrol et
    DB-->>P: Uygun
    P->>DB: stock ve movements INSERT
    DB->>T: AFTER INSERT tetikle
    T->>DB: audit_events INSERT (eczane_actor)
    P->>DB: shortages tablosunda 'Bekliyor' kayitlarini 'Karsilandi' yap
    DB-->>P: Karsilanan talep sayisi
    P->>DB: Transaction Commit
    P-->>V: Basarili + LastFulfilledShortages bilgisi
    V-->>U: XtraMessageBox bildirim ve tablo yenileme
```

#### 2.5.5. Interaction (Etkileşim) Diyagramı — Hibrit Yapay Zeka Karar Destek Akışı

```mermaid
sequenceDiagram
    actor E as Eczaci
    participant AV as AiAssistantView
    participant S as PharmacyAiService
    participant DB as Live Data (Reports/Quality/Sales)
    participant G as GeminiCloudAssistant
    participant L as LocalSmartAssistant

    E->>AV: "Gunluk Aksiyon Plani" veya soru gonder
    AV->>S: GenerateActionPlanAsync() / AskAsync()
    S->>DB: Kritik stok, miyad riski, yok-ilac, acik mutabakat oku
    DB-->>S: Anlik eczane ozeti (kisisel veri yok)
    alt GEMINI_API_KEY tanimli ve ag erisimi var
        S->>G: AskAsync(soru, eczaneBaglami)
        G-->>S: AiResponse (Gemini cevabi)
    else Anahtar yok veya baglanti hatasi
        S->>L: AskAsync(soru, eczaneBaglami)
        L-->>S: AiResponse (Cevrimdisi kural tabanli cevap)
    end
    S-->>AV: AiResponse (EngineName + Answer)
    AV-->>E: Yaniti ve kullanilan motor bilgisini goster
```

---

## 3. PROJE GERÇEKLEŞTİRİLMESİ

### 3.1. Modüllerin ve Tüm Formların Tasarımı

Masaüstü uygulaması **`MainForm` (`XtraForm`)** içinde **`XtraTabControl`** sekmeleriyle organize edilmiş 11 `ModuleViewBase` ekranı ve açılışta gösterilen **`LoginForm`** penceresinden oluşur. Her ekran ortak olarak `ReloadData()`, `DataChanged` olayı ve merkezi `RunAction()` hata yönetimi (`XtraMessageBox`) mekanizmasını kullanır.

> **Not:** Windows bilgisayarında Visual Studio 2026 ile `Eczane.WinForms` çalıştırılıp `docs/ORNEK.md` demo senaryosu uygulandıktan sonra her formun gerçek ekran görüntüsü aşağıya yerleştirilecektir.

1. **Oturum Açma Penceresi (`LoginForm`):** Rastgele üretilen geçici parola ile PBKDF2 doğrulama yapar; demo modunda `Demo Eczacı Doldur (Tam Yetki)` ve `Demo Personel Doldur (Kısıtlı)` butonlarıyla hızlı test girişi sağlar.
   - *[Ekran Görüntüsü 1 — LoginForm]*
2. **Ana Pencere ve Üst Özet Çubuğu (`MainForm`):** Kullanıcının rolüne göre sekmeleri dinamik oluşturur ve `IReadOnlyList<IModuleService>` üzerinden çok biçimli (`override BuildSummary()`) canlı durum çubuğunu günceller.
   - *[Ekran Görüntüsü 2 — MainForm]*
3. **Ürün Kataloğu (`CatalogView`):** GTIN doğrulamalı ürün ekleme/güncelleme, stok görmemiş kartı silme (`DELETE`) ve otomatik filtreli DevExpress `GridControl`.
   - *[Ekran Görüntüsü 3 — CatalogView]*
4. **Stok ve Karekod (`StockView`):** GS1 DataMatrix kutu kabulü, seri/parti/SKT takibi, raf ve karantina durum listesi ile stok hareket geçmişi.
   - *[Ekran Görüntüsü 4 — StockView]*
5. **Tedarik ve Sayım (`ProcurementView`):** Ecza deposu tanımlama/silme, fatura satırı tekilliği korumalı mal kabul ve fizikî sayım farkı ekranı.
   - *[Ekran Görüntüsü 5 — ProcurementView]*
6. **SKT ve Soğuk Zincir (`QualityView` — yalnızca Eczacı):** Parti geri çekme, kutu karantinası, **Finansal Miyad Zarar Riski (TL)** ve **kümülatif soğuk zincir ihlal analizi**.
   - *[Ekran Görüntüsü 6 — QualityView]*
7. **Satış, İade ve Yok İlaç Radarı (`SalesView`):** Sepet satışı (`Nakit / Kart`), karantinalı tam iade ve mal kabulde otomatik `Karşılandı` durumuna geçen Yok İlaç Talep Radarı.
   - *[Ekran Görüntüsü 7 — SalesView]*
8. **Reçete İş Akışı (`PrescriptionView` — yalnızca Eczacı):** Sentetik `DEMO-` reçete taslağı, kalem ekleme/silme, raf stoğu uygunluk kontrolü, polifarmasi uyarısı ve durum geçişleri.
   - *[Ekran Görüntüsü 8 — PrescriptionView]*
9. **Kurum Bildirim Takibi (`ReconciliationView` — yalnızca Eczacı):** 13 bildirim türü için kuyruk, deneme zaman çizelgesi, teyitsiz kayıt silme ve **Mutabakat Açığı Radarı**.
   - *[Ekran Görüntüsü 9 — ReconciliationView]*
10. **Kasa ve Giderler (`FinanceView` — yalnızca Eczacı):** Günlük nakit/kart özeti, `void_day` iade tarihi hesabı, nakit gider girişi/silme (kapanış korumalı) ve kasa sayım farkı.
    - *[Ekran Görüntüsü 10 — FinanceView]*
11. **Raporlar ve FEFO (`ReportsView`):** Asgari stok sipariş önerileri, FEFO raf listesi ve `.csv`, `.txt` ile **`.pdf`** dışa aktarma butonları.
    - *[Ekran Görüntüsü 11 — ReportsView]*
12. **Yapay Zeka Asistanı (`AiAssistantView`):** İsteğe bağlı Gemini API anahtarı alanı, `Günlük Aksiyon Planı`, `Reçete Hasta Kartı`, serbest soru-cevap ve aktif motor göstergesi.
    - *[Ekran Görüntüsü 12 — AiAssistantView]*
13. **Denetim ve Yedekleme (`AuditView` — yalnızca Eczacı):** SQLite trigger tabanlı ekleme/güncelleme/silme işlem günlüğü ve bakım kilitli, bütünlük doğrulamalı tek tıkla yedekleme/geri yükleme.
    - *[Ekran Görüntüsü 13 — AuditView]*

### 3.2. Veritabanı Tasarımı (ER Diyagramı)

Veritabanı **SQLite** üzerinde `PRAGMA foreign_keys = ON`, `PRAGMA journal_mode = WAL` ve uygulamaya özel `PRAGMA application_id = 0x455A4E31` (`EZN1`) ayarlarıyla çalışır. Toplam **18 ilişkili tablo** bulunmaktadır:

| Grup | Tablo | Açıklama / Kritik Kısıtlar |
| --- | --- | --- |
| Katalog | `products` | `gtin` PK, takip türü (`serialised IN (0,1)`), `price >= 0`, `minimum >= 0` |
| Stok | `stock`, `movements` | `UNIQUE(gtin, serial)`, durum (`Raf/Karantina/Kapalı`), tüm giriş/çıkış/karantina izi |
| Tedarik | `suppliers`, `receiving`, `stock_counts` | `UNIQUE(supplier, document, line)` ile çift fatura satırı engeli, sayım farkı |
| Kalite | `recalls`, `temperatures` | `PRIMARY KEY(gtin, lot)` parti geri çekme ve soğuk zincir ölçümleri |
| Satış | `sales`, `sale_lines`, `shortages` | Fiyat snapshot’ı, `void_day` iade tarihi, yok-ilaç talep listesi |
| Reçete | `prescriptions`, `prescription_lines` | `Taslak/İncelendi/Kapalı/İptal` durum kısıtı, `PRIMARY KEY(reference, gtin)` |
| Kurum | `official_tasks`, `official_task_events` | 13 bildirim türü, `Bekliyor/Demo teyit/Demo ret`, deneme zaman çizelgesi |
| Kasa | `expenses`, `cash_counts` | Nakit giderler, açılış/beklenen/sayılan kasa farkı |
| Denetim | `audit_events` | Trigger tabanlı `INSERT / UPDATE / DELETE` günlüğü (`eczane_actor()`) |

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

### 3.3. Çıktılar & Raporlar (`.pdf` dahil)

`Reports` modülü `IReportExporter` arayüzü ve DevExpress `XtraPrinting` altyapısı ile **üç farklı dosya biçiminde** çıktı üretir:

| Çıktı Biçimi | Üretim Yöntemi | İçerik ve Güvenlik Özelliği |
| --- | --- | --- |
| **PDF Raporu (`.pdf`)** | `ReportsView` içinde DevExpress `CompositeLink` (`PrintingSystem.ExportToPdf`) | Tek belgede başlık + tarih + özet metrikler + Asgari Stok & Sipariş Önerileri tablosu + FEFO Raf Stokları tablosu (tam Türkçe Unicode karakter destekli). |
| **CSV Tablo (`.csv`)** | `CsvReportExporter : IReportExporter` | UTF-8 BOM’lu Excel uyumlu tablo; `=+-@` karakterleriyle başlayan hücrelere formül enjeksiyonu koruması uygulanır. |
| **Yönetici Özeti (`.txt`)** | `TextSummaryReportExporter : IReportExporter` | Kritik stok listesi ve ilk çıkacak 15 FEFO kutusunun düz metin özeti. |

- *[Ekran Görüntüsü 14 — Uygulamadan Üretilen `.pdf` Rapor Çıktısı]*
- *[Ekran Görüntüsü 15 — `.csv` ve `.txt` Rapor Çıktıları]*

---

## 4. PROJEDE ÖNGÖRÜLEN EKSİKLİKLER

### 4.1. Proje Planında Yer Alan Ancak Kapsam Dışı / Eksik Kalan Kısımlar
1. **Canlı Resmî Kurum Entegrasyonları (İTS, MEDULA, ÜTS, GİB):** Bu servisler gerçek eczacı e-imzası, kurum sözleşmesi ve yetkili test anahtarı gerektirdiğinden bu projede sentetik/simüle görev kuyruğu olarak gerçekleştirilmiştir.
2. **Fiziksel Donanım Testi:** Gerçek USB GS1 karekod okuyucu, yazarkasa POS cihazı ve IoT buzdolabı sıcaklık sensörüyle saha doğrulaması yapılmamıştır; karekod ayrıştırıcı `]d2` + `ASCII 29` biçimini yazılım testleriyle doğrular.
3. **Eczane İçi Çok Bilgisayarlı Ağ Kullanımı:** Uygulama tek konumlu SQLite veritabanı için tasarlanmıştır; eşzamanlı çok terminal için istemci-sunucu veritabanına (ör. PostgreSQL) geçiş gerekir.

### 4.2. Projeye Eklenmesi İçeriği Zenginleştirecek Modüller
1. **Kısmi İade ve Miadı Yaklaşan Takas Modülü:** Mevcut tam iade yapısına ek olarak tekil satır iadesi ve ecza deposu iade/takas fişi takibi.
2. **Çok Faktörlü Kimlik Doğrulama (MFA) ve Kalıcı Kullanıcı Yönetimi:** Gerçek işletme ortamında e-posta/TOTP doğrulama ve rol bazlı izin matrisi.
3. **e-Fatura / Z Raporu ve Muhasebe Aktarımı:** Mali entegratör API’si üzerinden otomatik fatura ve gün sonu raporlama.
4. **Şifreli Bulut Yedekleme:** Yerel yedeklerin otomatik zamanlamayla AES şifreli olarak bulut depolamaya kopyalanması.
5. **Grafikli Yönetici Paneli (Dashboard):** DevExpress `ChartControl` ile aylık ciro, kategori bazlı satış ve soğuk zincir zaman serisi grafikleri.
6. **SMS / WhatsApp Kronik İlaç Hatırlatıcı:** KVKK açık rızasıyla çalışan isteğe bağlı hasta hatırlatma modülü.

---

## 5. PROJE TESLİM

Proje kaynak kodları (`src/`, `tests/`, `docs/`) GitHub deposunda yayınlanmaktadır. Buna ek olarak masaüstü uygulamasının Windows bilgisayarlarda Visual Studio veya .NET SDK gerektirmeden kurulabilmesi için **`setup (.exe)`** kurulum paketi hazırlanacaktır.

### Kurulum Paketinin Oluşturulması ve Adım Adım Kurulum *(Windows’ta Doldurulacak)*
1. Release yayınlama komutu:
   ```powershell
   dotnet publish src/Eczane.WinForms/Eczane.WinForms.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64
   ```
2. `installer/EczaneSetup.iss` dosyası Inno Setup Compiler ile derlenerek `EczaneYonetimi-Setup.exe` dosyası oluşturulur.
3. Kurulum adımları:
   - **Adım 1:** `EczaneYonetimi-Setup.exe` dosyası çalıştırılır ve karşılama ekranı onaylanır.
     - *[Ekran Görüntüsü 16 — Kurulum Başlangıç Ekranı]*
   - **Adım 2:** Hedef kurulum klasörü ve masaüstü kısayolu seçilir.
     - *[Ekran Görüntüsü 17 — Kurulum Klasörü ve Seçenekler]*
   - **Adım 3:** Dosya kopyalama tamamlanıp `Bitir` ile uygulama başlatılır.
     - *[Ekran Görüntüsü 18 — Kurulum Tamamlandı ve İlk Açılış]*

---

## 6. SONUÇ

### Projenin Genel Değerlendirmesi
- **Artıları:**
  - Nesne tabanlı programlama ilkelerinin tamamı (6 `interface`, 3 `abstract class`, 11 iş servisi ve 11 masaüstü ekranı kalıtımı, çok biçimlilik, kapsülleme, generic yapılar ve özel istisna yönetimi) gerçek bir iş probleminde somut olarak uygulanmıştır.
  - 18 ilişkili SQLite tablosu, WAL modu, trigger tabanlı denetim izi ve bütünlük doğrulamalı yedekleme mekanizması sayesinde veri tutarlılığı yüksektir.
  - Finansal miyad zarar riski, kümülatif soğuk zincir analizi, yok-ilaç talep radarı, mutabakat açığı radarı ve çevrimdışı yedekli Gemini yapay zeka asistanı gibi sahaya özgü katma değerli özellikler barındırır.
  - 55/55 otomatik kabul testi ve GitHub Actions CI ile sürekli doğrulama yapılmıştır.
- **Eksileri:**
  - Canlı İTS/MEDULA/ÜTS/GİB entegrasyonları yetki kısıtı nedeniyle simülasyon seviyesindedir.
  - Tek konumlu SQLite yapısı çok şubeli/çok terminalli zincir eczaneler için doğrudan uygun değildir.
  - Görsel grafik (dashboard chart) ve kısmi iade özellikleri geliştirme takvimi dışında kalmıştır.
- **Tercih Edilme Sebebi:** Kurulumu hafif olması, internet kesilse bile yerel SQLite ve yedek yapay zeka motoruyla çalışabilmesi, eczacının gerçek mali/stok risklerini tek ekranda görünür kılması ve KVKK açısından hassas hasta verisi saklamaması nedeniyle tercih edilebilir bir çözümdür.

### Geliştirme Süresinin Katkısı
Bu proje süresince yalnızca teorik OOP kavramlarını kodlamayı değil; bir yazılımı baştan sona katmanlı mimariyle planlamayı, sürüm kontrolü (`Git`/`GitHub Releases`) ve sürekli entegrasyon (`GitHub Actions`) kullanmayı, gerçek zamanlı veri bütünlüğü (transaction, foreign key, trigger, WAL yedekleme) tasarlamayı ve dış API kesintilerine dayanıklı hibrit yapay zeka entegrasyonu kurmayı uygulamalı olarak öğrendim. Ayrıca çapraz platform geliştirme (`macOS` geliştirme + `Windows` DevExpress WinForms doğrulama) deneyimi kazandım.

---

## 7. KAYNAKLAR

1. Proje GitHub Deposu (Kaynak Kodlar ve Sürümler): https://github.com/meryemmelek41-mm/Eczane-Yonetimi
2. GitHub Releases (`v0.1.0` – `v0.12.0`): https://github.com/meryemmelek41-mm/Eczane-Yonetimi/releases
3. TİTCK — İlaç Takip Sistemi (İTS) ve Karekod Kılavuzu: https://www.titck.gov.tr/faaliyetalanlari/ilac/ilac-takip-sistemi-its
4. SGK — MEDULA Eczane Uygulaması: https://e.sgk.gov.tr/Uygulamalar/Detay/Medula-Eczane-Uygulamasi-2022-10-31-10-10-16
5. TİTCK — Ürün Takip Sistemi (ÜTS): https://titck.gov.tr/faaliyetalanlari/tibbicihaz/urun-takip-sistemi-uts
6. TİTCK — Soğuk Zincir Ürünler Duyurusu: https://titck.gov.tr/duyuru/soguk-zincir-urunler-27122018172903
7. KVKK — Özel Nitelikli Kişisel Veriler: https://www.kvkk.gov.tr/Icerik/2051/Ozel-Nitelikli-Kisisel-Veriler
8. Microsoft — .NET 10, Windows Forms ve `Microsoft.Data.Sqlite` Belgeleri: https://learn.microsoft.com/dotnet/
9. DevExpress — WinForms ve Blazor 26.1 Belgeleri: https://docs.devexpress.com/
10. Google AI Studio — Gemini API (Interactions API) Belgeleri: https://aistudio.google.com/docs/
11. Inno Setup — Windows Installer Oluşturma Aracı: https://jrsoftware.org/isinfo.php

### Yapay Zeka Kullanım Beyanı
Bu projede yapay zeka hem **uygulama özelliği** olarak (Google Gemini `gemini-4-hydrogen` ve çevrimdışı `LocalSmartAssistant` yedek motoruyla canlı stok/miyad/yok-ilaç aksiyon planı ve hasta bilgilendirme kartı üreten asistan modülü) hem de geliştirme sürecinde **kod inceleme, test senaryosu ve dokümantasyon yardımcısı** olarak kullanılmıştır. Tüm mimari kararlar, iş kuralları, doğrulamalar ve test çıktıları kontrol edilerek uygulanmıştır.
