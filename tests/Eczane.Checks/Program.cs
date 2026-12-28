using System.Text;
using Eczane.Core;
using Microsoft.Data.Sqlite;

const string medicine = "8690000000005";
const string supplies = "8690000000012";
const string tempProduct = "8690000000036";
const string first = "(01)08690000000005(21)DEMO01(17)301231(10)PARTIA";
const string second = "(01)08690000000005(21)DEMO02(17)301231(10)PARTIB";
const string nearExpiry = "(01)08690000000005(21)DEMO03(17)261225(10)PARTIC";
var scratch = Directory.CreateTempSubdirectory("eczane-check-");
try
{
    var clock = new FixedClock();
    var path = Path.Combine(scratch.FullName, "current.sqlite");
    var database = new Database(path, clock);
    var catalog = new Catalog(database);
    var inventory = new Inventory(database);
    var procurement = new Procurement(database, inventory);
    var quality = new Quality(database, inventory);
    var sales = new Sales(database, inventory);
    var prescriptions = new Prescriptions(database);
    var reconciliation = new Reconciliation(database);
    var finance = new Finance(database);
    var reports = new Reports(database);
    var aiService = new PharmacyAiService(database, reports, quality, sales, prescriptions, reconciliation);
    var audit = new Audit(database);
    var backups = new Backups(path, clock);

    using (backups.AcquireMaintenanceLock())
    {
        database.Initialize([Catalog.Schema, Inventory.Schema, Procurement.Schema, Quality.Schema, Sales.Schema,
            Prescriptions.Schema, Reconciliation.Schema, Finance.Schema, Audit.Schema, .. Audit.TriggerSchemas()]);

        // 1. Barkod ve GS1 DataMatrix kontrolleri
        Reject(() => Gtin.Normalize("8690000000004"), "geçersiz GTIN kontrol basamağı");
        Check(Barcode.Parse(first).Gtin == "08690000000005", "parantezli GS1 karekod");
        Check(Barcode.Parse("]d201086900000000051730123110LOT\u001d21SERIAL").Serial == "SERIAL",
            "tarayıcı GS1 ASCII 29 ayracı");
        Reject(() => Barcode.Parse(first.Replace("301231", "301200")), "geçersiz SKT günü");
        Reject(() => Barcode.Parse(first.Replace("DEMO01", "demo-01")), "TİTCK seri karakterleri");

        // 2. PBKDF2 rol tabanlı oturum doğrulaması
        var auth = new EphemeralAccountProvider();
        var adminSession = auth.Authenticate("eczaci", auth.DemoAdminPassword);
        var staffSession = auth.Authenticate("personel", auth.DemoStaffPassword);
        Check(adminSession.IsPharmacist && !staffSession.IsPharmacist, "PBKDF2 iki rol kimlik doğrulaması");
        Reject(() => auth.Authenticate("eczaci", "yanlis-parola"), "hatalı parola reddi");

        using (database.As("eczaci"))
        {
            // 3. Katalog ve CRUD Silme koruması
            catalog.Save(medicine, "Demo ürün", "Kutu", 3, 125.50m, true);
            catalog.Save(supplies, "=Demo", "Sarf", 10, 20m, false);
            catalog.Save(tempProduct, "Silinecek geçici ürün", "Test", 1, 10m, false);
            catalog.Delete(tempProduct);
            Check(catalog.Products().Count == 2, "hareket görmemiş ürün kartı silme (CRUD DELETE)");
            Reject(() => catalog.Save(medicine, "Değişiklik", "Kutu", 0, 0m, false), "takip türü değişimi engeli");

            // 4. Kutu kabulü ve Yok-İlaç Talep Radarı otomatik eşleşmesi
            sales.LogShortage("TALEP-01", medicine, 2, "Nöbette arandı");
            Check(sales.PendingShortageTotal() == 251.00m, "yok-ilaç bekleyen ciro hesabı");
            var firstId = inventory.ReceiveBox(first, "GIRIS-01");
            Check(inventory.LastFulfilledShortages == 1
                && sales.Shortages().Single(s => s.Reference == "TALEP-01").Status == "Karşılandı",
                "mal girişinde yok-ilaç talebinin otomatik karşılanması");
            Reject(() => inventory.ReceiveBox(first, "GIRIS-02"), "çift kutu kaydı engeli");
            Reject(() => inventory.ReceiveBox(second.Replace("301231", "201231"), "GIRIS-03"), "SKT geçmiş mal kabul engeli");
            Reject(() => catalog.Delete(medicine), "stok kaydı olan ürünün silinme engeli");

            // 5. Tedarik, mal kabul, sayım ve tedarikçi silme
            procurement.SaveSupplier("DEPO-01", "Sentetik ecza deposu");
            procurement.SaveSupplier("DEPO-SIL", "Geçici tedarikçi");
            procurement.Delete("DEPO-SIL");
            procurement.Accept("DEPO-01", "MAL-01", "1", second, 1, 95m, true);
            procurement.Accept("DEPO-01", "MAL-01", "2", supplies, 5, 10m, false);
            Reject(() => procurement.Accept("DEPO-01", "MAL-01", "2", supplies, 5, 10m, false),
                "çift mal kabul satırı engeli");
            Reject(() => procurement.Delete("DEPO-01"), "mal kabulü olan tedarikçinin silinme engeli");
            var secondId = inventory.Items().Single(item => item.Serial == "DEMO02").Id;
            var suppliesId = inventory.Items().Single(item => item.Serial is null).Id;
            procurement.Count(suppliesId, 4, "SAYIM-01");
            Check(procurement.Counts().Single().Difference == -1, "fizikî sayım farkı");

            // 6. Parti geri çekme, finansal miyad riski ve kümülatif soğuk zincir
            inventory.ReceiveBox(nearExpiry, "GIRIS-YAKIN");
            var risks = quality.ExpiryRiskAnalysis();
            Check(risks.Count == 1 && risks[0].AtRiskAmount == 125.50m && risks[0].DaysLeft == 20,
                "finansal miyad (SKT) zarar riski analizi");
            quality.SetRecall(medicine, "PARTIB", "GERI-01", true);
            Check(inventory.Items().Single(item => item.Id == secondId).Status == "Karantina", "parti karantinası");
            Reject(() => quality.Quarantine(secondId, "Demo değerlendirme", true), "aktif geri çekme koruması");
            quality.SetRecall(medicine, "PARTIB", "GERI-02", false);
            quality.Quarantine(secondId, "Demo değerlendirme", true);
            quality.LogTemperature("Dolap A", 9m, 2m, 8m);
            quality.LogTemperature("Dolap A", 10.5m, 2m, 8m);
            Check(quality.Temperatures().First().State == "Sapma", "sıcaklık sapması");
            Check(quality.ColdChainSummaries().Single().BreachCount == 2
                && quality.ColdChainSummaries().Single().RiskStatus.Contains("Kümülatif"),
                "kümülatif soğuk zincir ihlal analizi");

            // 7. Atomik sepet satışı ve tam iade karantinası
            Reject(() => sales.Checkout("SAT-01", "Nakit", [new(firstId, 1), new(suppliesId, 20)]),
                "eksik stokla sepet reddi");
            Check(sales.History().Count == 0 && inventory.Items().Single(item => item.Id == firstId).Quantity == 1,
                "başarısız sepetin atomik geri alınması");
            sales.Checkout("SAT-01", "Nakit", [new(firstId, 1), new(suppliesId, 2)]);
            Check(sales.History().Single().Total == 165.50m, "satış toplamı");
            sales.Return(sales.History().Single().Id, "IADE-01");
            Check(inventory.Items().Single(item => item.Id == firstId).Status == "Karantina", "iade karantinası");
            Check(inventory.Items().Single(item => item.Id == suppliesId).Quantity == 3,
                "sarf iadesinin ayrı karantinaya alınması");
            Reject(() => sales.Return(sales.History().Single().Id, "IADE-02"), "çift iade engeli");

            // 8. Reçete durum makinesi, raf uygunluk kontrolü ve taslak silme
            Reject(() => prescriptions.Create("123456", "MEDULA"), "sentetik reçete DEMO- biçimi");
            prescriptions.Create("DEMO-01", "MEDULA");
            Reject(() => prescriptions.Transition("DEMO-01", "İncelendi"), "boş reçete inceleme engeli");
            prescriptions.AddLine("DEMO-01", medicine, 1);
            Check(prescriptions.EvaluateLines("DEMO-01").Single().AvailableOnShelf >= 1,
                "reçete raf stoğu uygunluk kontrolü");
            prescriptions.Transition("DEMO-01", "İncelendi");
            prescriptions.Transition("DEMO-01", "Kapalı");
            Check(prescriptions.History().Single().State == "Kapalı", "reçete durum geçişi");
            prescriptions.Create("DEMO-SIL", "Reçetem");
            prescriptions.AddLine("DEMO-SIL", supplies, 1);
            prescriptions.RemoveLine("DEMO-SIL", supplies);
            prescriptions.Delete("DEMO-SIL");

            // 9. Kurum bildirim kuyruğu ve mutabakat açığı radarı
            Check(reconciliation.DetectUnreconciledItems().Any(m => m.LocalReference == "DEMO-01"),
                "mutabakat açığı radarı kapalı reçete tespiti");
            reconciliation.Queue("ITS-SATIS", "SAT-01");
            var taskId = reconciliation.History().Single().Id;
            reconciliation.Update(taskId, false, "DEMO-RET");
            reconciliation.Update(taskId, null, null);
            reconciliation.Update(taskId, true, "DEMO-TEYIT");
            Check(reconciliation.Events(taskId).Count == 4, "kurum bildirimi deneme zaman çizelgesi");
            Reject(() => reconciliation.Update(taskId, true, "DEMO-IKINCI"), "çift demo teyit engeli");
            Reject(() => reconciliation.DeletePending(taskId), "teyitli kurum bildirimi silme engeli");

            // 10. Kasa, nakit gider ve kapanış sonrası silme koruması
            finance.RecordExpense("GIDER-01", "Demo gider", 15m);
            finance.Reconcile("KASA-01", database.Today, 100m, 84m);
            Check(finance.Summary(database.Today).NetCash == -15m, "net nakit ve iade hesabı");
            Check(finance.Counts(database.Today).Single().Difference == -1m, "kasa farkı");
            Reject(() => finance.Delete("GIDER-01"), "kasa sayımı sonrası gider silme engeli");

            // 11. Raporlar, çok biçimli dışa aktarma (IReportExporter) ve Yapay Zeka Asistanı (IAiAssistant)
            Check(reports.Levels().Single(level => level.Gtin == Gtin.Normalize(medicine)).OrderSuggestion == 1,
                "asgari stok sipariş önerisi");
            Check(reports.Fefo().Any(item => item.Id == secondId)
                && reports.Fefo().All(item => item.Status == "Raf"),
                "karantinadaki kutunun FEFO dışında kalması");
            Check(Encoding.UTF8.GetString(reports.Csv()).Contains("\"'=Demo\""), "CSV formül enjeksiyonu koruması");
            Check(reports.Exporters.All(exporter => reports.ExportWith(exporter).Length > 20),
                "çok biçimli rapor dışa aktarma (IReportExporter)");

            var aiPlan = await aiService.GenerateActionPlanAsync();
            var patientCard = await aiService.GeneratePatientCardAsync("DEMO-01");
            Check(!string.IsNullOrWhiteSpace(aiPlan.Answer) && !string.IsNullOrWhiteSpace(patientCard.Answer),
                "yapay zeka aksiyon planı ve hasta kartı üretimi (IAiAssistant)");

            // 12. OOP Çok Biçimlilik (IModuleService) doğrulaması
            IModuleService[] modules = [catalog, inventory, procurement, quality, sales,
                prescriptions, reconciliation, finance, reports, aiService, audit];
            Check(modules.All(module => !string.IsNullOrWhiteSpace(module.BuildSummary())),
                "OOP çok biçimli IModuleService özetleri");
        }

        // 13. SQLite Trigger tabanlı denetim izi (Ekleme, Güncelleme, Silme)
        var auditLog = audit.Recent();
        Check(auditLog.All(entry => entry.Actor == "eczaci")
            && auditLog.Any(entry => entry.Action == "Silme")
            && auditLog.Count > 25,
            "SQLite trigger denetim izi (ekleme, güncelleme ve silme)");
    }

    // 14. SQLite yedekleme, bütünlük kontrolü ve güvenli geri yükleme
    var backup = backups.Backup(Path.Combine(scratch.FullName, "backup.sqlite"));
    catalog.Save("8690000000029", "Yedekten sonra", "Demo", 0, 0m, false);
    SqliteConnection.ClearAllPools();
    using (backups.AcquireMaintenanceLock())
    {
        var previous = backups.Restore(backup);
        Check(previous is not null && File.Exists(previous), "geri yükleme öncesi güvenlik yedeği");
    }
    Check(catalog.Products().Count == 2 && inventory.Items().Count == 5, "geri yükleme veri doğrulaması");

    // 15. Demo Veri Yükleyici (idempotent) ve Akıllı Niyet Algılayan Yerel Asistan
    var demoPath = Path.Combine(scratch.FullName, "demo.sqlite");
    var demoDb = new Database(demoPath, clock);
    var dCat = new Catalog(demoDb);
    var dInv = new Inventory(demoDb);
    var dProc = new Procurement(demoDb, dInv);
    var dQual = new Quality(demoDb, dInv);
    var dSales = new Sales(demoDb, dInv);
    var dRx = new Prescriptions(demoDb);
    var dRec = new Reconciliation(demoDb);
    var dFin = new Finance(demoDb);
    var dRep = new Reports(demoDb);
    var dAi = new PharmacyAiService(demoDb, dRep, dQual, dSales, dRx, dRec, finance: dFin);
    demoDb.Initialize([Catalog.Schema, Inventory.Schema, Procurement.Schema, Quality.Schema, Sales.Schema,
        Prescriptions.Schema, Reconciliation.Schema, Finance.Schema, Audit.Schema, .. Audit.TriggerSchemas()]);
    Check(DemoDataSeeder.SeedIfEmpty(demoDb, dCat, dInv, dProc, dQual, dSales, dRx, dRec, dFin),
        "örnek demo veri setinin boş veritabanına yüklenmesi");
    Check(!DemoDataSeeder.SeedIfEmpty(demoDb, dCat, dInv, dProc, dQual, dSales, dRx, dRec, dFin)
        && dCat.Products().Count == 10,
        "demo veri yükleyicinin idempotent (çift kayıt önleyici) çalışması");
    Check(dQual.ColdChainSummaries().Any(c => c.BreachCount >= 2)
        && dQual.ExpiryRiskAnalysis().Count >= 3
        && dRec.DetectUnreconciledItems().Count >= 1,
        "demo veride soğuk zincir, miyad riski ve mutabakat açığı senaryoları");
    var cashAnswer = (await dAi.AskQuestionAsync("Bugünkü kasa özeti ve fark nedir?")).Answer;
    var drugAnswer = (await dAi.AskQuestionAsync("Parasetamol stok durumu")).Answer;
    var coldAnswer = (await dAi.AskQuestionAsync("Soğuk zincir dolabında sapma var mı?")).Answer;
    var planAnswer = (await dAi.GenerateActionPlanAsync()).Answer;
    Check(cashAnswer.Contains("187,50") || cashAnswer.Contains("187.50"), "asistan kasa sorusu canlı tutar analizi");
    Check(drugAnswer.Contains("Parasetamol") && coldAnswer.Contains("Buzdolabı A") && cashAnswer != coldAnswer,
        "asistanın niyet algılayıp farklı ve ürün bazlı yanıt üretmesi");
    Check(planAnswer.Contains("GÜNLÜK ECZACI AKSİYON PLANI") && planAnswer.Contains("SOĞUK ZİNCİR"),
        "aksiyon planı butonunun kasa dalına kaymadan tam plan üretmesi");
    Check(Barcode.Parse("]C10108699900000016112501011730123110LOTX<GS>21SERI99").Serial == "SERI99",
        "gerçek ilaç kutusu GS1 karekod (]C1, 11 üretim tarihi, <GS>) ayrıştırması");

    Console.WriteLine("Uçtan uca tüm veri, OOP, güvenlik, yapay zeka, kamera/karekod ve yedekleme kontrolleri başarılı.");
}
finally
{
    SqliteConnection.ClearAllPools();
    scratch.Delete(recursive: true);
}

static void Check(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException($"Kontrol başarısız. {name}");
    Console.WriteLine($"+ {name}");
}

static void Reject(Action action, string name)
{
    try
    {
        action();
    }
    catch (RuleException)
    {
        Check(true, name);
        return;
    }
    Check(false, name);
}

sealed class FixedClock : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
}
