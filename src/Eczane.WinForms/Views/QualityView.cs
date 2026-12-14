using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class QualityView : ModuleViewBase
{
    private readonly Quality quality;
    private readonly TextEdit gtinEdit = new();
    private readonly TextEdit lotEdit = new();
    private readonly TextEdit recallRefEdit = new();
    private readonly SpinEdit stockIdEdit = new();
    private readonly TextEdit reasonEdit = new();
    private readonly TextEdit locationEdit = new();
    private readonly SpinEdit readingEdit = new();
    private readonly SpinEdit minEdit = new();
    private readonly SpinEdit maxEdit = new();

    private readonly GroupControl riskGroup;
    private readonly GridControl riskGrid;
    private readonly GridView riskView;
    private readonly GridControl coldSummaryGrid;
    private readonly GridView coldSummaryView;
    private readonly GridControl tempGrid;
    private readonly GridView tempView;
    private readonly GridControl recallGrid;
    private readonly GridView recallView;

    public QualityView(Quality quality)
    {
        this.quality = quality;

        gtinEdit.Properties.NullValuePrompt = "8690000000005";
        lotEdit.Properties.NullValuePrompt = "PARTIA";
        recallRefEdit.Properties.NullValuePrompt = "GERI-01";
        locationEdit.Properties.NullValuePrompt = "Aşı Dolabı A";

        stockIdEdit.Properties.IsFloatValue = false;
        stockIdEdit.Properties.MinValue = 1;
        stockIdEdit.Value = 1;

        ConfigureTemperatureSpin(readingEdit, 4m);
        ConfigureTemperatureSpin(minEdit, 2m);
        ConfigureTemperatureSpin(maxEdit, 8m);

        var topForms = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 195,
            ColumnCount = 3,
            RowCount = 1
        };
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26F));
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));

        // 1. Parti Geri Çekme
        var recallFormGroup = new GroupControl
        {
            Text = "Parti Geri Çekme (Bakanlık / ÜTS / İTS)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var recallFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        recallFields.Controls.Add(CreateLabeledField("Ürün GTIN", gtinEdit, 145));
        recallFields.Controls.Add(CreateLabeledField("Parti", lotEdit, 100));
        recallFields.Controls.Add(CreateLabeledField("Karar referansı", recallRefEdit, 125));
        var recallButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
        recallButtons.Controls.Add(CreateButton("Karantinaya al", (_, _) => SetRecall(true)));
        recallButtons.Controls.Add(CreateButton("Kaydı kapat", (_, _) => SetRecall(false)));
        recallButtons.Controls.Add(CreateButton("Kapalıyı sil", (_, _) => DeleteRecall(), isDanger: true));
        recallFormGroup.Controls.Add(recallButtons);
        recallFormGroup.Controls.Add(recallFields);

        // 2. Stok Karantinası
        var quarantineGroup = new GroupControl
        {
            Text = "Stok Karantinası",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var qFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        qFields.Controls.Add(CreateLabeledField("Stok no.", stockIdEdit, 90));
        qFields.Controls.Add(CreateLabeledField("İşlem gerekçesi", reasonEdit, 175));
        var qButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
        qButtons.Controls.Add(CreateButton("Karantinaya al", (_, _) => ToggleQuarantine(release: false)));
        qButtons.Controls.Add(CreateButton("Rafa al", (_, _) => ToggleQuarantine(release: true)));
        quarantineGroup.Controls.Add(qButtons);
        quarantineGroup.Controls.Add(qFields);

        // 3. Sıcaklık Ölçümü
        var tempFormGroup = new GroupControl
        {
            Text = "Soğuk Zincir Sıcaklık Ölçümü",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var tempFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        tempFields.Controls.Add(CreateLabeledField("Konum", locationEdit, 130));
        tempFields.Controls.Add(CreateLabeledField("Ölçüm (°C)", readingEdit, 85));
        tempFields.Controls.Add(CreateLabeledField("Alt (°C)", minEdit, 75));
        tempFields.Controls.Add(CreateLabeledField("Üst (°C)", maxEdit, 75));
        var tempButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
        tempButtons.Controls.Add(CreateButton("Ölçümü kaydet", (_, _) => RecordTemperature()));
        tempFormGroup.Controls.Add(tempButtons);
        tempFormGroup.Controls.Add(tempFields);

        topForms.Controls.Add(recallFormGroup, 0, 0);
        topForms.Controls.Add(quarantineGroup, 1, 0);
        topForms.Controls.Add(tempFormGroup, 2, 0);

        // Alt Analiz Tabloları
        var gridsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2
        };
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
        gridsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));
        gridsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));

        riskGroup = new GroupControl
        {
            Text = "Finansal Miyad (SKT) Zarar Riski Analizi",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (riskGrid, riskView) = CreateGrid(showFilterRow: true,
            ("StockId", "Stok No.", null),
            ("Name", "Ürün", null),
            ("Lot", "Parti", null),
            ("Expiry", "SKT", "dd.MM.yyyy"),
            ("DaysLeft", "Kalan Gün", null),
            ("Quantity", "Adet", null),
            ("AtRiskAmount", "Risk Tutarı (TL)", "n2"),
            ("RiskLevel", "Risk Seviyesi", null),
            ("SuggestedAction", "Önerilen Aksiyon", null));
        riskGroup.Controls.Add(riskGrid);

        var coldSummaryGroup = new GroupControl
        {
            Text = "Konum Bazlı Kümülatif Soğuk Zincir Risk Analizi",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (coldSummaryGrid, coldSummaryView) = CreateGrid(showFilterRow: false,
            ("Location", "Konum", null),
            ("TotalReadings", "Ölçüm", null),
            ("BreachCount", "Sapma", null),
            ("MaxDeviation", "Maks. Aşım (°C)", "n1"),
            ("RiskStatus", "Kümülatif Durum", null));
        coldSummaryGroup.Controls.Add(coldSummaryGrid);

        var tempHistoryGroup = new GroupControl
        {
            Text = "Sıcaklık Ölçüm Kayıtları",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (tempGrid, tempView) = CreateGrid(showFilterRow: false,
            ("Location", "Konum", null),
            ("Measured", "Ölçüm (°C)", "n1"),
            ("Minimum", "Alt (°C)", "n1"),
            ("Maximum", "Üst (°C)", "n1"),
            ("State", "Durum", null));
        tempHistoryGroup.Controls.Add(tempGrid);

        var recallGridGroup = new GroupControl
        {
            Text = "Parti Geri Çekme Kayıtları",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (recallGrid, recallView) = CreateGrid(showFilterRow: false,
            ("Gtin", "GTIN", null),
            ("Lot", "Parti", null),
            ("Reference", "Referans", null),
            ("State", "Durum", null));
        recallView.RowClick += (_, e) =>
        {
            if (recallView.GetRow(e.RowHandle) is Recall r)
            {
                gtinEdit.Text = r.Gtin;
                lotEdit.Text = r.Lot;
                recallRefEdit.Text = r.Reference;
            }
        };
        recallGridGroup.Controls.Add(recallGrid);

        gridsLayout.Controls.Add(riskGroup, 0, 0);
        gridsLayout.SetColumnSpan(riskGroup, 3);
        gridsLayout.Controls.Add(coldSummaryGroup, 0, 1);
        gridsLayout.Controls.Add(tempHistoryGroup, 1, 1);
        gridsLayout.Controls.Add(recallGridGroup, 2, 1);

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
        var riskItems = quality.ExpiryRiskAnalysis();
        var totalRisk = quality.TotalAtRiskAmount();
        riskGroup.Text = $"Finansal Miyad (SKT) Zarar Riski Analizi  —  Toplam Risk Altındaki Stok: {totalRisk:N2} TL";

        riskGrid.DataSource = riskItems;
        coldSummaryGrid.DataSource = quality.ColdChainSummaries();
        tempGrid.DataSource = quality.Temperatures();
        recallGrid.DataSource = quality.Recalls();

        riskView.BestFitColumns();
        coldSummaryView.BestFitColumns();
        tempView.BestFitColumns();
        recallView.BestFitColumns();
    }

    private void SetRecall(bool active) => RunAction(() =>
    {
        quality.SetRecall(gtinEdit.Text, lotEdit.Text, recallRefEdit.Text, active);
    }, active ? "Parti geri çekmesi açıldı ve stoklar karantinaya alındı." : "Geri çekme kaydı kapatıldı.");

    private void DeleteRecall() => RunAction(() =>
    {
        quality.DeleteClosedRecall(gtinEdit.Text, lotEdit.Text);
    }, "Kapalı geri çekme kaydı silindi.");

    private void ToggleQuarantine(bool release) => RunAction(() =>
    {
        quality.Quarantine(Convert.ToInt64(stockIdEdit.Value), reasonEdit.Text, release);
    }, release ? "Stok tekrar rafa alındı." : "Stok karantinaya alındı.");

    private void RecordTemperature() => RunAction(() =>
    {
        quality.LogTemperature(locationEdit.Text, readingEdit.Value, minEdit.Value, maxEdit.Value);
    }, "Sıcaklık ölçümü kaydedildi ve kümülatif soğuk zincir analizi güncellendi.");

    private static void ConfigureTemperatureSpin(SpinEdit spin, decimal initialValue)
    {
        spin.Properties.MinValue = -100m;
        spin.Properties.MaxValue = 100m;
        spin.Properties.Increment = 0.5m;
        spin.Properties.Mask.EditMask = "n1";
        spin.Properties.Mask.UseMaskAsDisplayFormat = true;
        spin.Value = initialValue;
    }
}
