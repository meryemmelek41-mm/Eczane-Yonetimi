using System.Globalization;
using System.Windows.Forms;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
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

        var backups = new Backups(dataPath, TimeProvider.System);
        FileStream maintenanceLock;
        try
        {
            maintenanceLock = backups.AcquireMaintenanceLock();
        }
        catch (RuleException error)
        {
            XtraMessageBox.Show(error.Message, "Veritabanı Kilidi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using (maintenanceLock)
        {
            var database = new Database(dataPath, TimeProvider.System);
            void InitializeSchemas() => database.Initialize([Catalog.Schema, Inventory.Schema, Procurement.Schema,
                Quality.Schema, Sales.Schema, Prescriptions.Schema, Reconciliation.Schema, Finance.Schema,
                Audit.Schema, .. Audit.TriggerSchemas()]);

            InitializeSchemas();

            var catalog = new Catalog(database);
            var inventory = new Inventory(database);
            var procurement = new Procurement(database, inventory);
            var quality = new Quality(database, inventory);
            var sales = new Sales(database, inventory);
            var prescriptions = new Prescriptions(database);
            var reconciliation = new Reconciliation(database);
            var finance = new Finance(database);
            var reports = new Reports(database);
            var aiService = new PharmacyAiService(database, reports, quality, sales, prescriptions, reconciliation, finance: finance);
            var audit = new Audit(database);

            DemoDataSeeder.SeedIfEmpty(database, catalog, inventory, procurement, quality, sales,
                prescriptions, reconciliation, finance);

            var authProvider = new EphemeralAccountProvider();

            while (true)
            {
                using var loginForm = new LoginForm(authProvider);
                if (loginForm.ShowDialog() != DialogResult.OK || loginForm.AuthenticatedSession is not {} session)
                    break;

                using var mainForm = new MainForm(session, catalog, inventory, procurement, quality,
                    sales, prescriptions, reconciliation, finance, reports, aiService, audit,
                    backups, database, InitializeSchemas);
                Application.Run(mainForm);

                if (!mainForm.SwitchUserRequested)
                    break;
            }
        }
    }
}
