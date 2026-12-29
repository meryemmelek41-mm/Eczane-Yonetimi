<p align="center">
  <img src="src/Eczane.WinForms/Assets/logo.png" alt="Eczane Yönetimi Otomasyonu Logosu" width="108" />
</p>

# Eczane Yönetimi Otomasyonu

Türkiye’deki bir serbest eczane için **C#**, **.NET 10**, **Windows Forms (DevExpress WinForms 26.1)**, **SQLite (ADO.NET)** ve **Google Gemini Yapay Zeka API (`HttpClient`)** kullanılarak nesne tabanlı (OOP) ve katmanlı mimaride geliştirilen masaüstü (ve yardımcı web) eczane otomasyon uygulaması.

> **Önemli Not:** Bu uygulama eğitim ve gösterim amaçlı sentetik verilerle çalışır. Gerçek hasta verisi, resmî kurum parolası veya API anahtarı kaynak kodda yer almaz.

---

## Öne Çıkan ve Özgün Özellikler

- **Ürün Kataloğu & GS1 Barkod Doğrulaması:** 8/12/13/14 haneli barkodlarda GS1 Modulo-10 kontrol basamağı doğrulaması, kutu/adet takip türü sabitleme ve kuruş bazlı tam sayı para birimi (`Money.Kuruş`).
- **GS1 DataMatrix Karekod ve Tekil Kutu Takibi:** Hem fiziksel karekod okuyucu biçimini (`]d2` + `ASCII 29`) hem de okunabilir parantezli `(01)(21)(17)(10)` biçimini ayrıştırır; `UNIQUE(gtin, serial)` ile mükerrer kutuyu engeller.
- **Finansal Miyad (SKT) Zarar Riski & Kümülatif Soğuk Zincir Analizi:** 60 gün içinde SKT’si dolacak stokları parasal zarar tutarına (`TL`) göre risk sınıflarına ayırır; ilaç dolaplarındaki tekrarlayan `2–8 °C` sapmalarını konum bazında kümülatif olarak raporlar.
- **Yok İlaç (Bulunamayan Ürün) Talep Radarı:** Stokta olmadığı için karşılanamayan talepleri KVKK’ya uygun şekilde (kişisel veri tutmadan) kaydeder; mal kabul veya kutu girişinde ürün stoğa girdiği anda talebi otomatik **`Karşılandı`** olarak işaretleyip eczacıya bildirim verir.
- **Reçete İş Akışı & Polifarmasi Kontrolü:** `Taslak → İncelendi → Kapalı / İptal` durum makinesi, her reçete kalemi için canlı raf stoğu uygunluğu kontrolü ve çoklu ilaç bilgilendirme uyarısı.
- **Kurum Bildirim Kuyruğu & Mutabakat Açığı Radarı:** İTS, MEDULA, Reçetem, ÜTS ve GİB bildirim takibi, deneme zaman çizelgesi ve bildirimi unutulmuş satış/reçeteleri tek tıkla kuyruğa alma.
- **Google Gemini Yapay Zeka Eczane Asistanı (`HttpClient`):** `gemini-4-hydrogen` modeliyle canlı veritabanı verileri üzerinden günlük eczacı aksiyon planı, sade Türkçe hasta bilgilendirme/saklama kartı ve doğal dille soru-cevap üretir; çevrimdışı ortamlarda yerel karar motoruna otomatik geçiş yapar.
- **PBKDF2-SHA256 Rol Yetkilendirmesi, Trigger Denetim İzi & Yedekleme:** `Eczacı` (tam yetki) ve `Personel` (kısıtlı yetki) rolleri, SQLite `AFTER INSERT / UPDATE / DELETE` tetikleyicileriyle otomatik denetim izi ve 4 aşamalı bütünlük doğrulamalı SQLite yedekleme/geri yükleme.

---

## Kullanılan Teknolojiler ve Mimari

