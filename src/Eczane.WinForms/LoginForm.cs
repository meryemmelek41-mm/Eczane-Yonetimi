using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using Eczane.Core;

namespace Eczane.WinForms;

public sealed class LoginForm : XtraForm
{
    private readonly IAuthProvider authProvider;
    private readonly TextEdit userEdit = new();
    private readonly TextEdit passwordEdit = new();
    private readonly LabelControl errorLabel = new();

    public UserSession? AuthenticatedSession { get; private set; }

    public LoginForm(IAuthProvider authProvider)
    {
        this.authProvider = authProvider;

        Text = "Oturum Aç — Eczane Yönetimi";
        Icon = MainForm.LoadAppIcon();
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(470, authProvider.IsDemoMode ? 395 : 300);

        passwordEdit.Properties.UseSystemPasswordChar = true;

        var root = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22, 18, 22, 18)
        };

        var title = new LabelControl
        {
            Text = "Eczane Yönetimi Oturum Girişi",
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 32
        };
        title.Appearance.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
        title.Appearance.ForeColor = Color.FromArgb(16, 46, 38);
        title.Appearance.Options.UseFont = true;
        title.Appearance.Options.UseForeColor = true;

        var fieldsPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 128,
            ColumnCount = 1,
            RowCount = 4
        };

        var userLabel = new LabelControl { Text = "Kullanıcı adı (eczaci / personel)", Dock = DockStyle.Fill };
        userLabel.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        userLabel.Appearance.Options.UseFont = true;
        userEdit.Dock = DockStyle.Top;

        var passLabel = new LabelControl { Text = "Parola", Dock = DockStyle.Fill };
        passLabel.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        passLabel.Appearance.Options.UseFont = true;
        passwordEdit.Dock = DockStyle.Top;

        fieldsPanel.Controls.Add(userLabel, 0, 0);
        fieldsPanel.Controls.Add(userEdit, 0, 1);
        fieldsPanel.Controls.Add(passLabel, 0, 2);
        fieldsPanel.Controls.Add(passwordEdit, 0, 3);

        var loginButton = new SimpleButton
        {
            Text = "Oturum Aç",
            Dock = DockStyle.Top,
            Height = 36
        };
        loginButton.Appearance.Font = new Font("Segoe UI", 9.75F, FontStyle.Bold);
        loginButton.Appearance.Options.UseFont = true;
        loginButton.Click += (_, _) => AttemptLogin();
        AcceptButton = loginButton;

        errorLabel.Dock = DockStyle.Top;
        errorLabel.AutoSizeMode = LabelAutoSizeMode.None;
        errorLabel.Height = 26;
        errorLabel.Appearance.ForeColor = Color.FromArgb(176, 36, 33);
        errorLabel.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        errorLabel.Appearance.Options.UseForeColor = true;
        errorLabel.Appearance.Options.UseFont = true;

        if (authProvider.IsDemoMode)
        {
            var demoGroup = new GroupControl
            {
                Text = "Yerel Demo Oturumu (Her açılışta rastgele parola üretilir)",
                Dock = DockStyle.Bottom,
                Height = 96,
                Padding = new Padding(8)
            };
            var demoButtons = new FlowLayoutPanel { Dock = DockStyle.Fill };
            var fillAdmin = new SimpleButton
            {
                Text = "Demo Eczacı Doldur (Tam Yetki)",
                AutoSize = true,
                MinimumSize = new Size(190, 32)
            };
            fillAdmin.Click += (_, _) =>
            {
                userEdit.Text = "eczaci";
                passwordEdit.Text = authProvider.DemoAdminPassword ?? string.Empty;
            };

            var fillStaff = new SimpleButton
            {
                Text = "Demo Personel Doldur (Kısıtlı)",
                AutoSize = true,
                MinimumSize = new Size(190, 32)
            };
            fillStaff.Click += (_, _) =>
            {
                userEdit.Text = "personel";
                passwordEdit.Text = authProvider.DemoStaffPassword ?? string.Empty;
            };

            demoButtons.Controls.Add(fillAdmin);
            demoButtons.Controls.Add(fillStaff);
            demoGroup.Controls.Add(demoButtons);
            root.Controls.Add(demoGroup);
        }

        root.Controls.Add(errorLabel);
        root.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
        root.Controls.Add(loginButton);
        root.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        root.Controls.Add(fieldsPanel);
        root.Controls.Add(title);

        Controls.Add(root);
    }

    private void AttemptLogin()
    {
        try
        {
            AuthenticatedSession = authProvider.Authenticate(userEdit.Text, passwordEdit.Text);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (RuleException error)
        {
            errorLabel.Text = error.Message;
        }
    }
}
