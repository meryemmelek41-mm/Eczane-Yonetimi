using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class FinanceView : ModuleViewBase
{
    private readonly Finance finance;
    private readonly Database database;
    private readonly DateEdit dateEdit = new();
    private readonly LabelControl summaryMetricsLabel = new();

    private readonly TextEdit expenseRefEdit = new();
    private readonly TextEdit categoryEdit = new();
    private readonly SpinEdit amountEdit = new();

    private readonly TextEdit countRefEdit = new();
    private readonly SpinEdit openingEdit = new();
    private readonly SpinEdit countedEdit = new();

    private readonly GridControl expensesGrid;
    private readonly GridView expensesView;
    private readonly GridControl countsGrid;
    private readonly GridView countsView;

    public FinanceView(Finance finance, Database database)
    {
        this.finance = finance;
        this.database = database;

        dateEdit.DateTime = database.Today.ToDateTime(TimeOnly.MinValue);
        dateEdit.Properties.Mask.EditMask = "dd.MM.yyyy";
        dateEdit.Properties.Mask.UseMaskAsDisplayFormat = true;

        expenseRefEdit.Properties.NullValuePrompt = "GIDER-01";
        categoryEdit.Properties.NullValuePrompt = "Kargo / sarf gideri";
        countRefEdit.Properties.NullValuePrompt = "KASA-01";

        ConfigureMoneySpin(amountEdit);
        ConfigureMoneySpin(openingEdit);
        ConfigureMoneySpin(countedEdit);

        // Üst Gün Özeti Bandı
        var summaryGroup = new GroupControl
        {
            Text = "Seçili İşlem Günü Ödeme ve Kasa Özeti",
            Dock = DockStyle.Top,
            Height = 105,
            Padding = new Padding(10)
        };
        var dateFlow = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 310 };
        dateFlow.Controls.Add(CreateLabeledField("İşlem günü", dateEdit, 145));
        var loadBtn = CreateButton("Günü getir", (_, _) => ReloadData());
        loadBtn.Margin = new Padding(0, 20, 8, 4);
        dateFlow.Controls.Add(loadBtn);

        summaryMetricsLabel.Dock = DockStyle.Fill;
        summaryMetricsLabel.AutoSizeMode = LabelAutoSizeMode.None;
        summaryMetricsLabel.Appearance.Font = new Font("Segoe UI", 9.75F, FontStyle.Bold);
        summaryMetricsLabel.Appearance.ForeColor = Color.FromArgb(21, 47, 41);
        summaryMetricsLabel.Appearance.Options.UseFont = true;
        summaryMetricsLabel.Appearance.Options.UseForeColor = true;

        summaryGroup.Controls.Add(summaryMetricsLabel);
        summaryGroup.Controls.Add(dateFlow);
        summaryMetricsLabel.BringToFront();

        // Orta Formlar (Nakit Gider & Kasa Sayımı)
        var formsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 175,
            ColumnCount = 2,
            RowCount = 1
        };
        formsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        formsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

        var expenseFormGroup = new GroupControl
        {
            Text = "Bugünün Nakit Gideri (Kaydet / Kasa Kapanışı Öncesi Sil)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var expFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        expFields.Controls.Add(CreateLabeledField("Gider referansı", expenseRefEdit, 130));
        expFields.Controls.Add(CreateLabeledField("Gider türü", categoryEdit, 180));
        expFields.Controls.Add(CreateLabeledField("Tutar (TL)", amountEdit, 125));
        var expButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
        expButtons.Controls.Add(CreateButton("Gideri kaydet", (_, _) => SaveExpense()));
        expButtons.Controls.Add(CreateButton("Gideri sil", (_, _) => DeleteExpense(), isDanger: true));
        expenseFormGroup.Controls.Add(expButtons);
        expenseFormGroup.Controls.Add(expFields);

        var countFormGroup = new GroupControl
        {
            Text = "Gün Sonu Kasa Sayımı ve Mutabakat",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var cntFields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        cntFields.Controls.Add(CreateLabeledField("Sayım referansı", countRefEdit, 130));
        cntFields.Controls.Add(CreateLabeledField("Açılış nakdi (TL)", openingEdit, 140));
        cntFields.Controls.Add(CreateLabeledField("Sayılan nakit (TL)", countedEdit, 140));
        var cntButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
        cntButtons.Controls.Add(CreateButton("Sayım sonucunu kaydet", (_, _) => SaveCashCount()));
        countFormGroup.Controls.Add(cntButtons);
        countFormGroup.Controls.Add(cntFields);

        formsLayout.Controls.Add(expenseFormGroup, 0, 0);
        formsLayout.Controls.Add(countFormGroup, 1, 0);

        // Alt Tablolar
        var gridsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        gridsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));

        var expGridGroup = new GroupControl
        {
            Text = "Seçili Günün Nakit Giderleri",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (expensesGrid, expensesView) = CreateGrid(showFilterRow: false,
            ("Reference", "Referans", null),
            ("Category", "Gider Türü", null),
            ("Amount", "Tutar (TL)", "n2"),
            ("Day", "Tarih", "dd.MM.yyyy"));
        expensesView.RowClick += (_, e) =>
        {
            if (expensesView.GetRow(e.RowHandle) is Expense exp)
            {
                expenseRefEdit.Text = exp.Reference;
                categoryEdit.Text = exp.Category;
                amountEdit.Value = exp.Amount;
            }
        };
        expGridGroup.Controls.Add(expensesGrid);

        var cntGridGroup = new GroupControl
        {
            Text = "Kasa Sayım ve Mutabakat Kayıtları",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        (countsGrid, countsView) = CreateGrid(showFilterRow: false,
            ("Reference", "Referans", null),
            ("Opening", "Açılış (TL)", "n2"),
            ("Expected", "Beklenen (TL)", "n2"),
            ("Counted", "Sayılan (TL)", "n2"),
            ("Difference", "Fark (TL)", "n2"),
            ("Status", "Mutabakat Durumu", null));
        cntGridGroup.Controls.Add(countsGrid);

        gridsLayout.Controls.Add(expGridGroup, 0, 0);
        gridsLayout.Controls.Add(cntGridGroup, 1, 0);

        var root = new Panel { Dock = DockStyle.Fill };
        root.Controls.Add(gridsLayout);
        root.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
        root.Controls.Add(formsLayout);
        root.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
        root.Controls.Add(summaryGroup);

        Controls.Add(root);
        root.BringToFront();
        ReloadData();
    }

    private DateOnly SelectedDay => DateOnly.FromDateTime(dateEdit.DateTime.Date);

    public override void ReloadData()
    {
        var day = SelectedDay;
        var s = finance.Summary(day);
        summaryMetricsLabel.Text =
            $"Nakit Satış: {s.CashSales:N2} TL   |   Kart Satış: {s.CardSales:N2} TL   |   " +
            $"Nakit İade: {s.CashReturns:N2} TL   |   Kart İade: {s.CardReturns:N2} TL\r\n" +
            $"Nakit Gider: {s.CashExpenses:N2} TL   |   Net Nakit Akışı: {s.NetCash:N2} TL   |   " +
            $"Toplam Net Ciro: {s.TotalNetRevenue:N2} TL";

        expensesGrid.DataSource = finance.Expenses(day);
        countsGrid.DataSource = finance.Counts(day);
        expensesView.BestFitColumns();
        countsView.BestFitColumns();
    }

    private void SaveExpense() => RunAction(() =>
    {
        finance.RecordExpense(expenseRefEdit.Text, categoryEdit.Text, amountEdit.Value);
        dateEdit.DateTime = database.Today.ToDateTime(TimeOnly.MinValue);
        expenseRefEdit.Text = string.Empty;
    }, "Nakit gider kaydedildi.");

    private void DeleteExpense() => RunAction(() =>
    {
        finance.Delete(expenseRefEdit.Text);
        expenseRefEdit.Text = string.Empty;
    }, "Kasa kapanışı öncesi gider kaydı silindi.");

    private void SaveCashCount() => RunAction(() =>
    {
        finance.Reconcile(countRefEdit.Text, SelectedDay, openingEdit.Value, countedEdit.Value);
        countRefEdit.Text = string.Empty;
    }, "Gün sonu kasa sayımı ve mutabakat farkı kaydedildi.");

    private static void ConfigureMoneySpin(SpinEdit spin)
    {
        spin.Properties.MinValue = 0m;
        spin.Properties.MaxValue = 100_000_000m;
        spin.Properties.Mask.EditMask = "n2";
        spin.Properties.Mask.UseMaskAsDisplayFormat = true;
    }
}
