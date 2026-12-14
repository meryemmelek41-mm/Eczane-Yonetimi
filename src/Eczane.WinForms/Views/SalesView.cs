using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class SalesView : ModuleViewBase
{
    private sealed record CartDisplayRow(long StockId, string ProductName, string? SerialOrLot, int Quantity);

    private readonly Sales sales;
    private readonly Inventory inventory;
    private readonly LookUpEdit stockLookUp = new();
    private readonly SpinEdit qtyEdit = new();
    private readonly TextEdit saleRefEdit = new();
    private readonly ComboBoxEdit paymentCombo = new();

    private readonly SpinEdit returnSaleIdEdit = new();
    private readonly TextEdit returnRefEdit = new();

    private readonly TextEdit shortageRefEdit = new();
    private readonly TextEdit shortageGtinEdit = new();
    private readonly SpinEdit shortageQtyEdit = new();
    private readonly TextEdit shortageNoteEdit = new();

    private readonly List<SaleRequest> cart = [];
    private readonly GroupControl shortageGridGroup;
    private readonly GridControl cartGrid;
    private readonly GridView cartView;
    private readonly GridControl salesGrid;
    private readonly GridView salesView;
    private readonly GridControl shortageGrid;
    private readonly GridView shortageView;

    public SalesView(Sales sales, Inventory inventory)
    {
        this.sales = sales;
        this.inventory = inventory;

        stockLookUp.Properties.DisplayMember = "Name";
        stockLookUp.Properties.ValueMember = "Id";
        stockLookUp.Properties.NullText = "Raftaki stoktan seçin";
        stockLookUp.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        stockLookUp.Properties.Columns.Add(new LookUpColumnInfo("Id", "Stok No.", 60));
        stockLookUp.Properties.Columns.Add(new LookUpColumnInfo("Name", "Ürün", 150));
        stockLookUp.Properties.Columns.Add(new LookUpColumnInfo("Serial", "Seri", 90));
        stockLookUp.Properties.Columns.Add(new LookUpColumnInfo("Quantity", "Raf Adedi", 70));

        qtyEdit.Properties.IsFloatValue = false;
        qtyEdit.Properties.MinValue = 1;
        qtyEdit.Properties.MaxValue = 10_000;
        qtyEdit.Value = 1;

        saleRefEdit.Properties.NullValuePrompt = "SAT-01";
        paymentCombo.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        paymentCombo.Properties.Items.AddRange(["Nakit", "Kart"]);
        paymentCombo.SelectedIndex = 0;

        returnSaleIdEdit.Properties.IsFloatValue = false;
        returnSaleIdEdit.Properties.MinValue = 1;
        returnSaleIdEdit.Value = 1;
        returnRefEdit.Properties.NullValuePrompt = "IADE-01";

        shortageRefEdit.Properties.NullValuePrompt = "TALEP-01";
        shortageGtinEdit.Properties.NullValuePrompt = "8690000000005";
        shortageQtyEdit.Properties.IsFloatValue = false;
        shortageQtyEdit.Properties.MinValue = 1;
        shortageQtyEdit.Properties.MaxValue = 1_000;
        shortageQtyEdit.Value = 1;
        shortageNoteEdit.Properties.NullValuePrompt = "Stokta yok / depodan bekleniyor";

        var topForms = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 205,
            ColumnCount = 3,
            RowCount = 1
        };
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43F));
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22F));
        topForms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));

        // 1. Sepet ve Satış
        var cartFormGroup = new GroupControl
        {
            Text = "Sepet Oluşturma ve Satış Tamamlama",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var cartFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        cartFields.Controls.Add(CreateLabeledField("Raftaki stok", stockLookUp, 210));
        cartFields.Controls.Add(CreateLabeledField("Adet", qtyEdit, 75));
        cartFields.Controls.Add(CreateLabeledField("Satış referansı", saleRefEdit, 115));
        cartFields.Controls.Add(CreateLabeledField("Ödeme türü", paymentCombo, 100));
        var cartButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
        cartButtons.Controls.Add(CreateButton("Sepete ekle", (_, _) => AddToCart()));
        cartButtons.Controls.Add(CreateButton("Temizle", (_, _) => ClearCart()));
        cartButtons.Controls.Add(CreateButton("Satışı tamamla", (_, _) => CompleteCheckout()));
        cartFormGroup.Controls.Add(cartButtons);
        cartFormGroup.Controls.Add(cartFields);

        // 2. Tam Satış İadesi
        var returnGroup = new GroupControl
        {
            Text = "Tam İade (Karantinaya Alır)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var returnFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        returnFields.Controls.Add(CreateLabeledField("Satış no.", returnSaleIdEdit, 90));
        returnFields.Controls.Add(CreateLabeledField("İade referansı", returnRefEdit, 130));
        var returnButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
        returnButtons.Controls.Add(CreateButton("İadeyi kaydet", (_, _) => ProcessReturn(), isDanger: true));
        returnGroup.Controls.Add(returnButtons);
        returnGroup.Controls.Add(returnFields);

        // 3. Yok İlaç Talep Radarı
        var shortageFormGroup = new GroupControl
        {
            Text = "Yok İlaç (Bulunamayan Ürün) Talep Radarı",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var shFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        shFields.Controls.Add(CreateLabeledField("Talep kodu", shortageRefEdit, 105));
        shFields.Controls.Add(CreateLabeledField("Ürün GTIN", shortageGtinEdit, 145));
        shFields.Controls.Add(CreateLabeledField("Adet", shortageQtyEdit, 70));
        shFields.Controls.Add(CreateLabeledField("Not / neden", shortageNoteEdit, 220));
        var shButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
        shButtons.Controls.Add(CreateButton("Talebi kaydet", (_, _) => SaveShortage()));
        shButtons.Controls.Add(CreateButton("Talebi sil", (_, _) => DeleteShortage(), isDanger: true));
        shortageFormGroup.Controls.Add(shButtons);
        shortageFormGroup.Controls.Add(shFields);

        topForms.Controls.Add(cartFormGroup, 0, 0);
        topForms.Controls.Add(returnGroup, 1, 0);
        topForms.Controls.Add(shortageFormGroup, 2, 0);

        // Alt Tablolar
        var gridsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2
        };
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
        gridsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
        gridsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));

        var cartGridGroup = new GroupControl
        {
            Text = "Güncel Sepet Satırları",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (cartGrid, cartView) = CreateGrid(showFilterRow: false,
            ("StockId", "Stok No.", null),
            ("ProductName", "Ürün", null),
            ("SerialOrLot", "Seri / Parti", null),
            ("Quantity", "Adet", null));
        cartGridGroup.Controls.Add(cartGrid);

        var salesGridGroup = new GroupControl
        {
            Text = "Satış Geçmişi (İade için satıra tıklayabilirsiniz)",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (salesGrid, salesView) = CreateGrid(showFilterRow: true,
            ("Id", "Satış No.", null),
            ("Reference", "Referans", null),
            ("Day", "Tarih", "dd.MM.yyyy"),
            ("Payment", "Ödeme", null),
            ("Total", "Toplam (TL)", "n2"),
            ("State", "Durum", null));
        salesView.RowClick += (_, e) =>
        {
            if (salesView.GetRow(e.RowHandle) is Sale s)
                returnSaleIdEdit.Value = s.Id;
        };
        salesGridGroup.Controls.Add(salesGrid);

        shortageGridGroup = new GroupControl
        {
            Text = "Yok İlaç (Bulunamayan Ürün) Talep Listesi",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (shortageGrid, shortageView) = CreateGrid(showFilterRow: true,
            ("Reference", "Talep Kodu", null),
            ("ProductName", "Ürün", null),
            ("Gtin", "GTIN", null),
            ("Quantity", "Adet", null),
            ("EstimatedAmount", "Tahmini Tutar (TL)", "n2"),
            ("Note", "Not", null),
            ("Status", "Durum", null));
        shortageView.RowClick += (_, e) =>
        {
            if (shortageView.GetRow(e.RowHandle) is ShortageDemand sh)
            {
                shortageRefEdit.Text = sh.Reference;
                shortageGtinEdit.Text = sh.Gtin;
                shortageQtyEdit.Value = sh.Quantity;
                shortageNoteEdit.Text = sh.Note;
            }
        };
        shortageGridGroup.Controls.Add(shortageGrid);

        gridsLayout.Controls.Add(cartGridGroup, 0, 0);
        gridsLayout.Controls.Add(salesGridGroup, 1, 0);
        gridsLayout.Controls.Add(shortageGridGroup, 0, 1);
        gridsLayout.SetColumnSpan(shortageGridGroup, 2);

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
        var allStock = inventory.Items();
        var saleable = allStock.Where(item => item.Status == "Raf" && item.Quantity > 0).ToList();
        stockLookUp.Properties.DataSource = saleable;

        var stockMap = allStock.ToDictionary(item => item.Id);
        cartGrid.DataSource = cart.Select(line =>
        {
            stockMap.TryGetValue(line.StockId, out var found);
            return new CartDisplayRow(line.StockId, found?.Name ?? $"Stok #{line.StockId}",
                found?.Serial ?? found?.Lot, line.Quantity);
        }).ToList();

        salesGrid.DataSource = sales.History();
        shortageGrid.DataSource = sales.Shortages();
        shortageGridGroup.Text =
            $"Yok İlaç (Bulunamayan Ürün) Talep Radarı  —  Bekleyen Talep Tutarı: {sales.PendingShortageTotal():N2} TL";

        cartView.BestFitColumns();
        salesView.BestFitColumns();
        shortageView.BestFitColumns();
    }

    private void AddToCart() => RunAction(() =>
    {
        if (stockLookUp.EditValue is not long selectedId)
            throw new RuleException("Önce raftaki stok listesinden bir ürün seçin.");
        if (cart.Any(line => line.StockId == selectedId))
            throw new RuleException("Bu stok kaydı zaten sepette bulunuyor.");
        cart.Add(new SaleRequest(selectedId, Convert.ToInt32(qtyEdit.Value)));
    }, "Ürün sepete eklendi.");

    private void ClearCart() => RunAction(() => cart.Clear(), "Sepet temizlendi.");

    private void CompleteCheckout() => RunAction(() =>
    {
        sales.Checkout(saleRefEdit.Text, paymentCombo.Text, cart);
        cart.Clear();
        saleRefEdit.Text = string.Empty;
    }, "Satış tamamlandı ve stoktan atomik olarak düşüldü.");

    private void ProcessReturn() => RunAction(() =>
    {
        sales.Return(Convert.ToInt64(returnSaleIdEdit.Value), returnRefEdit.Text);
        returnRefEdit.Text = string.Empty;
    }, "Tam satış iadesi alındı ve ürünler incelenmek üzere karantinaya geçirildi.");

    private void SaveShortage() => RunAction(() =>
    {
        sales.LogShortage(shortageRefEdit.Text, shortageGtinEdit.Text,
            Convert.ToInt32(shortageQtyEdit.Value), shortageNoteEdit.Text);
        shortageRefEdit.Text = string.Empty;
    }, "Yok ilaç talebi kaydedildi. Mal kabulünde ürün geldiğinde otomatik bildirim verilecek.");

    private void DeleteShortage() => RunAction(() =>
    {
        sales.Delete(shortageRefEdit.Text);
        shortageRefEdit.Text = string.Empty;
    }, "Yok ilaç talep kaydı silindi.");
}
