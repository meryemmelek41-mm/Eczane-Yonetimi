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
    private readonly TextEdit scanEdit = new();
    private readonly TextEdit referenceEdit = new();
    private readonly GridControl stockGrid;
    private readonly GridView stockView;
    private readonly GridControl movementGrid;
    private readonly GridView movementView;

    public StockView(Inventory inventory)
    {
        this.inventory = inventory;

        scanEdit.Properties.NullValuePrompt = "(01)08690000000005(21)DEMO01(17)301231(10)PARTIA";
        referenceEdit.Properties.NullValuePrompt = "GIRIS-01";

        var receiveGroup = new GroupControl
        {
            Text = "Kutu Kabulü (GS1 DataMatrix Karekod)",
            Dock = DockStyle.Top,
            Height = 145,
            Padding = new Padding(10)
        };

        var fieldsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 62
        };
        fieldsFlow.Controls.Add(CreateLabeledField("GS1 karekodu", scanEdit, 430));
        fieldsFlow.Controls.Add(CreateLabeledField("Giriş referansı", referenceEdit, 200));

        var actionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 40
        };
        actionsFlow.Controls.Add(CreateButton("Kutuyu kaydet", (_, _) => ReceiveBox()));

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
        inventory.ReceiveBox(scanEdit.Text, referenceEdit.Text);
        scanEdit.Text = string.Empty;
        if (inventory.LastFulfilledShortages > 0)
        {
            XtraMessageBox.Show(this,
                $"Bu ürün için bekleyen {inventory.LastFulfilledShortages} adet Yok-İlaç hasta talebi otomatik olarak 'Karşılandı' durumuna güncellendi!",
                "Yok İlaç Talep Radarı Bildirimi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }, "Kutu stoka eklendi.");
}
