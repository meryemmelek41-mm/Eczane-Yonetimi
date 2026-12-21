using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Eczane.Core;

public sealed record AiResponse(string EngineName, string Answer, bool UsedCloudApi, string? InteractionId);

public interface IAiAssistant
{
    string EngineName { get; }
    bool IsConfigured { get; }
    Task<AiResponse> AskAsync(string systemInstruction, string userPrompt, string? previousInteractionId = null,
        CancellationToken cancellationToken = default);
}

public sealed class GeminiCloudAssistant : IAiAssistant
{
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/interactions";
    private const string ModelId = "gemini-4-hydrogen";
    private readonly HttpClient httpClient;
    private string? runtimeApiKey;

    public GeminiCloudAssistant(HttpClient? client = null)
    {
        httpClient = client ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    }

    public string EngineName => $"Google Gemini Bulut API ({ModelId})";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ResolveApiKey());

    public void SetSessionApiKey(string? apiKey) =>
        runtimeApiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();

    public async Task<AiResponse> AskAsync(string systemInstruction, string userPrompt,
        string? previousInteractionId = null, CancellationToken cancellationToken = default)
    {
        var apiKey = ResolveApiKey()
            ?? throw new RuleException("GEMINI_API_KEY tanımlı değil.");

        var payload = new Dictionary<string, object?>
        {
            ["model"] = ModelId,
            ["system_instruction"] = systemInstruction,
            ["input"] = userPrompt
        };
        if (!string.IsNullOrWhiteSpace(previousInteractionId))
            payload["previous_interaction_id"] = previousInteractionId;

        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        request.Headers.Add("x-goog-api-key", apiKey);
        request.Headers.Add("Api-Revision", "2026-05-20");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Gemini API yanıt hatası ({(int)response.StatusCode}).");

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var interactionId = root.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
        var text = ExtractOutputText(root);
        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException("Gemini API boş yanıt döndürdü.");

        return new AiResponse(EngineName, text.Trim(), UsedCloudApi: true, interactionId);
    }

    private string? ResolveApiKey()
    {
        if (!string.IsNullOrWhiteSpace(runtimeApiKey))
            return runtimeApiKey;

        var envKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (!string.IsNullOrWhiteSpace(envKey))
            return envKey.Trim();

        foreach (var candidate in new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), ".env"),
            Path.Combine(AppContext.BaseDirectory, ".env")
        })
        {
            if (!File.Exists(candidate))
                continue;
            foreach (var rawLine in File.ReadAllLines(candidate))
            {
                var line = rawLine.Trim();
                if (line.StartsWith("GEMINI_API_KEY=", StringComparison.Ordinal))
                {
                    var value = line["GEMINI_API_KEY=".Length..].Trim().Trim('"', '\'');
                    if (!string.IsNullOrWhiteSpace(value))
                        return value;
                }
            }
        }

        return null;
    }

    private static string ExtractOutputText(JsonElement root)
    {
        if (root.TryGetProperty("output_text", out var direct) && direct.ValueKind == JsonValueKind.String)
            return direct.GetString() ?? string.Empty;

        if (!root.TryGetProperty("steps", out var steps) || steps.ValueKind != JsonValueKind.Array)
            return string.Empty;

        var builder = new StringBuilder();
        foreach (var step in steps.EnumerateArray())
        {
            if (!step.TryGetProperty("type", out var typeProp) || typeProp.GetString() != "model_output")
                continue;
            if (!step.TryGetProperty("content", out var contentArr) || contentArr.ValueKind != JsonValueKind.Array)
                continue;
            foreach (var part in contentArr.EnumerateArray())
            {
                if (part.TryGetProperty("type", out var partType) && partType.GetString() == "text"
                    && part.TryGetProperty("text", out var textProp))
                {
                    builder.AppendLine(textProp.GetString());
                }
            }
        }
        return builder.ToString();
    }
}

