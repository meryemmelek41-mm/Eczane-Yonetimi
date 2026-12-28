using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class StockView : ModuleViewBase
{
    private readonly Inventory inventory;
    private readonly Catalog catalog;
    private readonly TextEdit scanEdit = new();
    private readonly TextEdit referenceEdit = new();
    private readonly GridControl stockGrid;
    private readonly GridView stockView;
    private readonly GridControl movementGrid;
    private readonly GridView movementView;
    private CameraScanBridge? cameraBridge;

    public StockView(Inventory inventory, Catalog catalog)
    {
        this.inventory = inventory;
        this.catalog = catalog;

        scanEdit.Properties.NullValuePrompt = "GS1 karekod okut veya yapıştır (Enter ile anında kaydet)";
        scanEdit.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ReceiveBox();
            }
        };
        referenceEdit.Text = $"GIRIS-{DateTime.Now:HHmm}";
        referenceEdit.Properties.NullValuePrompt = "GIRIS-01";

        var receiveGroup = new GroupControl
        {
            Text = "Kutu Kabulü (GS1 DataMatrix Karekod · USB Okuyucu / Enter Destekli)",
            Dock = DockStyle.Top,
            Height = 148,
            Padding = new Padding(10)
        };

        var fieldsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 62
        };
        fieldsFlow.Controls.Add(CreateLabeledField("GS1 karekodu", scanEdit, 450));
        fieldsFlow.Controls.Add(CreateLabeledField("Giriş referansı", referenceEdit, 180));

        var actionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 40
        };
        actionsFlow.Controls.Add(CreateButton("Kutuyu kaydet (Enter)", (_, _) => ReceiveBox()));
        actionsFlow.Controls.Add(CreateButton("Kamera ile Karekod Oku", (_, _) => OpenCameraScanner()));

        receiveGroup.Controls.Add(actionsFlow);
        receiveGroup.Controls.Add(fieldsFlow);

        var gridsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        gridsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 60F));
        gridsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));

        var stockGroup = new GroupControl
        {
            Text = "Stok Kayıtları",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (stockGrid, stockView) = CreateGrid(showFilterRow: true,
            ("Id", "Stok No.", null),
            ("Name", "Ürün", null),
            ("Gtin", "GTIN", null),
            ("Serial", "Seri", null),
            ("Lot", "Parti", null),
            ("Expiry", "SKT", "dd.MM.yyyy"),
            ("Quantity", "Adet", null),
            ("Status", "Durum", null));
        stockGroup.Controls.Add(stockGrid);

        var movementGroup = new GroupControl
        {
            Text = "Hareket Geçmişi",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (movementGrid, movementView) = CreateGrid(showFilterRow: false,
            ("Id", "Hareket No.", null),
            ("StockId", "Stok No.", null),
            ("Type", "İşlem", null),
            ("Quantity", "Adet", null),
            ("Reference", "Referans", null));
        movementGroup.Controls.Add(movementGrid);

        gridsLayout.Controls.Add(stockGroup, 0, 0);
        gridsLayout.Controls.Add(movementGroup, 0, 1);

        var root = new Panel { Dock = DockStyle.Fill };
        root.Controls.Add(gridsLayout);
        root.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        root.Controls.Add(receiveGroup);

        Controls.Add(root);
        root.BringToFront();
        ReloadData();
    }

    public override void ReloadData()
    {
        stockGrid.DataSource = inventory.Items();
        movementGrid.DataSource = inventory.Movements();
        stockView.BestFitColumns();
        movementView.BestFitColumns();
    }

    private void ReceiveBox() => RunAction(() =>
    {
        var raw = scanEdit.Text;
        var gtin = Barcode.TryExtractGtin(raw);
        if (gtin is not null && !catalog.Products().Any(p => p.Gtin == gtin))
        {
            if (!PromptQuickAddProduct(gtin))
                throw new RuleException($"Önce {gtin} için ürün kartı oluşturulmalı.");
        }

        inventory.ReceiveBox(raw, string.IsNullOrWhiteSpace(referenceEdit.Text)
            ? $"GIRIS-{DateTime.Now:HHmm}" : referenceEdit.Text);
        scanEdit.Text = string.Empty;
        scanEdit.Focus();
        if (inventory.LastFulfilledShortages > 0)
        {
            XtraMessageBox.Show(this,
                $"Bu ürün için bekleyen {inventory.LastFulfilledShortages} adet Yok-İlaç hasta talebi otomatik olarak 'Karşılandı' durumuna güncellendi!",
                "Yok İlaç Talep Radarı Bildirimi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }, "Kutu stoka eklendi.");

    private bool PromptQuickAddProduct(string gtin)
    {
        using var dialog = new XtraForm
        {
            Text = "Katalogda Olmayan İlaç — Hızlı Ekle",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            Size = new Size(420, 290)
        };
        var nameEdit = new TextEdit { Dock = DockStyle.Top };
        nameEdit.Properties.NullValuePrompt = "Örn: Ağrı Kesici 500 mg";
        var formEdit = new TextEdit { Text = "Kutu", Dock = DockStyle.Top };
        var priceEdit = new SpinEdit { EditValue = 100m, Dock = DockStyle.Top };
        priceEdit.Properties.MinValue = 0m;
        priceEdit.Properties.DisplayFormat.FormatString = "N2";
        var minEdit = new SpinEdit { EditValue = 5, Dock = DockStyle.Top };
        minEdit.Properties.IsFloatValue = false;
        minEdit.Properties.MinValue = 0;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 9 };
        layout.Controls.Add(new LabelControl { Text = $"GTIN: {gtin} (katalogda bulunamadı — bilgileri girip ekle)", AutoSizeMode = LabelAutoSizeMode.Vertical });
        layout.Controls.Add(new LabelControl { Text = "Ürün adı" });
        layout.Controls.Add(nameEdit);
        layout.Controls.Add(new LabelControl { Text = "Form / Kategori" });
        layout.Controls.Add(formEdit);
        layout.Controls.Add(new LabelControl { Text = "Satış fiyatı (TL)" });
        layout.Controls.Add(priceEdit);
        layout.Controls.Add(new LabelControl { Text = "Asgari stok" });
        layout.Controls.Add(minEdit);

        var okBtn = new SimpleButton { Text = "Kataloğa Ekle ve Devam Et", Dock = DockStyle.Bottom, Height = 36, DialogResult = DialogResult.OK };
        dialog.AcceptButton = okBtn;
        dialog.Controls.Add(layout);
        dialog.Controls.Add(okBtn);

        if (dialog.ShowDialog(this) != DialogResult.OK)
            return false;

        catalog.Save(gtin, nameEdit.Text, formEdit.Text, Convert.ToInt32(minEdit.EditValue), Convert.ToDecimal(priceEdit.EditValue), true);
        return true;
    }

    private void OpenCameraScanner() => RunAction(() =>
    {
        cameraBridge ??= new CameraScanBridge(code =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(() =>
            {
                scanEdit.Text = code;
                var form = FindForm();
                if (form is not null)
                {
                    if (form.WindowState == FormWindowState.Minimized)
                        form.WindowState = FormWindowState.Normal;
                    form.Activate();
                }
                ShowStatus("Kameradan karekod alındı — otomatik kaydediliyor…", isError: false);
                ReceiveBox();
            });
        });
        cameraBridge.OpenInBrowser();
    }, "Canlı kamera penceresi tarayıcıda açıldı. İlaç kutusunun karekodunu gösterin.");

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            cameraBridge?.Dispose();
            cameraBridge = null;
        }
        base.Dispose(disposing);
    }
}
