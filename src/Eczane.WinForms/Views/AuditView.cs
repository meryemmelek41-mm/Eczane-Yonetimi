using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class AuditView : ModuleViewBase
{
    private readonly Audit audit;
    private readonly IBackupService backups;
    private readonly Action onDatabaseRestored;
    private readonly GridControl auditGrid;
    private readonly GridView auditView;

    public AuditView(Audit audit, IBackupService backups, Action onDatabaseRestored)
    {
        this.audit = audit;
        this.backups = backups;
        this.onDatabaseRestored = onDatabaseRestored;

        var topGroup = new GroupControl
        {
            Text = "İşlem Denetim İzi ve SQLite Yedekleme / Geri Yükleme (Yalnızca Eczacı Rolüne Açık)",
            Dock = DockStyle.Top,
            Height = 82,
            Padding = new Padding(10)
        };
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        actions.Controls.Add(CreateButton("Denetim kayıtlarını yenile", (_, _) => ReloadData()));
        actions.Controls.Add(CreateButton("Veritabanı Yedeği Al (.sqlite)", (_, _) => CreateBackup()));
        actions.Controls.Add(CreateButton("Yedekten Güvenli Geri Yükle", (_, _) => RestoreBackup(), isDanger: true));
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

    private void CreateBackup()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "SQLite Veritabanı Yedeğini Kaydet",
            FileName = $"eczane-yedek-{DateTime.Now:yyyyMMdd-HHmm}.sqlite",
            Filter = "SQLite Veritabanı (*.sqlite)|*.sqlite"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        string? savedPath = null;
        RunAction(() =>
        {
            savedPath = backups.Backup(dialog.FileName);
        }, "Doğrulanmış SQLite veritabanı yedeği oluşturuldu.");

        if (savedPath is not null)
        {
            XtraMessageBox.Show(this,
                $"Bütünlük kontrolünden geçmiş yedek oluşturuldu:\r\n{savedPath}",
                "Yedekleme Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void RestoreBackup()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Geri Yüklenecek SQLite Yedeğini Seç",
            Filter = "SQLite Veritabanı (*.sqlite)|*.sqlite"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var confirm = XtraMessageBox.Show(this,
            "Seçili yedek doğrulandıktan sonra mevcut veritabanı önce otomatik güvenlik kopyasına yedeklenecek ve ardından geri yükleme yapılacaktır.\r\n\r\nDevam etmek istiyor musunuz?",
            "Güvenli Geri Yükleme Onayı", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes)
            return;

        string? safetyBackup = null;
        RunAction(() =>
        {
            safetyBackup = backups.Restore(dialog.FileName);
            onDatabaseRestored();
        }, "Yedek doğrulandı ve güvenli şekilde geri yüklendi.");

        if (safetyBackup is not null)
        {
            XtraMessageBox.Show(this,
                $"Geri yükleme tamamlandı.\r\n\r\nÖnceki veritabanınızın otomatik güvenlik kopyası:\r\n{safetyBackup}",
                "Geri Yükleme Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
