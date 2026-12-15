using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class PrescriptionView : ModuleViewBase
{
    private readonly Prescriptions prescriptions;
    private readonly Catalog catalog;
    private readonly TextEdit referenceEdit = new();
    private readonly ComboBoxEdit channelCombo = new();
    private readonly LookUpEdit productLookUp = new();
    private readonly SpinEdit qtyEdit = new();

    private readonly GroupControl linesGroup;
    private readonly GridControl historyGrid;
    private readonly GridView historyView;
    private readonly GridControl linesGrid;
    private readonly GridView linesView;

    public PrescriptionView(Prescriptions prescriptions, Catalog catalog)
    {
        this.prescriptions = prescriptions;
        this.catalog = catalog;

        referenceEdit.Properties.NullValuePrompt = "DEMO-001";
        channelCombo.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        channelCombo.Properties.Items.AddRange(["MEDULA", "Reçetem", "Matbu demo"]);
        channelCombo.SelectedIndex = 0;

        productLookUp.Properties.DisplayMember = "Name";
        productLookUp.Properties.ValueMember = "Gtin";
        productLookUp.Properties.NullText = "Katalogdan ilaç/ürün seçin";
        productLookUp.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        productLookUp.Properties.Columns.Add(new LookUpColumnInfo("Gtin", "GTIN", 115));
        productLookUp.Properties.Columns.Add(new LookUpColumnInfo("Name", "Ürün", 170));
        productLookUp.Properties.Columns.Add(new LookUpColumnInfo("Price", "Fiyat (TL)", 80));

        qtyEdit.Properties.IsFloatValue = false;
        qtyEdit.Properties.MinValue = 1;
        qtyEdit.Properties.MaxValue = 100;
        qtyEdit.Value = 1;

        var topForms = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 195,
            ColumnCount = 2,
            RowCount = 1
        };
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));

        // 1. Reçete Başlığı ve Durum Geçişleri
        var headerGroup = new GroupControl
        {
            Text = "Sentetik Reçete Başlığı ve Eczacı Onay Geçişleri",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var headerFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        headerFields.Controls.Add(CreateLabeledField("Sentetik reçete referansı", referenceEdit, 190));
        headerFields.Controls.Add(CreateLabeledField("Kanal", channelCombo, 160));
        var headerButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42 };
        headerButtons.Controls.Add(CreateButton("Taslak oluştur", (_, _) => CreateDraft()));
        headerButtons.Controls.Add(CreateButton("İncelendi", (_, _) => MoveState("İncelendi")));
        headerButtons.Controls.Add(CreateButton("Kapat", (_, _) => MoveState("Kapalı")));
        headerButtons.Controls.Add(CreateButton("İptal", (_, _) => MoveState("İptal"), isDanger: true));
        headerButtons.Controls.Add(CreateButton("Taslağı sil", (_, _) => DeleteDraft(), isDanger: true));
        headerGroup.Controls.Add(headerButtons);
        headerGroup.Controls.Add(headerFields);

        // 2. Reçete İlaç Satırı Ekle / Sil
        var lineFormGroup = new GroupControl
        {
            Text = "Reçete İlaç Satırı (Taslak Durumunda)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var lineFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        lineFields.Controls.Add(CreateLabeledField("Katalog ürünü", productLookUp, 250));
        lineFields.Controls.Add(CreateLabeledField("Adet", qtyEdit, 90));
        var lineButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42 };
        lineButtons.Controls.Add(CreateButton("Satırı kaydet", (_, _) => SaveLine()));
        lineButtons.Controls.Add(CreateButton("Satırı sil", (_, _) => RemoveLine(), isDanger: true));
        lineFormGroup.Controls.Add(lineButtons);
        lineFormGroup.Controls.Add(lineFields);

        topForms.Controls.Add(headerGroup, 0, 0);
        topForms.Controls.Add(lineFormGroup, 1, 0);

        // Alt Tablolar
        var gridsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));

        var historyGroup = new GroupControl
        {
            Text = "Reçete Kayıtları (İncelemek için satıra tıklayın)",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (historyGrid, historyView) = CreateGrid(showFilterRow: true,
            ("Reference", "Referans", null),
            ("Channel", "Kanal", null),
            ("State", "Durum", null),
            ("Lines", "Satır", null),
            ("Day", "Tarih", "dd.MM.yyyy"));
        historyView.RowClick += (_, e) =>
        {
            if (historyView.GetRow(e.RowHandle) is Prescription p)
            {
                referenceEdit.Text = p.Reference;
                channelCombo.Text = p.Channel;
                LoadSelectedLines();
            }
        };
        historyGroup.Controls.Add(historyGrid);

        linesGroup = new GroupControl
        {
            Text = "Reçete Satırları, Raf Stoğu Uygunluğu ve Polifarmasi Kontrolü",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (linesGrid, linesView) = CreateGrid(showFilterRow: false,
            ("Gtin", "GTIN", null),
            ("Product", "Ürün", null),
            ("Quantity", "Reçete Adedi", null),
            ("AvailableOnShelf", "Raftaki Stok", null),
            ("LineTotal", "Tutar (TL)", "n2"),
            ("StockReadiness", "Stok Uygunluğu", null));
        linesView.RowClick += (_, e) =>
        {
            if (linesView.GetRow(e.RowHandle) is PrescriptionLineDetail detail)
            {
                productLookUp.EditValue = detail.Gtin;
                qtyEdit.Value = detail.Quantity;
            }
        };
        linesGroup.Controls.Add(linesGrid);

        gridsLayout.Controls.Add(historyGroup, 0, 0);
        gridsLayout.Controls.Add(linesGroup, 1, 0);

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
        productLookUp.Properties.DataSource = catalog.Products();
        historyGrid.DataSource = prescriptions.History();
        historyView.BestFitColumns();
        LoadSelectedLines();
    }

    private void LoadSelectedLines()
    {
        var currentRef = referenceEdit.Text?.Trim();
        if (string.IsNullOrEmpty(currentRef) || !currentRef.StartsWith("DEMO-", StringComparison.OrdinalIgnoreCase))
        {
            linesGrid.DataSource = Array.Empty<PrescriptionLineDetail>();
            linesGroup.Text = "Reçete Satırları, Raf Stoğu Uygunluğu ve Polifarmasi Kontrolü";
            return;
        }

        try
        {
            var evaluated = prescriptions.EvaluateLines(currentRef);
            linesGrid.DataSource = evaluated;
            linesGroup.Text = $"{currentRef.ToUpperInvariant()}  —  {prescriptions.BuildPharmacistReviewNote(currentRef)}";
            linesView.BestFitColumns();
        }
        catch (RuleException)
        {
            linesGrid.DataSource = Array.Empty<PrescriptionLineDetail>();
        }
    }

    private void CreateDraft() => RunAction(() =>
    {
        prescriptions.Create(referenceEdit.Text, channelCombo.Text);
    }, "Reçete taslağı oluşturuldu.");

    private void SaveLine() => RunAction(() =>
    {
        var gtin = productLookUp.EditValue as string
            ?? throw new RuleException("Önce katalog listesinden bir ürün seçin.");
        prescriptions.AddLine(referenceEdit.Text, gtin, Convert.ToInt32(qtyEdit.Value));
    }, "Reçete ilaç satırı kaydedildi ve raf stoğu uygunluğu kontrol edildi.");

    private void RemoveLine() => RunAction(() =>
    {
        var gtin = productLookUp.EditValue as string
            ?? throw new RuleException("Silmek için katalog veya satır listesinden bir ürün seçin.");
        prescriptions.RemoveLine(referenceEdit.Text, gtin);
    }, "Reçete ilaç satırı silindi.");

    private void MoveState(string state) => RunAction(() =>
    {
        prescriptions.Transition(referenceEdit.Text, state);
    }, $"Reçete durumu '{state}' olarak güncellendi.");

    private void DeleteDraft() => RunAction(() =>
    {
        prescriptions.Delete(referenceEdit.Text);
        referenceEdit.Text = string.Empty;
    }, "Reçete taslağı silindi.");
}