public sealed class LocalSmartAssistant(Reports reports, Quality quality, Sales sales,
    Prescriptions prescriptions, Reconciliation reconciliation) : IAiAssistant
{
    public string EngineName => "Yerel Kural Tabanlı Karar Motoru (Çevrimdışı Yedek)";

    public bool IsConfigured => true;

    public Task<AiResponse> AskAsync(string systemInstruction, string userPrompt,
        string? previousInteractionId = null, CancellationToken cancellationToken = default)
    {
        var levels = reports.Levels();
        var lowStocks = levels.Where(item => item.BelowMinimum).ToList();
        var risks = quality.ExpiryRiskAnalysis();
        var coldBreaches = quality.ColdChainSummaries().Where(item => item.BreachCount > 0).ToList();
        var waitingShortages = sales.Shortages().Where(item => item.Status == "Bekliyor").ToList();
        var missingTasks = reconciliation.DetectUnreconciledItems();

        var answer = new StringBuilder();
        answer.AppendLine("ECZANE AKILLI KARAR DESTEK ÖZETİ");
        answer.AppendLine(new string('-', 44));
        answer.AppendLine($"Soru / İstek: {userPrompt}");
        answer.AppendLine();

        answer.AppendLine("1. Sipariş ve Yok-İlaç Öncelikleri:");
        if (lowStocks.Count == 0 && waitingShortages.Count == 0)
        {
            answer.AppendLine("   - Kritik stok altında ürün veya bekleyen yok-ilaç talebi bulunmuyor.");
        }
        else
        {
            foreach (var low in lowStocks.Take(5))
                answer.AppendLine($"   - {low.Name}: Rafta {low.Saleable} adet kaldı (Asgari {low.Minimum}) -> En az +{low.OrderSuggestion} kutu sipariş önerilir.");
            foreach (var sh in waitingShortages.Take(5))
                answer.AppendLine($"   - Yok-İlaç Talebi ({sh.Reference}): {sh.ProductName} x{sh.Quantity} adet ({sh.EstimatedAmount:N2} TL bekleyen talep).");
        }

        answer.AppendLine();
        answer.AppendLine("2. Finansal Miyad (SKT) ve Soğuk Zincir Riski:");
        if (risks.Count == 0)
            answer.AppendLine("   - 60 gün içinde miyadı dolacak riskli stok bulunmuyor.");
        else
            answer.AppendLine($"   - Toplam {risks.Count} stok kaleminde {risks.Sum(r => r.AtRiskAmount):N2} TL miyad riski var. İlk öncelik: {risks[0].Name} ({risks[0].DaysLeft} gün, {risks[0].RiskLevel}).");

        if (coldBreaches.Count > 0)
            answer.AppendLine($"   - Dikkat: {coldBreaches[0].Location} konumunda {coldBreaches[0].BreachCount} kez ısı sapması ({coldBreaches[0].RiskStatus}) tespit edildi.");

        answer.AppendLine();
        answer.AppendLine("3. Kurum Mutabakat ve Reçete Kontrolü:");
        answer.AppendLine(missingTasks.Count > 0
            ? $"   - İTS / MEDULA bildirimi kuyruğa alınmamış {missingTasks.Count} yerel işlem mevcut; Bildirim Takibi sekmesinden otomatik kuyruğa alın."
            : "   - Tüm aktif satış ve kapalı reçetelerin kurum bildirimleri kuyrukla uyumlu.");

        var openPrescriptions = prescriptions.History().Count(p => p.State is "Taslak" or "İncelendi");
        if (openPrescriptions > 0)
            answer.AppendLine($"   - Açık/incelemede bekleyen {openPrescriptions} reçete bulunuyor.");

        answer.AppendLine();
        answer.AppendLine("(Not: GEMINI_API_KEY tanımlandığında bu analiz Google Gemini gemini-4-hydrogen bulut modeli üzerinden doğal dille üretilir.)");

        return Task.FromResult(new AiResponse(EngineName, answer.ToString().Trim(), UsedCloudApi: false, null));
    }
}

public class PharmacyAiService : ModuleServiceBase
{
    private const string SystemPrompt = """
        Sen Türkiye'deki bir serbest eczanenin karar destek ve bilgilendirme yapay zeka asistanısın.
        Klinik teşhis koymadan ve tıbbi reçete yazmadan; verilen canlı eczane verilerine dayanarak
        eczacıya Türkçe, maddeli, net stok/sipariş, FEFO/miyad zarar önleme, soğuk zincir, yok-ilaç
        ve hasta saklama/kullanım hatırlatma önerileri üret.
        """;

    private readonly Reports reports;
    private readonly Quality quality;
    private readonly Sales sales;
    private readonly Prescriptions prescriptions;
    private readonly Reconciliation reconciliation;
    private readonly GeminiCloudAssistant cloudAssistant;
    private readonly LocalSmartAssistant localAssistant;
    private string? lastInteractionId;

    public PharmacyAiService(Database database, Reports reports, Quality quality, Sales sales,
        Prescriptions prescriptions, Reconciliation reconciliation, HttpClient? httpClient = null)
        : base(database)
    {
        this.reports = reports;
        this.quality = quality;
        this.sales = sales;
        this.prescriptions = prescriptions;
        this.reconciliation = reconciliation;
        cloudAssistant = new GeminiCloudAssistant(httpClient);
        localAssistant = new LocalSmartAssistant(reports, quality, sales, prescriptions, reconciliation);
    }

