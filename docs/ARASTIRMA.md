# Türkiye’de Serbest Eczane Gereksinimleri ve Tasarım Notları

Bu belge, Türkiye’deki tek konumlu bir serbest eczanenin mevzuat ve günlük işletme gereksinimlerini, uygulama içindeki sentetik demo kapsamını ve canlı eczane kurulumu için gereken kabul adımlarını özetler.

| Modül | Uygulamadaki Çalışan Kapsam | Canlı Kullanım İçin Gereken |
| --- | --- | --- |
| 01 Ürün kataloğu | GS1 Modulo-10 GTIN doğrulaması, kutu/adet takip türü, kuruş hassasiyetli fiyat, asgari stok ve korumalı silme | Yetkili ürün/fiyat listesi, güncelleme geçerlilik tarihleri ve sınıflandırma |
| 02 Kutu takibi | GS1 DataMatrix `(01)(21)(17)(10)` ayrıştırma (fiziksel okuyucu `]d2` + `ASCII 29` ve parantezli biçim), tekil kutu, hareket izi | Fiziksel barkod okuyucu testi ve İTS sahiplik mutabakatı |
| 03 Tedarik ve sayım | Tedarikçi kartı, belge/satır tekilliği ile mal kabulü, maliyet, fizikî sayım farkı, OOP soyutlama ve DevExpress WinForms | Depo XML/irsaliye entegrasyonu ve onaylı stok düzeltme |
| 04 SKT ve soğuk zincir | Parti geri çekme, stok karantinası, sıcaklık ölçümü, **Finansal Miyad Zarar Riski (TL)** ve **Kümülatif Soğuk Zincir Analizi** | Kalibreli IoT sensör entegrasyonu, nem takibi ve imha tutanakları |
| 05 Satış ve iade | Atomik sepet düşümü, nakit/kart, karantinalı tam iade ve **Yok İlaç Talep Radarı (mal kabulde otomatik eşleşme)** | YN ÖKC mali cihaz, POS provizyon ve resmî İTS satış/iptal |
| 06 Reçete | MEDULA / Reçetem / Matbu demo akışı, durum makinesi, raf stoğu uygunluk kontrolü ve **polifarmasi inceleme uyarısı** | Yetkili SGK MEDULA / Reçetem bağlantısı ve katılım payı hesabı |
| 07 Kurum işlemleri | 13 kurum bildirim türü kuyruğu, ret/yeniden sıralama/teyit, deneme zaman çizelgesi ve **Mutabakat Açığı Radarı** | Resmî kurum test uçları ve sabit IP yetkili istemci |
| 08 Kasa | Günlük nakit/kart satış-iade ayrımı (`void_day`), nakit giderler, kapanış korumalı silme ve kasa sayım farkı | Z raporu, e-Fatura/e-Arşiv ve banka/muhasebe mutabakatı |
| 09 Raporlar & Yapay Zeka | Asgari stok, FEFO, çok biçimli `IReportExporter` (CSV/TXT) ve **Google Gemini (`gemini-4-hydrogen` · `HttpClient`) Eczane Asistanı** | Kurumsal API kotası ve eczane bazlı gizlilik/KVKK denetimi |
| 10 Erişim ve denetim | PBKDF2-SHA256 iki rollü erişim (`Eczacı` / `Personel`) ve SQLite Trigger tabanlı `INSERT/UPDATE/DELETE` denetim izi | Çalışan bazlı yaşam döngüsü, MFA ve TLS sertifikası |
| 11 Yedekleme | `PRAGMA application_id` damgalı çevrimiçi SQLite yedeği, 4 aşamalı bütünlük kontrolü ve otomatik güvenlik kopyalı geri yükleme | Şifreli dış disk / bulut yedekleme ve periyodik tatbikat |
| 12 Doğrulama | Uçtan uca 35+ otomatik kabul testi (`Eczane.Checks`) ve GitHub Actions sürekli derleme (CI) | Gerçek donanım ve eczane personeliyle saha kabulü |

## Resmî Kurum Kaynakları

- **TİTCK İlaç Takip Sistemi (İTS):** [İTS kapsamı](https://www.titck.gov.tr/faaliyetalanlari/ilac/ilac-takip-sistemi-its) · [Karekod kılavuzu](https://www.titck.gov.tr/storage/legislation/eYHHQ828.PDF) · [Arada kalan ilaç duyurusu](https://www.titck.gov.tr/duyuru/3715)
- **SGK MEDULA ve Reçetem:** [MEDULA Eczane](https://e.sgk.gov.tr/Uygulamalar/Detay/Medula-Eczane-Uygulamasi-2022-10-31-10-10-16) · [Reçetem duyurusu](https://www.titck.gov.tr/duyuru/recetem-sistemi-nde-yapilacak-duzenleme-hakkinda-18072023143827)
- **ÜTS, Soğuk Zincir ve KVKK:** [ÜTS](https://titck.gov.tr/faaliyetalanlari/tibbicihaz/urun-takip-sistemi-uts) · [Soğuk zincir](https://titck.gov.tr/duyuru/soguk-zincir-urunler-27122018172903) · [KVKK özel nitelikli kişisel veriler](https://www.kvkk.gov.tr/Icerik/2051/Ozel-Nitelikli-Kisisel-Veriler)
