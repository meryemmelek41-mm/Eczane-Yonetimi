using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class AuditView : ModuleViewBase
{
    private readonly Audit audit;
    private readonly GridControl auditGrid;
    private readonly GridView auditView;

    public AuditView(Audit audit)
    {
        this.audit = audit;

        var topGroup = new GroupControl
        {
            Text = "İşlem Denetim İzi (SQLite Trigger Tabanlı · Yalnızca Eczacı Rolüne Açık)",
            Dock = DockStyle.Top,
            Height = 76,
            Padding = new Padding(10)
        };
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        actions.Controls.Add(CreateButton("Denetim kayıtlarını yenile", (_, _) => ReloadData()));
        topGroup.Controls.Add(actions);

        var gridGroup = new GroupControl
        {
            Text = "Son 500 Veri Değişikliği (Ekleme · Güncelleme · Silme)",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (auditGrid, auditView) = CreateGrid(showFilterRow: true,
            ("Id", "Kayıt No.", null),
            ("Actor", "Kullanıcı", null),
            ("Area", "Tablo", null),
            ("Action", "İşlem Türü", null),
            ("Key", "Kayıt Anahtarı", null),
            ("Time", "Zaman (UTC)", null));
        gridGroup.Controls.Add(auditGrid);

        var root = new Panel { Dock = DockStyle.Fill };
        root.Controls.Add(gridGroup);
        root.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        root.Controls.Add(topGroup);

        Controls.Add(root);
        root.BringToFront();
        ReloadData();
    }

    public override void ReloadData()
    {
        auditGrid.DataSource = audit.Recent();
        auditView.BestFitColumns();
    }
}
