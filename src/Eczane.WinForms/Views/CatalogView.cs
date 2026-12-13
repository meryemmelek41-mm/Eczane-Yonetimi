using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class CatalogView : ModuleViewBase
{
    private readonly Catalog catalog;
    private readonly TextEdit gtinEdit = new();
    private readonly TextEdit nameEdit = new();
    private readonly TextEdit formEdit = new();
    private readonly SpinEdit minimumEdit = new();
    private readonly SpinEdit priceEdit = new();
    private readonly CheckEdit serialisedCheck = new() { Text = "Kutu bazında takip", Checked = true };
    private readonly GridControl productsGrid;
    private readonly GridView productsView;

    public CatalogView(Catalog catalog)
    {
        this.catalog = catalog;

        gtinEdit.Properties.NullValuePrompt = "8690000000005";
        minimumEdit.Properties.IsFloatValue = false;
        minimumEdit.Properties.MinValue = 0;
        minimumEdit.Properties.MaxValue = 100_000;
        priceEdit.Properties.MinValue = 0;
        priceEdit.Properties.MaxValue = 100_000_000;
        priceEdit.Properties.Mask.EditMask = "n2";
        priceEdit.Properties.Mask.UseMaskAsDisplayFormat = true;

        var formGroup = new GroupControl
        {
            Text = "Ürün Kartı (Ekle / Güncelle / Sil)",
            Dock = DockStyle.Top,
            Height = 165,
            Padding = new Padding(10)
        };

        var fieldsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 72,
            AutoSize = false,
            WrapContents = true
        };
        fieldsFlow.Controls.Add(CreateLabeledField("GTIN", gtinEdit, 175));
        fieldsFlow.Controls.Add(CreateLabeledField("Ürün adı", nameEdit, 210));
        fieldsFlow.Controls.Add(CreateLabeledField("Form veya kategori", formEdit, 180));
        fieldsFlow.Controls.Add(CreateLabeledField("Asgari stok", minimumEdit, 120));
        fieldsFlow.Controls.Add(CreateLabeledField("Yerel fiyat (TL)", priceEdit, 140));

        serialisedCheck.Width = 160;
        serialisedCheck.Margin = new Padding(4, 22, 12, 4);
        fieldsFlow.Controls.Add(serialisedCheck);

        var actionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42
        };
        actionsFlow.Controls.Add(CreateButton("Ürün kartını kaydet", (_, _) => SaveProduct()));
        actionsFlow.Controls.Add(CreateButton("Seçili ürünü sil", (_, _) => DeleteProduct(), isDanger: true));
        actionsFlow.Controls.Add(CreateButton("Formu temizle", (_, _) => ClearForm()));

        formGroup.Controls.Add(actionsFlow);
        formGroup.Controls.Add(fieldsFlow);

        var gridGroup = new GroupControl
        {
            Text = "Kayıtlı Ürünler (Düzenlemek veya silmek için satıra tıklayın)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };

        (productsGrid, productsView) = CreateGrid(showFilterRow: true,
            ("Gtin", "GTIN", null),
            ("Name", "Ürün", null),
            ("Form", "Form / Kategori", null),
            ("Minimum", "Asgari Stok", null),
            ("Price", "Fiyat (TL)", "n2"),
            ("Serialised", "Kutu Takibi", null));

        productsView.FocusedRowObjectChanged += OnFocusedProductChanged;
        productsView.RowClick += (_, e) => SelectRow(e.RowHandle);
        gridGroup.Controls.Add(productsGrid);

        var root = new Panel { Dock = DockStyle.Fill };
        root.Controls.Add(gridGroup);
        root.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
        root.Controls.Add(formGroup);

        Controls.Add(root);
        root.BringToFront();
        ReloadData();
    }

    public override void ReloadData()
    {
        productsGrid.DataSource = catalog.Products();
        productsView.BestFitColumns();
    }

    private void SaveProduct() => RunAction(() =>
    {
        catalog.Save(gtinEdit.Text, nameEdit.Text, formEdit.Text,
            Convert.ToInt32(minimumEdit.Value), priceEdit.Value, serialisedCheck.Checked);
    }, "Ürün kartı kaydedildi.");

    private void DeleteProduct() => RunAction(() =>
    {
        catalog.Delete(gtinEdit.Text);
        ClearForm();
    }, "Ürün kartı silindi.");

    private void ClearForm()
    {
        gtinEdit.Text = string.Empty;
        nameEdit.Text = string.Empty;
        formEdit.Text = string.Empty;
        minimumEdit.Value = 0;
        priceEdit.Value = 0;
        serialisedCheck.Checked = true;
    }

    private void OnFocusedProductChanged(object sender, FocusedRowObjectChangedEventArgs e)
    {
        if (e.Row is Product product)
            ApplyProduct(product);
    }

    private void SelectRow(int rowHandle)
    {
        if (productsView.GetRow(rowHandle) is Product product)
            ApplyProduct(product);
    }

    private void ApplyProduct(Product product)
    {
        gtinEdit.Text = product.Gtin;
        nameEdit.Text = product.Name;
        formEdit.Text = product.Form;
        minimumEdit.Value = product.Minimum;
        priceEdit.Value = product.Price;
        serialisedCheck.Checked = product.Serialised;
    }
}
