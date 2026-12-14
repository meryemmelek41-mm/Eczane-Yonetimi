using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class ProcurementView : ModuleViewBase
{
    private readonly Procurement procurement;
    private readonly TextEdit supplierCodeEdit = new();
    private readonly TextEdit supplierNameEdit = new();
    private readonly LookUpEdit supplierLookUp = new();
    private readonly TextEdit documentEdit = new();
    private readonly TextEdit lineEdit = new();
    private readonly TextEdit identifierEdit = new();
    private readonly SpinEdit quantityEdit = new();
    private readonly SpinEdit costEdit = new();
    private readonly CheckEdit serialisedCheck = new() { Text = "Kutu bazında takip", Checked = true };
    private readonly SpinEdit stockIdEdit = new();
    private readonly SpinEdit countedEdit = new();
    private readonly TextEdit countRefEdit = new();

    private readonly GridControl suppliersGrid;
    private readonly GridView suppliersView;
    private readonly GridControl receiptsGrid;
    private readonly GridView receiptsView;
    private readonly GridControl countsGrid;
    private readonly GridView countsView;

    public ProcurementView(Procurement procurement)
    {
        this.procurement = procurement;

        supplierLookUp.Properties.DisplayMember = "Name";
        supplierLookUp.Properties.ValueMember = "Code";
        supplierLookUp.Properties.NullText = "Tedarikçi seçin";
        supplierLookUp.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        supplierLookUp.Properties.Columns.Add(new LookUpColumnInfo("Code", "Kod", 70));
        supplierLookUp.Properties.Columns.Add(new LookUpColumnInfo("Name", "Unvan", 160));

        quantityEdit.Properties.IsFloatValue = false;
        quantityEdit.Properties.MinValue = 1;
        quantityEdit.Properties.MaxValue = 100_000;
        quantityEdit.Value = 1;

        costEdit.Properties.MinValue = 0;
        costEdit.Properties.MaxValue = 100_000_000;
        costEdit.Properties.Mask.EditMask = "n2";
        costEdit.Properties.Mask.UseMaskAsDisplayFormat = true;

        stockIdEdit.Properties.IsFloatValue = false;
        stockIdEdit.Properties.MinValue = 1;
        stockIdEdit.Value = 1;

        countedEdit.Properties.IsFloatValue = false;
        countedEdit.Properties.MinValue = 0;
        countedEdit.Properties.MaxValue = 100_000;

        var topForms = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 270,
            ColumnCount = 2,
            RowCount = 2
        };
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
        topForms.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));
        topForms.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));

        // 1. Tedarikçi Kartı
        var supplierGroup = new GroupControl
        {
            Text = "Tedarikçi Kartı (Ekle / Güncelle / Sil)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var supplierFields = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 58 };
        supplierFields.Controls.Add(CreateLabeledField("Kod", supplierCodeEdit, 120));
        supplierFields.Controls.Add(CreateLabeledField("Unvan", supplierNameEdit, 220));
        var supplierButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38 };
        supplierButtons.Controls.Add(CreateButton("Tedarikçiyi kaydet", (_, _) => SaveSupplier()));
        supplierButtons.Controls.Add(CreateButton("Tedarikçiyi sil", (_, _) => DeleteSupplier(), isDanger: true));
        supplierGroup.Controls.Add(supplierButtons);
        supplierGroup.Controls.Add(supplierFields);

        // 2. Fizikî Sayım
        var countGroup = new GroupControl
        {
            Text = "Fizikî Sayım",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var countFields = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 58 };
        countFields.Controls.Add(CreateLabeledField("Stok no.", stockIdEdit, 100));
        countFields.Controls.Add(CreateLabeledField("Sayılan adet", countedEdit, 110));
        countFields.Controls.Add(CreateLabeledField("Sayım referansı", countRefEdit, 150));
        var countButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38 };
        countButtons.Controls.Add(CreateButton("Sayımı kaydet", (_, _) => RecordCount()));
        countGroup.Controls.Add(countButtons);
        countGroup.Controls.Add(countFields);

        // 3. Mal Kabul Satırı (sağ sütun, iki satır yüksekliğinde)
        var acceptGroup = new GroupControl
        {
            Text = "Mal Kabul Satırı",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var acceptFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        acceptFields.Controls.Add(CreateLabeledField("Tedarikçi", supplierLookUp, 210));
        acceptFields.Controls.Add(CreateLabeledField("Belge no.", documentEdit, 130));
        acceptFields.Controls.Add(CreateLabeledField("Satır no.", lineEdit, 100));
        acceptFields.Controls.Add(CreateLabeledField("GTIN veya GS1 karekodu", identifierEdit, 300));
        acceptFields.Controls.Add(CreateLabeledField("Adet", quantityEdit, 95));
        acceptFields.Controls.Add(CreateLabeledField("Birim maliyet (TL)", costEdit, 135));
        serialisedCheck.Width = 155;
        serialisedCheck.Margin = new Padding(4, 22, 8, 4);
        acceptFields.Controls.Add(serialisedCheck);
        var acceptButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38 };
        acceptButtons.Controls.Add(CreateButton("Mal kabulünü kaydet", (_, _) => AcceptReceipt()));
        acceptGroup.Controls.Add(acceptButtons);
        acceptGroup.Controls.Add(acceptFields);

        topForms.Controls.Add(supplierGroup, 0, 0);
        topForms.Controls.Add(countGroup, 0, 1);
        topForms.Controls.Add(acceptGroup, 1, 0);
        topForms.SetRowSpan(acceptGroup, 2);

        // Alt Tablolar
        var gridsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1
        };
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26F));
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));

        var supGridGroup = new GroupControl { Text = "Tedarikçiler", Dock = DockStyle.Fill, Padding = new Padding(4) };
        (suppliersGrid, suppliersView) = CreateGrid(showFilterRow: false,
            ("Code", "Kod", null),
            ("Name", "Unvan", null));
        suppliersView.RowClick += (_, e) =>
        {
            if (suppliersView.GetRow(e.RowHandle) is Supplier s)
            {
                supplierCodeEdit.Text = s.Code;
                supplierNameEdit.Text = s.Name;
            }
        };
        supGridGroup.Controls.Add(suppliersGrid);

        var recGridGroup = new GroupControl { Text = "Mal Kabul Geçmişi", Dock = DockStyle.Fill, Padding = new Padding(4) };
        (receiptsGrid, receiptsView) = CreateGrid(showFilterRow: false,
            ("Supplier", "Tedarikçi", null),
            ("Document", "Belge", null),
            ("StockId", "Stok No.", null),
            ("Quantity", "Adet", null),
            ("UnitCost", "Birim Maliyet", "n2"));
        recGridGroup.Controls.Add(receiptsGrid);

        var cntGridGroup = new GroupControl { Text = "Sayım Farkları", Dock = DockStyle.Fill, Padding = new Padding(4) };
        (countsGrid, countsView) = CreateGrid(showFilterRow: false,
            ("StockId", "Stok No.", null),
            ("Expected", "Kayıtlı", null),
            ("Counted", "Sayılan", null),
            ("Difference", "Fark", null),
            ("Reference", "Referans", null));
        cntGridGroup.Controls.Add(countsGrid);

        gridsLayout.Controls.Add(supGridGroup, 0, 0);
        gridsLayout.Controls.Add(recGridGroup, 1, 0);
        gridsLayout.Controls.Add(cntGridGroup, 2, 0);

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
        var suppliers = procurement.Suppliers();
        suppliersGrid.DataSource = suppliers;
        supplierLookUp.Properties.DataSource = suppliers;
        receiptsGrid.DataSource = procurement.Receipts();
        countsGrid.DataSource = procurement.Counts();

        suppliersView.BestFitColumns();
        receiptsView.BestFitColumns();
        countsView.BestFitColumns();
    }

    private void SaveSupplier() => RunAction(() =>
    {
        procurement.SaveSupplier(supplierCodeEdit.Text, supplierNameEdit.Text);
    }, "Tedarikçi kaydedildi.");

    private void DeleteSupplier() => RunAction(() =>
    {
        procurement.Delete(supplierCodeEdit.Text);
        supplierCodeEdit.Text = string.Empty;
        supplierNameEdit.Text = string.Empty;
    }, "Tedarikçi silindi.");

    private void AcceptReceipt() => RunAction(() =>
    {
        var selectedCode = supplierLookUp.EditValue as string;
        procurement.Accept(selectedCode, documentEdit.Text, lineEdit.Text, identifierEdit.Text,
            Convert.ToInt32(quantityEdit.Value), costEdit.Value, serialisedCheck.Checked);
        identifierEdit.Text = string.Empty;
        if (procurement.LastFulfilledShortages > 0)
        {
            XtraMessageBox.Show(this,
                $"Kabul edilen ürün için bekleyen {procurement.LastFulfilledShortages} adet Yok-İlaç hasta talebi otomatik olarak 'Karşılandı' durumuna güncellendi!",
                "Yok İlaç Talep Radarı Bildirimi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }, "Mal kabulü kaydedildi.");

    private void RecordCount() => RunAction(() =>
    {
        procurement.Count(Convert.ToInt64(stockIdEdit.Value), Convert.ToInt32(countedEdit.Value), countRefEdit.Text);
    }, "Sayım farkı kaydedildi.");
}
