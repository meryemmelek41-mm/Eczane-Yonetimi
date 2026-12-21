using System.Drawing;
using System.Windows.Forms;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public abstract class ModuleViewBase : XtraUserControl
{
    private readonly LabelControl statusLabel;

    public event Action? DataChanged;

    protected ModuleViewBase()
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(12);

        statusLabel = new LabelControl
        {
            Dock = DockStyle.Bottom,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 30,
            Padding = new Padding(8, 4, 8, 4),
            Text = "Hazır."
        };
        statusLabel.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        statusLabel.Appearance.ForeColor = Color.FromArgb(21, 90, 72);
        statusLabel.Appearance.Options.UseFont = true;
        statusLabel.Appearance.Options.UseForeColor = true;
        Controls.Add(statusLabel);
    }

    public static Func<IDisposable>? AuditScopeFactory { get; set; }

    public abstract void ReloadData();

    protected void RunAction(Action action, string successMessage)
    {
        try
        {
            using var auditScope = AuditScopeFactory?.Invoke();
            action();
            ReloadData();
            DataChanged?.Invoke();
            ShowStatus(successMessage, isError: false);
        }
        catch (RuleException error)
        {
            ShowStatus(error.Message, isError: true);
            XtraMessageBox.Show(this, error.Message, "İş Kuralı Uyarısı",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    protected void ShowStatus(string text, bool isError)
    {
        statusLabel.Text = text;
        statusLabel.Appearance.ForeColor = isError
            ? Color.FromArgb(176, 36, 33)
            : Color.FromArgb(21, 90, 72);
    }

    protected static Panel CreateLabeledField(string caption, Control editor, int width = 200)
    {
        var panel = new Panel
        {
            Width = width,
            Height = 54,
            Margin = new Padding(0, 0, 12, 8)
        };
        var label = new LabelControl
        {
            Text = caption,
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 20
        };
        label.Appearance.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
        label.Appearance.Options.UseFont = true;

        editor.Dock = DockStyle.Top;
        panel.Controls.Add(editor);
        panel.Controls.Add(label);
        return panel;
    }

    protected static SimpleButton CreateButton(string text, EventHandler onClick, bool isDanger = false)
    {
        var button = new SimpleButton
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(135, 32),
            Margin = new Padding(0, 4, 10, 4)
        };
        if (isDanger)
        {
            button.Appearance.ForeColor = Color.FromArgb(165, 28, 28);
            button.Appearance.Options.UseForeColor = true;
        }
        button.Click += onClick;
        return button;
    }

    protected static (GridControl Grid, GridView View) CreateGrid(bool showFilterRow,
        params (string Field, string Caption, string? Format)[] columns)
    {
        var grid = new GridControl { Dock = DockStyle.Fill };
        var view = new GridView(grid);
        grid.MainView = view;
        grid.ViewCollection.Add(view);

        view.OptionsBehavior.Editable = false;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ShowAutoFilterRow = showFilterRow;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;

        for (var i = 0; i < columns.Length; i++)
        {
            var (field, caption, format) = columns[i];
            var column = new GridColumn
            {
                FieldName = field,
                Caption = caption,
                Visible = true,
                VisibleIndex = i
            };
            if (!string.IsNullOrEmpty(format))
            {
                column.DisplayFormat.FormatType = format.Contains('y')
                    ? FormatType.DateTime
                    : FormatType.Numeric;
                column.DisplayFormat.FormatString = format;
            }
            view.Columns.Add(column);
        }

        return (grid, view);
    }
}