    public override string ModuleTitle => "Yapay Zeka Asistanı";

    public override int CountRecords() => cloudAssistant.IsConfigured ? 1 : 0;

    public override string BuildSummary() => cloudAssistant.IsConfigured
        ? $"{ModuleTitle}: Gemini Bulut API aktif"
        : $"{ModuleTitle}: Yerel Karar Motoru aktif";

    public bool IsCloudConfigured => cloudAssistant.IsConfigured;

    public void SetSessionApiKey(string? apiKey)
    {
        cloudAssistant.SetSessionApiKey(apiKey);
        lastInteractionId = null;
    }

    public void ResetConversation() => lastInteractionId = null;

    public async Task<AiResponse> AskQuestionAsync(string? question, CancellationToken cancellationToken = default)
    {
        var cleanQuestion = Validate.Text(question, 400, "Soru veya analiz isteği");
        var contextPrompt = $"""
            Güncel Eczane Veritabanı Özeti:
            {BuildLiveContextSnapshot()}

            Eczacının Sorusu:
            {cleanQuestion}
            """;

        IAiAssistant primary = cloudAssistant.IsConfigured ? cloudAssistant : localAssistant;
        try
        {
            var result = await primary.AskAsync(SystemPrompt, contextPrompt, lastInteractionId, cancellationToken);
            if (result.UsedCloudApi)
                lastInteractionId = result.InteractionId;
            return result;
        }
        catch (Exception) when (primary == cloudAssistant)
        {
            var fallback = await localAssistant.AskAsync(SystemPrompt, cleanQuestion, null, cancellationToken);
            return fallback with
            {
                EngineName = $"{fallback.EngineName} (Bulut bağlantı hatası nedeniyle devreye girdi)"
            };
        }
    }

    public Task<AiResponse> GenerateActionPlanAsync(CancellationToken cancellationToken = default) =>
        AskQuestionAsync(
            "Eczanenin güncel kritik stoklarını, finansal miyad (SKT) risklerini, yok-ilaç taleplerini ve eksik kurum bildirimlerini öncelik sırasına koyarak bugünkü eczacı aksiyon planını çıkar.",
            cancellationToken);

    public Task<AiResponse> GeneratePatientCardAsync(string? prescriptionReference,
        CancellationToken cancellationToken = default)
    {
        var lines = prescriptions.EvaluateLines(prescriptionReference);
        if (lines.Count == 0)
            throw new RuleException("Bilgilendirme kartı üretmek için reçetede en az bir ilaç satırı olmalı.");

        var itemSummary = string.Join(", ", lines.Select(line => $"{line.Product} ({line.Quantity} kutu)"));
        return AskQuestionAsync(
            $"{prescriptionReference} referanslı reçetedeki şu ürünler için klinik teşhis içermeyen, hastanın kolay anlayacağı sade Türkçe saklama koşulu, genel kullanım dikkati ve çoklu ilaç hatırlatma kartı hazırla: {itemSummary}",
            cancellationToken);
    }

    public string BuildLiveContextSnapshot()
    {
        var levels = reports.Levels();
        var low = levels.Where(item => item.BelowMinimum).ToList();
        var risks = quality.ExpiryRiskAnalysis();
        var shortages = sales.Shortages().Where(item => item.Status == "Bekliyor").ToList();
        var unreconciled = reconciliation.DetectUnreconciledItems();

        var builder = new StringBuilder();
        builder.AppendLine($"- Toplam ürün: {levels.Count}, Asgari stok altı: {low.Count}");
        foreach (var item in low.Take(6))
            builder.AppendLine($"  * Kritik stok: {item.Name} (Rafta {item.Saleable}, Asgari {item.Minimum}, Öneri +{item.OrderSuggestion})");
        builder.AppendLine($"- 60 günlük finansal miyad riski: {risks.Count} kalem, toplam {risks.Sum(r => r.AtRiskAmount):N2} TL");
        foreach (var risk in risks.Take(5))
            builder.AppendLine($"  * Miyad riski: {risk.Name} Parti {risk.Lot ?? "-"} ({risk.DaysLeft} gün kaldı, {risk.AtRiskAmount:N2} TL, {risk.RiskLevel})");
        builder.AppendLine($"- Bekleyen yok-ilaç hasta talebi: {shortages.Count} kayıt ({shortages.Sum(s => s.EstimatedAmount):N2} TL)");
        foreach (var sh in shortages.Take(5))
            builder.AppendLine($"  * Yok ilaç: {sh.ProductName} x{sh.Quantity} ({sh.Note})");
        builder.AppendLine($"- Kurum bildirimi eksik satış/reçete sayısı: {unreconciled.Count}");
        return builder.ToString().Trim();
    }
}
