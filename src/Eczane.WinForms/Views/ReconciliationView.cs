using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class ReconciliationView : ModuleViewBase
{
    private readonly Reconciliation reconciliation;
    private readonly LookUpEdit kindLookUp = new();
    private readonly TextEdit localRefEdit = new();
    private readonly SpinEdit taskIdEdit = new();
    private readonly TextEdit responseEdit = new();

    private readonly GroupControl missingGroup;
    private readonly GridControl tasksGrid;
    private readonly GridView tasksView;
    private readonly GridControl eventsGrid;
    private readonly GridView eventsView;
    private readonly GridControl missingGrid;
    private readonly GridView missingView;

    public ReconciliationView(Reconciliation reconciliation)
    {
        this.reconciliation = reconciliation;

        kindLookUp.Properties.DisplayMember = "Label";
        kindLookUp.Properties.ValueMember = "Key";
        kindLookUp.Properties.DataSource = Reconciliation.Kinds;
        kindLookUp.Properties.NullText = "Kurum işlem türü seçin";
        kindLookUp.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        kindLookUp.Properties.Columns.Add(new LookUpColumnInfo("Key", "Kod", 110));
        kindLookUp.Properties.Columns.Add(new LookUpColumnInfo("Label", "Kurum / İşlem", 210));

        localRefEdit.Properties.NullValuePrompt = "SAT-01";
        responseEdit.Properties.NullValuePrompt = "DEMO-YANIT-01";

        taskIdEdit.Properties.IsFloatValue = false;
        taskIdEdit.Properties.MinValue = 1;
        taskIdEdit.Value = 1;

        var topForms = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 195,
            ColumnCount = 2,
            RowCount = 1
        };
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));

        // 1. Kuyruğa Ekleme ve Otomatik Mutabakat Taraması
        var queueGroup = new GroupControl
        {
            Text = "Kurum Bildirim Kuyruğu (İTS · MEDULA · Reçetem · ÜTS · GİB)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var queueFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        queueFields.Controls.Add(CreateLabeledField("Kurum işlemi", kindLookUp, 240));
        queueFields.Controls.Add(CreateLabeledField("Yerel referans", localRefEdit, 145));
        var queueButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42 };
        queueButtons.Controls.Add(CreateButton("Kuyruğa ekle", (_, _) => EnqueueTask()));
        queueButtons.Controls.Add(CreateButton("Eksik bildirimleri otomatik kuyruğa al", (_, _) => AutoQueueMissing()));
        queueGroup.Controls.Add(queueButtons);
        queueGroup.Controls.Add(queueFields);

        // 2. Demo Yanıt, Yeniden Deneme ve Silme
        var responseGroup = new GroupControl
        {
            Text = "Demo Kurum Yanıtı ve Yeniden Sıralama (Retry)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var respFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        respFields.Controls.Add(CreateLabeledField("Takip no.", taskIdEdit, 100));
        respFields.Controls.Add(CreateLabeledField("Demo yanıt referansı", responseEdit, 210));
        var respButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42 };
        respButtons.Controls.Add(CreateButton("Demo teyit", (_, _) => UpdateTask(true)));
        respButtons.Controls.Add(CreateButton("Demo ret", (_, _) => UpdateTask(false)));
        respButtons.Controls.Add(CreateButton("Yeniden sırala", (_, _) => UpdateTask(null)));
        respButtons.Controls.Add(CreateButton("Teyitsizi sil", (_, _) => DeleteTask(), isDanger: true));
        responseGroup.Controls.Add(respButtons);
        responseGroup.Controls.Add(respFields);

        topForms.Controls.Add(queueGroup, 0, 0);
        topForms.Controls.Add(responseGroup, 1, 0);

        // Alt Tablolar
        var gridsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2
        };
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        gridsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 56F));
        gridsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 44F));

        var tasksGroup = new GroupControl
        {
            Text = "Kurum Bildirim Takip Listesi (Seçmek için satıra tıklayın)",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (tasksGrid, tasksView) = CreateGrid(showFilterRow: true,
            ("Id", "Takip No.", null),
            ("Kind", "İşlem Kodu", null),
            ("LocalReference", "Yerel Referans", null),
            ("State", "Durum", null),
            ("SimulatedReference", "Kurum Yanıt No.", null));
        tasksGroup.Controls.Add(tasksGrid);

        var eventsGroup = new GroupControl
        {
            Text = "Bildirim Deneme ve Durum Geçmişi",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (eventsGrid, eventsView) = CreateGrid(showFilterRow: false,
            ("Id", "Olay No.", null),
            ("TaskId", "Takip No.", null),
            ("State", "Geçilen Durum", null),
            ("SimulatedReference", "Yanıt No.", null));
        eventsGroup.Controls.Add(eventsGrid);

        tasksView.RowClick += (_, e) =>
        {
            if (tasksView.GetRow(e.RowHandle) is OfficialTask task)
            {
                taskIdEdit.Value = task.Id;
                eventsGrid.DataSource = reconciliation.Events(task.Id);
                eventsView.BestFitColumns();
            }
        };

        missingGroup = new GroupControl
        {
            Text = "Mutabakat Açığı Radarı — Bildirimi Eksik Satış ve Kapalı Reçeteler",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (missingGrid, missingView) = CreateGrid(showFilterRow: false,
            ("Area", "Kaynak Modül", null),
            ("LocalReference", "Yerel Referans", null),
            ("SuggestedKind", "Kod", null),
            ("SuggestedLabel", "Önerilen Kurum Bildirimi", null));
        missingView.RowClick += (_, e) =>
        {
            if (missingView.GetRow(e.RowHandle) is UnreconciledItem m)
            {
                kindLookUp.EditValue = m.SuggestedKind;
                localRefEdit.Text = m.LocalReference;
            }
        };
        missingGroup.Controls.Add(missingGrid);

        gridsLayout.Controls.Add(tasksGroup, 0, 0);
        gridsLayout.Controls.Add(eventsGroup, 1, 0);
        gridsLayout.Controls.Add(missingGroup, 0, 1);
        gridsLayout.SetColumnSpan(missingGroup, 2);

        var root = new Panel { Dock = DockStyle.Fill };
        root.Controls.Add(gridsLayout);
        root.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
        root.Controls.Add(topForms);

        Controls.Add(root);
        root.BringToFront();
        ReloadData();
    }

    public override void ReloadData()
    {
        tasksGrid.DataSource = reconciliation.History();
        eventsGrid.DataSource = reconciliation.Events();
        var missing = reconciliation.DetectUnreconciledItems();
        missingGrid.DataSource = missing;
        missingGroup.Text =
            $"Mutabakat Açığı Radarı — Bildirimi Eksik Satış ve Kapalı Reçeteler ({missing.Count} açık işlem)";

        tasksView.BestFitColumns();
        eventsView.BestFitColumns();
        missingView.BestFitColumns();
    }

    private void EnqueueTask() => RunAction(() =>
    {
        reconciliation.Queue(kindLookUp.EditValue as string, localRefEdit.Text);
        localRefEdit.Text = string.Empty;
    }, "Kurum bildirimi takip kuyruğuna eklendi.");

    private void AutoQueueMissing() => RunAction(() =>
    {
        var count = reconciliation.AutoQueueMissing();
        _ = count;
    }, "Bildirimi unutulmuş yerel işlemler otomatik olarak tespit edilip kuyruğa alındı.");

    private void UpdateTask(bool? success) => RunAction(() =>
    {
        reconciliation.Update(Convert.ToInt64(taskIdEdit.Value), success, responseEdit.Text);
    }, "Kurum bildirim durumu ve deneme geçmişi güncellendi.");

    private void DeleteTask() => RunAction(() =>
    {
        reconciliation.DeletePending(Convert.ToInt64(taskIdEdit.Value));
    }, "Teyitsiz kurum bildirim kaydı silindi.");
}
