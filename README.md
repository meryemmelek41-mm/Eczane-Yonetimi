# Eczane Yönetimi

Türkiye’deki bir serbest eczane için C#, .NET 10, **Windows Forms (DevExpress WinForms 26.1)**, ASP.NET Core Blazor ve SQLite ile katmanlı nesne tabanlı mimaride geliştirilen otomasyon uygulaması.

## Masaüstü Uygulamasını Çalıştırma (Visual Studio 2026 / Windows)

`Eczane.slnx` çözümünü Visual Studio 2026 ile açıp **`Eczane.WinForms`** projesini başlangıç projesi olarak çalıştır (`F5`), veya komut satırından başlat:

```bash
dotnet restore Eczane.slnx
dotnet run --project src/Eczane.WinForms
```

## Web Arayüzü ile Çalıştırma

```bash
dotnet run --project src/Eczane.Web -- --urls http://localhost:5080
```

Tarayıcıda `http://localhost:5080` adresini aç. SQLite veritabanı ilk çalıştırmada `src/Eczane.Web/App_Data` altında hazırlanır. DevExpress paketleri NuGet.org üzerinden dağıtılır. Kullanım koşullarına uygun lisans anahtarını [DevExpress lisans belgesine](https://docs.devexpress.com/GeneralInformation/405494/trial-register/set-up-your-dev-express-license-key) göre yerel olarak tanımla.

Sentetik örnek ürünler için [örnek akışa](docs/ORNEK.md) bak.
