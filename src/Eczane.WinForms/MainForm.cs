using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraTab;
using Eczane.Core;
using Eczane.WinForms.Views;

namespace Eczane.WinForms;

public sealed class MainForm : XtraForm
{
    private readonly IReadOnlyList<IModuleService> services;
    private readonly LabelControl summaryBar = new();
    private readonly List<ModuleViewBase> views = [];

    public bool SwitchUserRequested { get; private set; }

    public MainForm(UserSession session, Catalog catalog, Inventory inventory, Procurement procurement,
        Quality quality, Sales sales, Prescriptions prescriptions, Reconciliation reconciliation,
        Finance finance, Reports reports, PharmacyAiService aiService, Audit audit,
        IBackupService backups, Database database, Action onDatabaseRestored)
    {
        ModuleViewBase.AuditScopeFactory = () => database.As(session.UserName);

        services = session.IsPharmacist
            ? [catalog, inventory, procurement, quality, sales, prescriptions, reconciliation, finance, reports, aiService, audit]
            : [catalog, inventory, procurement, sales, reports, aiService];

        Text = $"Eczane Yönetimi — Aktif Oturum: {session.UserName} ({session.RoleDisplayName})";
        Icon = LoadAppIcon();
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1080, 720);
        Size = new Size(1280, 820);

        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 76,
            BackColor = Color.FromArgb(16, 46, 38),
            Padding = new Padding(16, 8, 16, 8)
        };

        var logoutButton = new SimpleButton
        {
            Text = "Rol Değiştir / Çıkış",
            Dock = DockStyle.Right,
            Width = 155
        };
        logoutButton.Click += (_, _) =>
        {
            SwitchUserRequested = true;
            Close();
        };

        var titleLabel = new LabelControl
        {
            Text = $"Eczane Yönetimi  ·  Oturum: {session.UserName} ({session.RoleDisplayName})",
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 24
        };
        titleLabel.Appearance.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
        titleLabel.Appearance.ForeColor = Color.White;
        titleLabel.Appearance.Options.UseFont = true;
        titleLabel.Appearance.Options.UseForeColor = true;

        summaryBar.Dock = DockStyle.Bottom;
        summaryBar.AutoSizeMode = LabelAutoSizeMode.None;
        summaryBar.Height = 32;
        summaryBar.Appearance.Font = new Font("Segoe UI", 8.5F);
        summaryBar.Appearance.ForeColor = Color.FromArgb(208, 232, 220);
        summaryBar.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        summaryBar.Appearance.Options.UseFont = true;
        summaryBar.Appearance.Options.UseForeColor = true;
        summaryBar.Appearance.Options.UseTextOptions = true;

        var leftHeader = new Panel { Dock = DockStyle.Fill };
        leftHeader.Controls.Add(summaryBar);
        leftHeader.Controls.Add(titleLabel);

        headerPanel.Controls.Add(leftHeader);
        headerPanel.Controls.Add(logoutButton);
        leftHeader.BringToFront();

        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        AddTab(tabs, "1. Ürün Kataloğu", new CatalogView(catalog));
        AddTab(tabs, "2. Stok ve Karekod", new StockView(inventory, catalog));
        AddTab(tabs, "3. Tedarik ve Sayım", new ProcurementView(procurement));
        if (session.IsPharmacist)
            AddTab(tabs, "4. SKT ve Soğuk Zincir", new QualityView(quality));
        AddTab(tabs, "5. Satış, İade ve Yok İlaç", new SalesView(sales, inventory));
        if (session.IsPharmacist)
        {
            AddTab(tabs, "6. Reçete İş Akışı", new PrescriptionView(prescriptions, catalog));
            AddTab(tabs, "7. Kurum Bildirim Takibi", new ReconciliationView(reconciliation));
            AddTab(tabs, "8. Kasa ve Giderler", new FinanceView(finance, database));
        }
        AddTab(tabs, "9. Raporlar ve FEFO", new ReportsView(reports));
        AddTab(tabs, "10. Yapay Zeka Asistanı", new AiAssistantView(aiService, prescriptions));
        if (session.IsPharmacist)
            AddTab(tabs, "11. Denetim ve Yedekleme", new AuditView(audit, backups, () =>
            {
                onDatabaseRestored();
                foreach (var view in views)
                    view.ReloadData();
                RefreshSummary();
            }));

        tabs.SelectedPageChanged += (_, e) =>
        {
            if (e.Page?.Controls.Count > 0 && e.Page.Controls[0] is ModuleViewBase activeView)
                activeView.ReloadData();
            RefreshSummary();
        };

        Controls.Add(tabs);
        Controls.Add(headerPanel);
        tabs.BringToFront();

        RefreshSummary();
    }

    private void AddTab(XtraTabControl tabs, string title, ModuleViewBase view)
    {
        view.DataChanged += RefreshSummary;
        views.Add(view);
        var page = new XtraTabPage { Text = title };
        page.Controls.Add(view);
        tabs.TabPages.Add(page);
    }

    private void RefreshSummary() =>
        summaryBar.Text = string.Join("  |  ", services.Select(service => service.BuildSummary()));

    internal static Icon? LoadAppIcon()
    {
        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (File.Exists(iconPath))
                return new Icon(iconPath);
            var exePath = Application.ExecutablePath;
            return File.Exists(exePath) ? Icon.ExtractAssociatedIcon(exePath) : null;
        }
        catch
        {
            return null;
        }
    }
}
