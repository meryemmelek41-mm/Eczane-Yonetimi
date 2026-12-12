# Eczane Yönetimi

Türkiye’deki bir serbest eczane için C#, .NET 10, ASP.NET Core Blazor ve DevExpress Blazor 26.1.7 ile geliştirilen yerel prototip.

```bash
dotnet restore Eczane.slnx
dotnet run --project src/Eczane.Web -- --urls http://localhost:5080
```

Tarayıcıda `http://localhost:5080` adresini aç. SQLite veritabanı ilk çalıştırmada `src/Eczane.Web/App_Data` altında hazırlanır. DevExpress paketleri NuGet.org üzerinden dağıtılır. Kullanım koşullarına uygun lisans anahtarını [DevExpress lisans belgesine](https://docs.devexpress.com/GeneralInformation/405494/trial-register/set-up-your-dev-express-license-key) göre yerel olarak tanımla.

Sentetik örnek ürünler için [örnek akışa](docs/ORNEK.md) bak.
