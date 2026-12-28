using System.Drawing;
using System.Text;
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
    private readonly MemoEdit chatMemo = new();
    private readonly GroupControl answerGroup;
    private readonly LabelControl engineBadge = new();
    private readonly List<SimpleButton> actionButtons = [];

    public AiAssistantView(PharmacyAiService aiService, Prescriptions prescriptions)
    {
        this.aiService = aiService;
        this.prescriptions = prescriptions;

        apiKeyEdit.Properties.UseSystemPasswordChar = true;
        apiKeyEdit.Properties.NullValuePrompt = "İsteğe bağlı GEMINI_API_KEY (yalnızca bu oturum)";

        prescriptionLookUp.Properties.DisplayMember = "Reference";
        prescriptionLookUp.Properties.ValueMember = "Reference";
        prescriptionLookUp.Properties.NullText = "Reçete seç (ör. DEMO-102)";
        prescriptionLookUp.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        prescriptionLookUp.Properties.Columns.Add(new LookUpColumnInfo("Reference", "Reçete", 110));
        prescriptionLookUp.Properties.Columns.Add(new LookUpColumnInfo("Channel", "Kanal", 90));
        prescriptionLookUp.Properties.Columns.Add(new LookUpColumnInfo("State", "Durum", 85));

        questionEdit.Properties.NullValuePrompt = "Örn: Bugün hangi ilaçları acil sipariş geçmeliyim? / Kasa açık var mı? / Parasetamol";
        questionEdit.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && !string.IsNullOrWhiteSpace(questionEdit.Text))
            {
                e.SuppressKeyPress = true;
                var q = questionEdit.Text;
                questionEdit.Text = string.Empty;
                await RunAiAsync(() => aiService.AskQuestionAsync(q), "Asistan yanıtladı.");
            }
        };

        snapshotMemo.Dock = DockStyle.Fill;
        snapshotMemo.Properties.ReadOnly = true;
        snapshotMemo.Properties.ScrollBars = ScrollBars.Vertical;
        snapshotMemo.Properties.Appearance.Font = new Font("Consolas", 9F);
        snapshotMemo.Properties.Appearance.Options.UseFont = true;

        chatMemo.Dock = DockStyle.Fill;
        chatMemo.Properties.ReadOnly = true;
        chatMemo.Properties.ScrollBars = ScrollBars.Vertical;
        chatMemo.Properties.Appearance.Font = new Font("Segoe UI", 9.75F);
        chatMemo.Properties.Appearance.Options.UseFont = true;

        engineBadge.Dock = DockStyle.Top;
        engineBadge.AutoSizeMode = LabelAutoSizeMode.None;
        engineBadge.Height = 22;
        engineBadge.Appearance.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
        engineBadge.Appearance.ForeColor = Color.FromArgb(20, 92, 68);
        engineBadge.Appearance.Options.UseFont = true;
        engineBadge.Appearance.Options.UseForeColor = true;

        // Üst Ayar ve Hazır Soru Çipleri
        var topGroup = new GroupControl
        {
            Text = "Akıllı Eczane Asistanı — Canlı Veri Analizi & Gemini Sohbet (IAiAssistant)",
            Dock = DockStyle.Top,
            Height = 212,
            Padding = new Padding(10)
        };

        var keyAndRxRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 58,
            WrapContents = true
        };
        keyAndRxRow.Controls.Add(CreateLabeledField("GEMINI_API_KEY (İsteğe bağlı)", apiKeyEdit, 270));
        var applyKeyBtn = CreateButton("Anahtarı uygula", (_, _) => ApplyApiKey());
        applyKeyBtn.Margin = new Padding(0, 20, 14, 4);
        keyAndRxRow.Controls.Add(applyKeyBtn);
        keyAndRxRow.Controls.Add(CreateLabeledField("Reçete (Hasta kartı için)", prescriptionLookUp, 200));
        var cardBtn = CreateButton("Hasta kartı üret", async (_, _) => await RunAiAsync(
            () => aiService.GeneratePatientCardAsync(prescriptionLookUp.EditValue as string),
            "Hasta bilgilendirme ve saklama kartı üretildi."));
        cardBtn.Margin = new Padding(0, 20, 8, 4);
        keyAndRxRow.Controls.Add(cardBtn);
        var resetBtn = CreateButton("Sohbeti temizle", (_, _) => ResetChat());
        resetBtn.Margin = new Padding(0, 20, 0, 4);
        keyAndRxRow.Controls.Add(resetBtn);

        var quickFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 40,
            WrapContents = true
        };
        var quickPrompts = new (string Label, Func<Task<AiResponse>> Action)[]
        {
            ("Aksiyon Planı", () => aiService.GenerateActionPlanAsync()),
            ("Acil Siparişler", () => aiService.AskQuestionAsync("Hangi ilaçları acil sipariş geçmeliyim?")),
            ("Miyad Riski", () => aiService.AskQuestionAsync("Miyad (SKT) riski ve toplam zarar tehlikesi ne kadar?")),
            ("Soğuk Zincir", () => aiService.AskQuestionAsync("Soğuk zincir dolaplarında ısı ihlali var mı?")),
            ("Kasa Özeti", () => aiService.AskQuestionAsync("Bugünkü kasa özeti, ciro ve açık var mı?")),
            ("Mutabakat", () => aiService.AskQuestionAsync("Kurum bildirimlerinde unutulan işlem var mı?"))
        };
        foreach (var (label, call) in quickPrompts)
        {
            var btn = CreateButton(label, async (_, _) => await RunAiAsync(call, $"{label} analizi hazırlandı."));
            btn.Height = 30;
            actionButtons.Add(btn);
            quickFlow.Controls.Add(btn);
        }

        var askRow = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 40,
            ColumnCount = 2,
            RowCount = 1
        };
        askRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        askRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
        questionEdit.Dock = DockStyle.Fill;
        questionEdit.Margin = new Padding(0, 4, 8, 4);
        var askBtn = CreateButton("Gönder (Enter)", async (_, _) =>
        {
            var q = questionEdit.Text;
            questionEdit.Text = string.Empty;
            await RunAiAsync(() => aiService.AskQuestionAsync(q), "Yanıt oluşturuldu.");
        });
        askBtn.Dock = DockStyle.Fill;
        askBtn.Margin = new Padding(0, 3, 0, 3);
        askRow.Controls.Add(questionEdit, 0, 0);
        askRow.Controls.Add(askBtn, 1, 0);

        actionButtons.AddRange([cardBtn, askBtn]);

        topGroup.Controls.Add(askRow);
        topGroup.Controls.Add(quickFlow);
        topGroup.Controls.Add(keyAndRxRow);
        topGroup.Controls.Add(engineBadge);

        // Alt Görünüm: Sol Canlı Veritabanı Özeti, Sağ Sohbet Akışı
        var contentLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        contentLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
        contentLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68F));

        var snapshotGroup = new GroupControl
        {
            Text = "Canlı Eczane Verisi (Anlık Bağlam)",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        snapshotGroup.Controls.Add(snapshotMemo);

        answerGroup = new GroupControl
        {
            Text = "Sohbet Geçmişi ve Akıllı Öneriler",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        answerGroup.Controls.Add(chatMemo);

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
        engineBadge.Text = aiService.IsCloudConfigured
            ? "Aktif Motor: Google Gemini Bulut API (gemini-4-hydrogen) · Bağlantı kesilirse otomatik yerel analiz devreye girer"
            : "Aktif Motor: Yerel Akıllı Analiz Motoru (Çevrimdışı) · İsteğe bağlı GEMINI_API_KEY ile bulut sohbet açılır";
        RenderChat();
    }

    private void ApplyApiKey() => RunAction(() =>
    {
        aiService.SetSessionApiKey(apiKeyEdit.Text);
        ReloadData();
    }, aiService.IsCloudConfigured
        ? "Google Gemini Bulut API anahtarı bu oturum için etkinleştirildi."
        : "API anahtarı temizlendi; yerel akıllı analiz motoru kullanılacak.");

    private void ResetChat() => RunAction(() =>
    {
        aiService.ResetConversation();
        RenderChat();
        answerGroup.Text = "Sohbet Geçmişi ve Akıllı Öneriler";
    }, "Sohbet geçmişi temizlendi.");

    private void RenderChat()
    {
        if (aiService.ChatHistory.Count == 0)
        {
            chatMemo.Text =
                "Merhaba! Yukarıdaki hızlı butonlara tıklayabilir veya aşağıya doğal dille soru yazabilirsin." +
                Environment.NewLine + Environment.NewLine +
                "Örnek sorular:" + Environment.NewLine +
                "• Bugün hangi ilaçları acil sipariş geçmeliyim?" + Environment.NewLine +
                "• Miyad riskimiz toplam kaç TL?" + Environment.NewLine +
                "• Buzdolaplarında ısı sapması var mı?" + Environment.NewLine +
                "• Kasa özeti ve fark nedir?" + Environment.NewLine +
                "• Parasetamol";
            return;
        }

        var builder = new StringBuilder();
        foreach (var msg in aiService.ChatHistory)
        {
            var sender = msg.Role == "user" ? "ECZACI" : $"ASİSTAN ({msg.EngineName})";
            builder.AppendLine($"[{msg.Time.ToLocalTime():HH:mm}] {sender}");
            builder.AppendLine(msg.Text.Replace("\n", Environment.NewLine));
            builder.AppendLine(new string('═', 58));
            builder.AppendLine();
        }
        chatMemo.Text = builder.ToString().TrimEnd();
        chatMemo.SelectionStart = chatMemo.Text.Length;
        chatMemo.ScrollToCaret();
    }

    private async Task RunAiAsync(Func<Task<AiResponse>> call, string successText)
    {
        foreach (var btn in actionButtons)
            btn.Enabled = false;
        ShowStatus("Canlı veriler analiz ediliyor...", isError: false);

        try
        {
            var response = await call();
            answerGroup.Text = $"Sohbet  ·  Son Yanıt: {response.EngineName}";
            ReloadData();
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
