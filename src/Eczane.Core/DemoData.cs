namespace Eczane.Core;

public static class DemoDataSeeder
{
    public const string ActorName = "demo-kurulum";

    public static bool SeedIfEmpty(Database database, Catalog catalog, Inventory inventory,
        Procurement procurement, Quality quality, Sales sales, Prescriptions prescriptions,
        Reconciliation reconciliation, Finance finance)
    {
        if (catalog.Products().Count > 0)
            return false;

        using var scope = database.As(ActorName);
        var today = database.Today;
        string Skt(int daysFromToday) => today.AddDays(daysFromToday).ToString("yyMMdd");

        // 1. Sentetik ürün kataloğu (GS1-13 kontrol basamağı geçerli, tamamen demo veriler)
        const string pAgri = "8699900000016";      // Ağrı kesici (kutu takipli)
        const string pAnti = "8699900000023";      // Antibiyotik (kutu takipli, miyad riskli)
        const string pMide = "8699900000030";      // Mide koruyucu (kutu takipli)
        const string pSoguk = "8699900000047";     // Soğuk zincir kalem (2-8 °C, kutu takipli)
        const string pTansiyon = "8699900000054";  // Tansiyon ilacı (kutu takipli)
        const string pSurup = "8699900000061";     // Pediatrik şurup (kutu takipli)
        const string pVit = "8699900000078";       // Vitamin takviyesi (kutu takipli)
        const string pAlerji = "8699900000085";    // Alerji ilacı (kutu takipli, stok kritik)
        const string pFlaster = "8699900000092";   // Steril flaster (sarf, seri takipsiz)
        const string pStrip = "8699900000108";     // Şeker ölçüm stribi (sarf, seri takipsiz)

        catalog.Save(pAgri, "Parasetamol 500 mg (Demo)", "Tablet / 20", 8, 92.50m, true);
        catalog.Save(pAnti, "Amoksisilin 1000 mg (Demo)", "Tablet / 14", 5, 245.00m, true);
        catalog.Save(pMide, "Pantoprazol 40 mg (Demo)", "Enterik Tablet / 28", 6, 178.40m, true);
        catalog.Save(pSoguk, "İnsülin Glargin Kalem (Demo 2-8°C)", "Enjeksiyon / 5x3 mL", 4, 860.00m, true);
        catalog.Save(pTansiyon, "Ramipril 5 mg (Demo)", "Tablet / 28", 6, 134.90m, true);
        catalog.Save(pSurup, "İbuprofen Süspansiyon (Demo)", "Şurup / 100 mL", 5, 118.00m, true);
        catalog.Save(pVit, "D3 Vitamini Damla (Demo)", "Damla / 20 mL", 4, 210.00m, true);
        catalog.Save(pAlerji, "Setirizin 10 mg (Demo)", "Film Tablet / 20", 6, 148.50m, true);
        catalog.Save(pFlaster, "Steril Yara Bandı Seti (Demo)", "Sarf / 50'li", 15, 65.00m, false);
        catalog.Save(pStrip, "Glukoz Ölçüm Stribi (Demo)", "Sarf / 50'li", 10, 320.00m, false);

        // 2. Ecza depoları
        procurement.SaveSupplier("DEPO-ANADOLU", "Anadolu Ecza Deposu (Demo)");
        procurement.SaveSupplier("DEPO-FIRAT", "Fırat Bölge Deposu (Demo)");

        // 3. GS1 DataMatrix karekodlu mal kabul ve stoklar (uzun SKT + yakın SKT + soğuk zincir)
        procurement.Accept("DEPO-ANADOLU", "IRS-2026-101", "1", $"(01)0{pAgri}(21)AGRI1001(17){Skt(420)}(10)PR26A1", 1, 68m, true);
        procurement.Accept("DEPO-ANADOLU", "IRS-2026-101", "2", $"(01)0{pAgri}(21)AGRI1002(17){Skt(420)}(10)PR26A1", 1, 68m, true);
        procurement.Accept("DEPO-ANADOLU", "IRS-2026-101", "3", $"(01)0{pAgri}(21)AGRI1003(17){Skt(45)}(10)PR25Y9", 1, 65m, true);
        procurement.Accept("DEPO-ANADOLU", "IRS-2026-101", "4", $"(01)0{pAnti}(21)ANTI2001(17){Skt(12)}(10)AM25K4", 1, 190m, true);
        procurement.Accept("DEPO-ANADOLU", "IRS-2026-101", "5", $"(01)0{pAnti}(21)ANTI2002(17){Skt(24)}(10)AM25K5", 1, 190m, true);
        procurement.Accept("DEPO-ANADOLU", "IRS-2026-101", "6", $"(01)0{pAnti}(21)ANTI2003(17){Skt(380)}(10)AM26B2", 1, 195m, true);
        procurement.Accept("DEPO-FIRAT", "IRS-2026-205", "1", $"(01)0{pMide}(21)MIDE3001(17){Skt(310)}(10)PN26C1", 1, 132m, true);
        procurement.Accept("DEPO-FIRAT", "IRS-2026-205", "2", $"(01)0{pMide}(21)MIDE3002(17){Skt(28)}(10)PN25Z8", 1, 130m, true);
        procurement.Accept("DEPO-FIRAT", "IRS-2026-205", "3", $"(01)0{pSoguk}(21)INSU4001(17){Skt(19)}(10)IN26S1", 1, 690m, true);
        procurement.Accept("DEPO-FIRAT", "IRS-2026-205", "4", $"(01)0{pSoguk}(21)INSU4002(17){Skt(290)}(10)IN26S2", 1, 690m, true);
        procurement.Accept("DEPO-ANADOLU", "IRS-2026-108", "1", $"(01)0{pTansiyon}(21)TANS5001(17){Skt(500)}(10)RM26D1", 1, 98m, true);
        procurement.Accept("DEPO-ANADOLU", "IRS-2026-108", "2", $"(01)0{pSurup}(21)SURU6001(17){Skt(40)}(10)IB26E3", 1, 86m, true);
        procurement.Accept("DEPO-ANADOLU", "IRS-2026-108", "3", $"(01)0{pVit}(21)VITA7001(17){Skt(610)}(10)D326F1", 1, 155m, true);
        procurement.Accept("DEPO-ANADOLU", "IRS-2026-108", "4", pFlaster, 22, 42m, false);
        procurement.Accept("DEPO-FIRAT", "IRS-2026-209", "1", pStrip, 6, 240m, false);

        var items = inventory.Items();
        var agriId = items.First(i => i.Serial == "AGRI1001").Id;
        var agri2Id = items.First(i => i.Serial == "AGRI1002").Id;
        var mideId = items.First(i => i.Serial == "MIDE3001").Id;
        var vitId = items.First(i => i.Serial == "VITA7001").Id;
        var flasterId = items.First(i => i.Gtin == "0" + pFlaster).Id;
        var stripId = items.First(i => i.Gtin == "0" + pStrip).Id;

        // 4. Fizikî sayım örneği (-1 fark)
        procurement.Count(flasterId, 21, "SAYIM-DEMO-01");

        // 5. Soğuk zincir ölçümleri (2 sapma → kümülatif uyarı aktif!)
        quality.LogTemperature("Buzdolabı A (İnsülin)", 4.6m, 2.0m, 8.0m);
        quality.LogTemperature("Buzdolabı A (İnsülin)", 9.4m, 2.0m, 8.0m);
        quality.LogTemperature("Buzdolabı A (İnsülin)", 10.2m, 2.0m, 8.0m);
        quality.LogTemperature("Buzdolabı B (Aşı)", 5.1m, 2.0m, 8.0m);

        // 6. Örnek tamamlanmış satışlar (Nakit & Kart) + 1 iade (karantina)
        sales.Checkout("SAT-DEMO-01", "Nakit", [new(agriId, 1), new(flasterId, 2)]);
        sales.Checkout("SAT-DEMO-02", "Kart", [new(mideId, 1), new(stripId, 1)]);
        sales.Checkout("SAT-DEMO-03", "Nakit", [new(vitId, 1)]);
        var returnedSaleId = sales.History().First(s => s.Reference == "SAT-DEMO-03").Id;
        sales.Return(returnedSaleId, "IADE-DEMO-03");

        // 7. Yok-İlaç (Bulunamayan Ürün) Talep Radarı (müşteri kişisel verisi yok)
        sales.LogShortage("YOK-DEMO-01", pAlerji, 3, "Nöbette 3 farklı hasta sordu, depoda yok");
        sales.LogShortage("YOK-DEMO-02", pSoguk, 2, "Soğuk zincir yedek talep, acil sipariş");

        // 8. Reçeteler (1 kapalı + 1 incelendi / polifarmasi uyarılı)
        prescriptions.Create("DEMO-101", "MEDULA");
        prescriptions.AddLine("DEMO-101", pAgri, 1);
        prescriptions.AddLine("DEMO-101", pAnti, 1);
        prescriptions.Transition("DEMO-101", "İncelendi");
        prescriptions.Transition("DEMO-101", "Kapalı");

        prescriptions.Create("DEMO-102", "MEDULA");
        prescriptions.AddLine("DEMO-102", pMide, 1);
        prescriptions.AddLine("DEMO-102", pTansiyon, 1);
        prescriptions.AddLine("DEMO-102", pAlerji, 2); // Rafta 0 → eksik stok uyarısı!
        prescriptions.Transition("DEMO-102", "İncelendi");

        // 9. Kurum bildirim kuyruğu (SAT-DEMO-01 teyitli, SAT-DEMO-02 bekliyor, DEMO-101 bilerek açık bırakıldı → Radar yakalar!)
        reconciliation.Queue("ITS-SATIS", "SAT-DEMO-01");
        var t1 = reconciliation.History().First(t => t.LocalReference == "SAT-DEMO-01").Id;
        reconciliation.Update(t1, false, "DEMO-RET-01");
        reconciliation.Update(t1, null, null);
        reconciliation.Update(t1, true, "DEMO-OK-101");

        reconciliation.Queue("ITS-SATIS", "SAT-DEMO-02");
        reconciliation.Queue("ITS-KABUL", "IRS-2026-101");

        // 10. Kasa gideri ve açılış/sayım (bilerek açık: -5.00 TL fark gösterimi)
        finance.RecordExpense("GIDER-DEMO-01", "Kargo ve soğuk paket", 35.00m);
        // Bugünkü net nakit = (92.50 + 130.00) + 210.00 - 210.00 - 35.00 = 187.50 TL; açılış 500 -> beklenen 687.50
        finance.Reconcile("KASA-DEMO-01", today, 500.00m, 682.50m);

        // Not: SAT-DEMO-04 raf boşalmasın diye kullanılmayan agri2Id referansı temiz tutuldu
        _ = agri2Id;
        return true;
    }
}