| Katman | Proje | Teknolojiler |
| --- | --- | --- |
| **Çekirdek İş Mantığı ve Veri Erişimi** | `src/Eczane.Core` | C# / .NET 10, `Microsoft.Data.Sqlite` (ADO.NET, WAL, Foreign Keys, Triggers), `HttpClient` (Gemini Interactions API) |
| **Masaüstü Arayüz (Ana Uygulama)** | `src/Eczane.WinForms` | Windows Forms, **DevExpress WinForms 26.1** (`XtraForm`, `XtraUserControl`, `XtraTabControl`, `GridControl`, `LookUpEdit`, `DateEdit`, `SpinEdit`, `MemoEdit`) |
| **Yardımcı Web Arayüzü** | `src/Eczane.Web` | ASP.NET Core Blazor Interactive Server, DevExpress Blazor 26.1 |
| **Otomatik Doğrulama Testleri** | `tests/Eczane.Checks` | 55 uçtan uca iş kuralı, OOP, güvenlik, yapay zeka, demo veri, karekod ve yedekleme kabul kontrolü |

### Nesne Tabanlı Programlama (OOP) Yapısı
- **Arayüzler (`interface`):** `IModuleService`, `ICodeDeletable`, `IReportExporter`, `IAiAssistant`, `IAuthProvider`, `IBackupService`
- **Soyut Sınıflar ve Kalıtım (`abstract class`):** İş katmanında `ModuleServiceBase` (11 servis sınıfı miras alır); masaüstü arayüzde `ModuleViewBase : XtraUserControl` (11 DevExpress ekranı miras alır)
- **Çok Biçimlilik (`virtual` / `override` & Strategy):** Her modülün `BuildSummary()` özeti, `CsvReportExporter` / `TextSummaryReportExporter` dışa aktarıcıları ve `GeminiCloudAssistant` / `LocalSmartAssistant` yapay zeka motorları
- **Kapsülleme & İstisna Yönetimi:** `protected Database`, `private` doğrulama metotları, `RuleException` özel iş kuralı istisnası ve merkezi `try/catch` yönetimi

---

## Kurulum ve Çalıştırma

### Gereksinimler
- **Visual Studio 2026** (`.NET masaüstü geliştirme` iş yükü ile) veya **.NET 10 SDK**
- **DevExpress 26.1** (30 günlük ücretsiz deneme veya geçerli lisans; bkz. [DevExpress lisans kurulumu](https://docs.devexpress.com/GeneralInformation/405494/trial-register/set-up-your-dev-express-license-key))

### 1. Masaüstü Uygulamasını Çalıştırma (Windows / Visual Studio 2026)
1. `Eczane.slnx` dosyasını Visual Studio 2026 ile açın.
2. Solution Explorer’da **`Eczane.WinForms`** projesini **Başlangıç Projesi (Startup Project)** olarak seçip **`F5`** tuşuna basın (veya terminalden `dotnet run --project src/Eczane.WinForms` çalıştırın).
3. Açılan **Oturum Aç** penceresinde her açılışta rastgele üretilen geçici demo hesaplarını (`Demo Eczacı Doldur` / `Demo Personel Doldur`) kullanarak giriş yapabilirsiniz.

### 2. Google Gemini Yapay Zeka API Anahtarı (İsteğe Bağlı Bulut Modu)
API anahtarı güvenliği gereği kaynak koda eklenmemiştir. Canlı Google Gemini bulut yanıtları için:
- Proje kök dizininde `.gitignore` ile korunan `.env` dosyasına `GEMINI_API_KEY=anahtariniz` yazın, **veya**
- Uygulama içindeki **10. Yapay Zeka Asistanı** sekmesindeki maskeli oturum kutusuna girin (yalnızca bellekte tutulur). Anahtar girilmezse çevrimdışı yerel karar motoru devreye girer.

### 3. Yardımcı Web Arayüzünü Çalıştırma
```bash
dotnet restore Eczane.slnx
dotnet run --project src/Eczane.Web -- --urls http://localhost:5080 --Eczane:DemoAccess=true
```

### 4. Uçtan Uca Otomatik Doğrulama Testlerini Çalıştırma
```bash
dotnet build Eczane.slnx
dotnet run --project tests/Eczane.Checks
```

---

## Dokümantasyon

- [Dönem Projesi Yazılı Rapor Taslağı (ER & UML dahil)](docs/RAPOR.md)
- [12 Aşamalı Geliştirme Geçmişi](docs/PAKETLER.md)
- [Sentetik Örnek Demo Akışı](docs/ORNEK.md)
- [Türkiye Serbest Eczane Gereksinimleri ve Resmî Kaynaklar](docs/ARASTIRMA.md)
- [Yedekleme ve Geri Yükleme Kılavuzu](docs/YEDEK.md)
