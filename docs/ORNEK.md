# Sentetik Örnek Senaryo (Canlı Demo Akışı)

1. **Oturum Açma (`LoginForm`):** Uygulama açıldığında `Demo Eczacı Doldur` butonuna tıklayıp `eczaci` hesabıyla tam yetkili oturum aç.
2. **Ürün Kataloğu:** GTIN `8690000000005`, ürün adı **Demo Ağrı Kesici 500mg**, form **Tablet (20 Kutu)**, asgari stok **3**, fiyat **125,50 TL** gir; **Kutu bazında takip** işaretli olarak kaydet.
3. **Yok İlaç Talep Radarı:** **5. Satış, İade ve Yok İlaç** sekmesinde `TALEP-01` kodu ve `8690000000005` GTIN ile **1** adet bekleyen talep oluştur.
4. **Stok ve Karekod:** **2. Stok ve Karekod** sekmesinde `(01)08690000000005(21)DEMO01(17)270115(10)PARTIA` karekodunu ve `GIRIS-01` referansını kaydet. Sistemin bekleyen `TALEP-01` kaydını otomatik **`Karşılandı`** durumuna çektiğini gör.
5. **Tedarik ve Sayım:** `DEPO-01` tedarikçisini oluştur; `(01)08690000000005(21)DEMO02(17)301231(10)PARTIB` kutusunu `MAL-01` belgesiyle **95,00 TL** maliyetle kabul et.
6. **SKT ve Soğuk Zincir:** `8690000000005` / `PARTIB` için `GERI-01` geri çekmesi açıp kutunun otomatik `Karantina`ya geçtiğini göster. `Aşı Dolabı A` için `9,0 °C` ve `10,5 °C` (sınır `2–8 °C`) girip **Kümülatif Soğuk Zincir Riski** ile **Finansal Miyad Zarar Riski (TL)** tablosunu incele.
7. **Satış, İade ve Reçete:** Raftaki kutuyu `SAT-01` ile sat, `IADE-01` ile iade al (karantinaya geçtiğini gör). `DEMO-001` reçetesini oluşturup raf uygunluğunu kontrol ederek `Taslak → İncelendi → Kapalı` adımlarından geçir.
8. **Kurum Bildirim, Kasa, Raporlar ve Yapay Zeka:** **7. Kurum Bildirim Takibi** sekmesinde **Eksik bildirimleri otomatik kuyruğa al** ile `DEMO-001` kaydının yakalandığını göster. **9. Raporlar** sekmesinden CSV/TXT dışa aktar ve **10. Yapay Zeka Asistanı** sekmesinde günlük aksiyon planı ile `DEMO-001` hasta bilgilendirme kartı üret.
9. **Rol Değiştirme ve Denetim / Yedekleme:** **11. Denetim ve Yedekleme** sekmesinde tüm işlemlerin `eczaci` kullanıcı adıyla trigger tarafından kaydedildiğini göster, yedek al; ardından üst bardan **Rol Değiştir / Çıkış** diyerek `personel` hesabıyla girip kısıtlı erişimi doğrula.
