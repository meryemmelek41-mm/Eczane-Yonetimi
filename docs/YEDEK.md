# Yedekleme ve geri yükleme

İlk olarak v0.11.0 veya sonrasını açıp kapat. Yedekleme ve geri yükleme işlemleri hem **DevExpress WinForms Masaüstü uygulamasındaki** `11. Denetim ve Yedekleme` sekmesinden (yalnızca `Eczacı` rolü) hem de komut satırından yapılabilir.

Komut satırı yedekleme komutlarını uygulama kapalıyken çalıştır. Komutlar varsayılan çalışma veritabanını kullanır. Başka bir veritabanı seçmek için uygulamaya ve her iki komuta aynı `--Eczane:Database <mutlak-yol>` değerini ver.

```bash
dotnet run --project src/Eczane.Web -- --backup "/mutlak/yol/eczane-yedek.sqlite"
dotnet run --project src/Eczane.Web -- --restore "/mutlak/yol/eczane-yedek.sqlite"
```

Windows için örnek hedef `C:\EczaneYedek\eczane-yedek.sqlite`. Yedek komutu mevcut hedefi ezmez. Geri yükleme; uygulama kimliğini (`PRAGMA application_id`), SQLite hızlı bütünlük kontrolünü (`PRAGMA quick_check`) ve yabancı anahtar tutarlılığını (`PRAGMA foreign_key_check`) doğrular, mevcut veritabanını tarihli güvenlik kopyasına yedekler ve ardından çalışma dosyasını atomik olarak değiştirir.
