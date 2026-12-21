using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Eczane.Core;

namespace Eczane.WinForms.Views;

public sealed class AiAssistantView : ModuleViewBase
{
    private readonly PharmacyAiService aiService;
    private readonly Prescriptions prescriptions;
    private readonly TextEdit apiKeyEdit = new();
    private readonly LookUpEdit prescriptionLookUp = new();
    private readonly TextEdit questionEdit = new();
    private readonly MemoEdit snapshotMemo = new();
    private readonly MemoEdit answerMemo = new();
    private readonly GroupControl answerGroup;
    private readonly List<SimpleButton> actionButtons = [];

    public AiAssistantView(PharmacyAiService aiService, Prescriptions prescriptions)
    {
        this.aiService = aiService;
        this.prescriptions = prescriptions;

        apiKeyEdit.Properties.UseSystemPasswordChar = true;
        apiKeyEdit.Properties.NullValuePrompt = "İsteğe bağlı GEMINI_API_KEY (Yalnızca oturum belleğinde tutulur)";

        prescriptionLookUp.Properties.DisplayMember = "Reference";
        prescriptionLookUp.Properties.ValueMember = "Reference";
        prescriptionLookUp.Properties.NullText = "Reçete seçin (ör. DEMO-001)";
        prescriptionLookUp.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        prescriptionLookUp.Properties.Columns.Add(new LookUpColumnInfo("Reference", "Reçete", 110));
        prescriptionLookUp.Properties.Columns.Add(new LookUpColumnInfo("Channel", "Kanal", 90));
        prescriptionLookUp.Properties.Columns.Add(new LookUpColumnInfo("State", "Durum", 85));

        questionEdit.Properties.NullValuePrompt = "Örn: Bugün hangi ilaçları acil sipariş geçmeliyim ve miyad riskimiz nedir?";

        snapshotMemo.Dock = DockStyle.Fill;
        snapshotMemo.Properties.ReadOnly = true;
        snapshotMemo.Properties.ScrollBars = ScrollBars.Vertical;
        snapshotMemo.Properties.Appearance.Font = new Font("Consolas", 9.25F);
        snapshotMemo.Properties.Appearance.Options.UseFont = true;

        answerMemo.Dock = DockStyle.Fill;
        answerMemo.Properties.ReadOnly = true;
        answerMemo.Properties.ScrollBars = ScrollBars.Vertical;
        answerMemo.Properties.Appearance.Font = new Font("Segoe UI", 10F);
        answerMemo.Properties.Appearance.Options.UseFont = true;

        // Üst Ayar ve Soru Paneli
        var topGroup = new GroupControl
        {
            Text = "Yapay Zeka Eczane Karar ve Hasta Bilgilendirme Asistanı (Google Gemini · HttpClient & IAiAssistant)",
            Dock = DockStyle.Top,
            Height = 195,
            Padding = new Padding(10)
        };

        var fieldsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = true
        };
        fieldsFlow.Controls.Add(CreateLabeledField("GEMINI_API_KEY (Oturum)", apiKeyEdit, 290));
        var applyKeyBtn = CreateButton("Anahtarı uygula", (_, _) => ApplyApiKey());
        applyKeyBtn.Margin = new Padding(0, 20, 14, 4);
        fieldsFlow.Controls.Add(applyKeyBtn);
        fieldsFlow.Controls.Add(CreateLabeledField("Reçete (Hasta kartı için)", prescriptionLookUp, 210));
        fieldsFlow.Controls.Add(CreateLabeledField("Doğal dille eczane sorusu", questionEdit, 460));

        var buttonsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42
        };
        var planBtn = CreateButton("Günlük aksiyon planı üret", async (_, _) => await RunAiAsync(
            () => aiService.GenerateActionPlanAsync(), "Günlük eczacı aksiyon planı üretildi."));
        var cardBtn = CreateButton("Reçete hasta kartı üret", async (_, _) => await RunAiAsync(
            () => aiService.GeneratePatientCardAsync(prescriptionLookUp.EditValue as string),
            "Hasta bilgilendirme ve saklama kartı üretildi."));
        var askBtn = CreateButton("Soruyu yanıtla", async (_, _) => await RunAiAsync(
            () => aiService.AskQuestionAsync(questionEdit.Text), "Yapay zeka yanıtı hazırlandı."));
        var resetBtn = CreateButton("Sohbeti sıfırla", (_, _) => ResetChat());

        actionButtons.AddRange([planBtn, cardBtn, askBtn]);
        buttonsFlow.Controls.AddRange([planBtn, cardBtn, askBtn, resetBtn]);

        topGroup.Controls.Add(buttonsFlow);
        topGroup.Controls.Add(fieldsFlow);

        // Alt Görünüm: Sol Canlı Veritabanı Özeti, Sağ Yapay Zeka Yanıtı
        var contentLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        contentLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
        contentLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F));

        var snapshotGroup = new GroupControl
        {
            Text = "Asistana Gönderilen Canlı Veritabanı Özeti",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        snapshotGroup.Controls.Add(snapshotMemo);

        answerGroup = new GroupControl
        {
            Text = "Yapay Zeka Yanıtı ve Öneriler",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        answerGroup.Controls.Add(answerMemo);

        contentLayout.Controls.Add(snapshotGroup, 0, 0);
        contentLayout.Controls.Add(answerGroup, 1, 0);

        var root = new Panel { Dock = DockStyle.Fill };
        root.Controls.Add(contentLayout);
        root.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        root.Controls.Add(topGroup);

        Controls.Add(root);
        root.BringToFront();
        ReloadData();
    }

    public override void ReloadData()
    {
        prescriptionLookUp.Properties.DataSource = prescriptions.History();
        snapshotMemo.Text = aiService.BuildLiveContextSnapshot().Replace("\n", Environment.NewLine);
    }

    private void ApplyApiKey() => RunAction(() =>
    {
        aiService.SetSessionApiKey(apiKeyEdit.Text);
    }, aiService.IsCloudConfigured
        ? "Google Gemini Bulut API anahtarı bu oturum için etkinleştirildi."
        : "API anahtarı temizlendi; çevrimdışı yerel karar motoru kullanılacak.");

    private void ResetChat() => RunAction(() =>
    {
        aiService.ResetConversation();
        answerMemo.Text = string.Empty;
        answerGroup.Text = "Yapay Zeka Yanıtı ve Öneriler";
    }, "Sohbet bağlamı sıfırlandı.");

    private async Task RunAiAsync(Func<Task<AiResponse>> call, string successText)
    {
        foreach (var btn in actionButtons)
            btn.Enabled = false;
        ShowStatus("Yapay zeka analizi hazırlanıyor...", isError: false);

        try
        {
            ReloadData();
            var response = await call();
            answerGroup.Text = $"Yanıt  ·  Aktif Motor: {response.EngineName}";
            answerMemo.Text = response.Answer.Replace("\n", Environment.NewLine);
            ShowStatus(successText, isError: false);
        }
        catch (RuleException error)
        {
            ShowStatus(error.Message, isError: true);
            XtraMessageBox.Show(this, error.Message, "İş Kuralı Uyarısı",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception error)
        {
            ShowStatus($"Beklenmeyen hata: {error.Message}", isError: true);
        }
        finally
        {
            foreach (var btn in actionButtons)
                btn.Enabled = true;
        }
    }
}
