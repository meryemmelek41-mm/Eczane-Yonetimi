using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrintingLinks;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class ReportsView : ModuleViewBase
{
    private readonly Reports reports;
    private readonly LabelControl metricsLabel = new();
    private readonly GridControl levelsGrid;
    private readonly GridView levelsView;
    private readonly GridControl fefoGrid;
    private readonly GridView fefoView;

    public ReportsView(Reports reports)
    {
        this.reports = reports;

        var topGroup = new GroupControl
        {
            Text = "Stok Özeti ve Çok Biçimli Rapor Dışa Aktarma (IReportExporter)",
            Dock = DockStyle.Top,
            Height = 115,
            Padding = new Padding(10)
        };

        metricsLabel.Dock = DockStyle.Top;
        metricsLabel.AutoSizeMode = LabelAutoSizeMode.None;
        metricsLabel.Height = 26;
        metricsLabel.Appearance.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        metricsLabel.Appearance.ForeColor = Color.FromArgb(21, 47, 41);
        metricsLabel.Appearance.Options.UseFont = true;
        metricsLabel.Appearance.Options.UseForeColor = true;

        var buttonsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42
        };
        buttonsFlow.Controls.Add(CreateButton("Verileri yenile", (_, _) => ReloadData()));
        foreach (var exporter in reports.Exporters)
        {
            var currentExporter = exporter;
            buttonsFlow.Controls.Add(CreateButton($"Dışa aktar: {currentExporter.FormatName}",
                (_, _) => ExportReport(currentExporter)));
        }
        buttonsFlow.Controls.Add(CreateButton("PDF Rapor İndir (.pdf)", (_, _) => ExportCombinedPdf()));

        topGroup.Controls.Add(buttonsFlow);
        topGroup.Controls.Add(metricsLabel);

        var gridsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        gridsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
        gridsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));

        var levelsGroup = new GroupControl
        {
            Text = "Asgari Stok Seviyeleri ve Sipariş Önerileri",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (levelsGrid, levelsView) = CreateGrid(showFilterRow: true,
            ("Gtin", "GTIN", null),
            ("Name", "Ürün", null),
            ("Minimum", "Asgari Stok", null),
            ("Saleable", "Satılabilir (Raf)", null),
            ("Quarantined", "Karantina", null),
            ("OrderSuggestion", "Sipariş Önerisi", null));
        levelsGroup.Controls.Add(levelsGrid);

        var fefoGroup = new GroupControl
        {
            Text = "FEFO — Önce Tarihi Dolacak Satılabilir Raf Stokları",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (fefoGrid, fefoView) = CreateGrid(showFilterRow: true,
            ("Id", "Stok No.", null),
            ("Name", "Ürün", null),
            ("Serial", "Seri", null),
            ("Lot", "Parti", null),
            ("Expiry", "SKT", "dd.MM.yyyy"),
            ("Quantity", "Adet", null));
        fefoGroup.Controls.Add(fefoGrid);

        gridsLayout.Controls.Add(levelsGroup, 0, 0);
        gridsLayout.Controls.Add(fefoGroup, 0, 1);

        var root = new Panel { Dock = DockStyle.Fill };
        root.Controls.Add(gridsLayout);
        root.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        root.Controls.Add(topGroup);

        Controls.Add(root);
        root.BringToFront();
        ReloadData();
    }

    public override void ReloadData()
    {
        var levels = reports.Levels();
        var fefo = reports.Fefo();

        metricsLabel.Text =
            $"Kayıtlı Ürün Kartı: {levels.Count}   |   " +
            $"Asgari Stok Altında: {levels.Count(row => row.BelowMinimum)}   |   " +
            $"Karantinadaki Adet: {levels.Sum(row => row.Quarantined)}   |   " +
            $"FEFO Takipli Kutu: {fefo.Count}";

        levelsGrid.DataSource = levels;
        fefoGrid.DataSource = fefo;
        levelsView.BestFitColumns();
        fefoView.BestFitColumns();
    }

    private void ExportReport(IReportExporter exporter)
    {
        using var dialog = new SaveFileDialog
        {
            Title = exporter.FormatName,
            FileName = $"eczane-rapor{exporter.FileExtension}",
            Filter = $"{exporter.FormatName} (*{exporter.FileExtension})|*{exporter.FileExtension}"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        RunAction(() =>
        {
            var bytes = reports.ExportWith(exporter);
            File.WriteAllBytes(dialog.FileName, bytes);
        }, $"{exporter.FormatName} başarıyla kaydedildi: {dialog.FileName}");
    }

    private void ExportCombinedPdf()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "PDF Rapor İndir (.pdf)",
            FileName = $"eczane-rapor-{DateTime.Now:yyyyMMdd}.pdf",
            Filter = "PDF Belgesi (*.pdf)|*.pdf"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        RunAction(() =>
        {
            using var printingSystem = new PrintingSystem();
            using var compositeLink = new CompositeLink(printingSystem)
            {
                Margins = new System.Drawing.Printing.Margins(35, 35, 50, 45),
                PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4,
                Landscape = true
            };

            var header = new Link(printingSystem);
            header.CreateDetailArea += (_, e) =>
            {
                var titleBrick = e.Graph.DrawString(
                    "Eczane Yönetimi Otomasyonu — Stok Seviyeleri ve FEFO Raporu",
                    Color.FromArgb(16, 46, 38),
                    new RectangleF(0, 0, 1000, 28),
                    BorderSide.None);
                titleBrick.Font = new Font("Segoe UI", 14F, FontStyle.Bold);

                var infoBrick = e.Graph.DrawString(
                    $"Tarih: {DateTime.Now:dd.MM.yyyy HH:mm}   |   {metricsLabel.Text}",
                    Color.FromArgb(60, 60, 60),
                    new RectangleF(0, 30, 1000, 20),
                    BorderSide.None);
                infoBrick.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            };

            var levelsTitle = new Link(printingSystem);
            levelsTitle.CreateDetailArea += (_, e) =>
            {
                var brick = e.Graph.DrawString(
                    "1) Asgari Stok Seviyeleri ve Sipariş Önerileri",
                    Color.FromArgb(21, 47, 41),
                    new RectangleF(0, 12, 600, 22),
                    BorderSide.None);
                brick.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            };

            var fefoTitle = new Link(printingSystem);
            fefoTitle.CreateDetailArea += (_, e) =>
            {
                var brick = e.Graph.DrawString(
                    "2) FEFO — Önce Tarihi Dolacak Satılabilir Raf Stokları",
                    Color.FromArgb(21, 47, 41),
                    new RectangleF(0, 18, 600, 22),
                    BorderSide.None);
                brick.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            };

            using var levelsLink = new PrintableComponentLink(printingSystem) { Component = levelsGrid };
            using var fefoLink = new PrintableComponentLink(printingSystem) { Component = fefoGrid };

            compositeLink.Links.AddRange([header, levelsTitle, levelsLink, fefoTitle, fefoLink]);
            compositeLink.CreateDocument();
            printingSystem.ExportToPdf(dialog.FileName);
        }, $"PDF raporu başarıyla kaydedildi: {dialog.FileName}");
    }
}
