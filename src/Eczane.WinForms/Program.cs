using System.Globalization;
using System.Windows.Forms;
using DevExpress.LookAndFeel;
using Eczane.Core;

namespace Eczane.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("tr-TR");

        ApplicationConfiguration.Initialize();
        UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI);

        var dataPath = Environment.GetEnvironmentVariable("ECZANE_DB")
            ?? Path.Combine(AppContext.BaseDirectory, "App_Data", "eczane.sqlite");

        var database = new Database(dataPath, TimeProvider.System);
        database.Initialize(Catalog.Schema, Inventory.Schema, Procurement.Schema, Quality.Schema,
            Sales.Schema, Prescriptions.Schema, Reconciliation.Schema, Finance.Schema);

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

        Application.Run(new MainForm(catalog, inventory, procurement, quality, sales,
            prescriptions, reconciliation, finance, reports, aiService, database));
    }
}
