using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Eczane.Core;

public sealed record AiResponse(string EngineName, string Answer, bool UsedCloudApi, string? InteractionId);
public sealed record AiChatMessage(string Role, string Text, string EngineName, DateTimeOffset Time);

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

    public string EngineName => $"Google Gemini Bulut ({ModelId})";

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
        {
            var reason = (int)response.StatusCode switch
            {
                400 or 401 or 403 => "API anahtarı geçersiz veya yetkisiz",
                429 => "API kota/istek sınırı aşıldı",
                _ => $"Sunucu hatası HTTP {(int)response.StatusCode}"
            };
            throw new HttpRequestException(reason);
        }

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

public sealed class LocalSmartAssistant(Database database, Reports reports, Quality quality, Sales sales,
    Prescriptions prescriptions, Reconciliation reconciliation, Finance? finance = null) : IAiAssistant
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public string EngineName => "Yerel Akıllı Analiz Motoru (Çevrimdışı)";

    public bool IsConfigured => true;

    public Task<AiResponse> AskAsync(string systemInstruction, string userPrompt,
        string? previousInteractionId = null, CancellationToken cancellationToken = default)
    {
        var question = ExtractQuestion(userPrompt);
        var normalized = question.ToLower(Tr);

        var levels = reports.Levels();
        var lowStocks = levels.Where(item => item.BelowMinimum).OrderByDescending(item => item.OrderSuggestion).ToList();
        var fefo = reports.Fefo();
        var risks = quality.ExpiryRiskAnalysis();
        var coldSummaries = quality.ColdChainSummaries();
        var coldBreaches = coldSummaries.Where(item => item.BreachCount > 0).ToList();
        var waitingShortages = sales.Shortages().Where(item => item.Status == "Bekliyor").ToList();
        var missingTasks = reconciliation.DetectUnreconciledItems();
        var allTasks = reconciliation.History();
        var rxList = prescriptions.History();
        var todayCash = finance?.Summary(database.Today);
        var todayCounts = finance?.Counts(database.Today) ?? [];

        var answer = new StringBuilder();

        if (levels.Count == 0)
        {
            answer.AppendLine("Henüz veritabanında kayıtlı ürün bulunmuyor.");
            answer.AppendLine("• Üst menüdeki 'Demo Veri Yükle' butonuna tıklayarak örnek eczane verilerini hemen oluşturabilirsin.");
            answer.AppendLine("• Ya da 'Stok ve Karekod' ekranından kendi ilaç kutularının GS1 karekodunu okutarak başlayabilirsin.");
            return Task.FromResult(new AiResponse(EngineName, answer.ToString().Trim(), UsedCloudApi: false, null));
        }

        // 1) Hasta bilgilendirme kartı isteği
        if (normalized.Contains("hasta kart") || normalized.Contains("saklama koşulu") || normalized.Contains("bilgilendirme kart"))
        {
            BuildPatientCard(answer, question, rxList);
        }
        // 1b) Açık günlük aksiyon planı isteği (diğer anahtar kelimelerden önce gelmeli)
        else if (ContainsAny(normalized, "aksiyon plan", "bugünkü eczacı", "günlük plan", "öncelik sırasına"))
        {
            BuildDailyActionPlan(answer, coldBreaches, risks, waitingShortages, lowStocks, missingTasks, todayCash);
        }
        // 2) Selamlama / yardım
        else if (ContainsAny(normalized, "merhaba", "selam", "yardım", "ne yapabilirsin", "neler sorabilirim"))
        {
            answer.AppendLine("Merhaba! Canlı eczane verilerine bağlı akıllı asistan hazırım.");
            answer.AppendLine($"Şu an sistemde {levels.Count} ürün kartı, {lowStocks.Count} kritik stok, {risks.Count} yakın SKT kalemi, {waitingShortages.Count} bekleyen yok-ilaç talebi ve {missingTasks.Count} eksik kurum bildirimi var.");
            answer.AppendLine();
            answer.AppendLine("Bana doğrudan şunları sorabilirsin:");
            answer.AppendLine("• \"Bugün acil ne yapmalıyım?\" (Günlük aksiyon planı)");
            answer.AppendLine("• \"Hangi ilaçları sipariş geçmeliyim?\" (Kritik stok & öneri)");
            answer.AppendLine("• \"Miyad riski ve toplam zarar tehlikesi ne kadar?\"");
            answer.AppendLine("• \"Soğuk zincir dolaplarında ihlal var mı?\"");
            answer.AppendLine("• \"Kasa özeti ve açık var mı?\"");
            answer.AppendLine("• \"Kurum bildirimlerinde unutulan işlem var mı?\"");
            answer.AppendLine("• \"Parasetamol\" veya herhangi bir ilaç adını yazıp anlık stok durumunu öğren!");
        }
        // 3) Kasa / ciro / gider
        else if (ContainsAny(normalized, "kasa", "ciro", "nakit", "kart", "gider", "tahsilat", "gelir", "fark", "hesap"))
        {
            answer.AppendLine("GÜNLÜK KASA VE FİNANS ANALİZİ");
            answer.AppendLine(new string('─', 44));
            if (todayCash is null)
            {
                answer.AppendLine("Kasa servisi bu görünümde bağlı değil.");
            }
            else
            {
                answer.AppendLine($"• Nakit satış      : {todayCash.CashSales:N2} TL (İade: -{todayCash.CashReturns:N2} TL)");
                answer.AppendLine($"• Kart satış       : {todayCash.CardSales:N2} TL (İade: -{todayCash.CardReturns:N2} TL)");
                answer.AppendLine($"• Nakit giderler   : -{todayCash.CashExpenses:N2} TL");
                answer.AppendLine($"• Net nakit        : {todayCash.NetCash:N2} TL");
                answer.AppendLine($"• Net toplam ciro  : {todayCash.TotalNetRevenue:N2} TL");
                if (todayCounts.Count > 0)
                {
                    var latest = todayCounts[0];
                    answer.AppendLine($"• Son kasa sayımı  : {latest.Reference} | Beklenen {latest.Expected:N2} TL, Sayılan {latest.Counted:N2} TL → {latest.Difference:+0.00;-0.00;0.00} TL ({latest.Status})");
                }
                else
                {
                    answer.AppendLine("• Bugün henüz kasa kapanış sayımı yapılmadı.");
                }
            }
        }
        // 4) Soğuk zincir / sıcaklık
        else if (ContainsAny(normalized, "soğuk", "dolap", "sıcaklık", "ısı", "buzdolabı", "insülin", "aşı"))
        {
            answer.AppendLine("SOĞUK ZİNCİR (2–8 °C) ANALİZİ");
            answer.AppendLine(new string('─', 44));
            if (coldSummaries.Count == 0)
            {
                answer.AppendLine("• Kayıtlı sıcaklık ölçümü bulunmuyor.");
            }
            else
            {
                foreach (var loc in coldSummaries)
                {
                    answer.AppendLine($"• {loc.Location}: {loc.TotalReadings} ölçüm | {loc.BreachCount} sapma | Maks. aşım +{loc.MaxDeviation:0.0} °C | Son: {loc.LastMeasured:0.0} °C → {loc.RiskStatus}");
                }
                if (coldBreaches.Count > 0)
                {
                    answer.AppendLine();
                    answer.AppendLine("Öneri: Tekrarlayan sapma görülen dolapta kapı contası/termostat kontrolü yapın ve etkilenen partileri kalite sekmesinden değerlendirin.");
                }
            }
        }
        // 5) Miyad / SKT / zarar
        else if (ContainsAny(normalized, "miyad", "skt", "son kullan", "tarih", "zarar", "imha", "takas"))
        {
            answer.AppendLine("FİNANSAL MİYAD (SKT) RİSK RAPORU (60 GÜN)");
            answer.AppendLine(new string('─', 44));
            if (risks.Count == 0)
            {
                answer.AppendLine("• 60 gün içinde miyadı dolacak riskli ürün bulunmuyor. Harika!");
            }
            else
            {
                answer.AppendLine($"Toplam {risks.Count} riskli kalem | Tehlikedeki toplam tutar: {risks.Sum(r => r.AtRiskAmount):N2} TL");
                answer.AppendLine();
                foreach (var risk in risks.Take(8))
                {
                    answer.AppendLine($"• {risk.Name} (Parti {risk.Lot ?? "-"}) — {risk.DaysLeft} gün kaldı | {risk.AtRiskAmount:N2} TL | {risk.RiskLevel}");
                    answer.AppendLine($"  → Aksiyon: {risk.SuggestedAction}");
                }
            }
        }
        // 6) Sipariş / kritik stok
        else if (ContainsAny(normalized, "sipariş", "kritik", "azalan", "eksik", "depo", "asgari"))
        {
            answer.AppendLine("KRİTİK STOK VE SİPARİŞ ÖNERİLERİ");
            answer.AppendLine(new string('─', 44));
            if (lowStocks.Count == 0 && waitingShortages.Count == 0)
            {
                answer.AppendLine("• Asgari stok altında ürün veya bekleyen yok-ilaç talebi yok.");
            }
            else
            {
                foreach (var item in lowStocks)
                {
                    answer.AppendLine($"• {item.Name}: Rafta {item.Saleable} / Asgari {item.Minimum} (Karantina: {item.Quarantined}) → En az +{item.OrderSuggestion} adet sipariş önerilir.");
                }
                if (waitingShortages.Count > 0)
                {
                    answer.AppendLine();
                    answer.AppendLine($"Bekleyen Yok-İlaç Talepleri ({waitingShortages.Sum(s => s.EstimatedAmount):N2} TL potansiyel ciro):");
                    foreach (var sh in waitingShortages)
                        answer.AppendLine($"• {sh.Reference}: {sh.ProductName} x{sh.Quantity} — \"{sh.Note}\"");
                }
            }
        }
        // 7) Mutabakat / İTS / MEDULA / kurum
        else if (ContainsAny(normalized, "mutabakat", "its", "medula", "üts", "bildirim", "kurum", "reçetem", "gib"))
        {
            answer.AppendLine("RESMÎ KURUM BİLDİRİM VE MUTABAKAT DURUMU");
            answer.AppendLine(new string('─', 44));
            answer.AppendLine($"Kuyrukta: {allTasks.Count(t => t.State == "Bekliyor")} bekliyor | {allTasks.Count(t => t.State == "Demo ret")} ret | {allTasks.Count(t => t.State == "Demo teyit")} teyit");
            if (missingTasks.Count == 0)
            {
                answer.AppendLine("• Kuyruğa alınmamış satış veya kapalı reçete bulunmuyor.");
            }
            else
            {
                answer.AppendLine();
                answer.AppendLine($"Dikkat! Bildirimi unutulmuş {missingTasks.Count} işlem tespit edildi:");
                foreach (var m in missingTasks)
                    answer.AppendLine($"• {m.Area}: {m.LocalReference} → Önerilen bildirim: {m.SuggestedLabel}");
            }
        }
        // 8) Reçete
        else if (ContainsAny(normalized, "reçete", "polifarmasi", "ilaç etkileşim"))
        {
            answer.AppendLine("REÇETE İŞ AKIŞI ÖZETİ");
            answer.AppendLine(new string('─', 44));
            if (rxList.Count == 0)
            {
                answer.AppendLine("• Kayıtlı reçete bulunmuyor.");
            }
            else
            {
                foreach (var rx in rxList.Take(8))
                {
                    answer.AppendLine($"• {rx.Reference} ({rx.Channel}, {rx.State}) — {rx.Lines} kalem");
                    var note = prescriptions.BuildPharmacistReviewNote(rx.Reference);
                    answer.AppendLine($"  → {note}");
                }
            }
        }
        // 9) Ürün adı / stok araması (kullanıcı direkt bir ilaç adı sorarsa!)
        else if (!ContainsAny(normalized, "aksiyon", "plan", "bugün", "öncelik", "özet", "genel")
                 && TryMatchProduct(levels, fefo, risks, normalized, answer))
        {
            // Yanıt TryMatchProduct içinde dolduruldu
        }
        // 10) Varsayılan: Kapsamlı Günlük Eczacı Aksiyon Planı
        else
        {
            BuildDailyActionPlan(answer, coldBreaches, risks, waitingShortages, lowStocks, missingTasks, todayCash);
        }

        answer.AppendLine();
        answer.AppendLine("İpucu: Daha doğal sohbet ve kapsamlı açıklamalar için isteğe bağlı GEMINI_API_KEY tanımlayarak Google Gemini (gemini-4-hydrogen) moduna geçebilirsin.");

        return Task.FromResult(new AiResponse(EngineName, answer.ToString().Trim(), UsedCloudApi: false, null));
    }

    private static void BuildDailyActionPlan(StringBuilder answer, List<ColdChainSummary> coldBreaches,
        IReadOnlyList<ExpiryRiskItem> risks, List<ShortageDemand> waitingShortages,
        List<StockLevel> lowStocks, IReadOnlyList<UnreconciledItem> missingTasks, CashSummary? todayCash)
    {
        answer.AppendLine("GÜNLÜK ECZACI AKSİYON PLANI");
        answer.AppendLine(new string('─', 44));

        var step = 1;
        if (coldBreaches.Count > 0)
            answer.AppendLine($"{step++}. [ACİL · SOĞUK ZİNCİR] {coldBreaches[0].Location}: {coldBreaches[0].BreachCount} kez ısı sapması (maks. +{coldBreaches[0].MaxDeviation:0.0} °C). Dolabı kontrol edin.");
        if (risks.Count > 0)
            answer.AppendLine($"{step++}. [YÜKSEK · MİYAD] {risks.Count} kalemde toplam {risks.Sum(r => r.AtRiskAmount):N2} TL SKT riski var. İlk öncelik: {risks[0].Name} ({risks[0].DaysLeft} gün kaldı, {risks[0].AtRiskAmount:N2} TL).");
        if (waitingShortages.Count > 0)
            answer.AppendLine($"{step++}. [YÜKSEK · YOK-İLAÇ] {waitingShortages.Count} bekleyen talep ({waitingShortages.Sum(s => s.EstimatedAmount):N2} TL). İlk kalem: {waitingShortages[0].ProductName} x{waitingShortages[0].Quantity}.");
        if (lowStocks.Count > 0)
        {
            var topList = string.Join(", ", lowStocks.Take(3).Select(i => $"{i.Name} (+{i.OrderSuggestion})"));
            answer.AppendLine($"{step++}. [ORTA · SİPARİŞ] {lowStocks.Count} ürün asgari stok altında: {topList}.");
        }
        if (missingTasks.Count > 0)
            answer.AppendLine($"{step++}. [ORTA · MUTABAKAT] {missingTasks.Count} işlemin kurum bildirimi kuyruğa alınmamış ({string.Join(", ", missingTasks.Take(3).Select(m => m.LocalReference))}).");
        if (todayCash is not null)
            answer.AppendLine($"{step++}. [KAPANIŞ · KASA] Bugünkü net nakit {todayCash.NetCash:N2} TL, net kart {todayCash.NetCard:N2} TL (Toplam {todayCash.TotalNetRevenue:N2} TL).");
        if (step == 1)
            answer.AppendLine("• Tüm stok, soğuk zincir ve kurum bildirimleri güncel ve sağlıklı görünüyor.");
    }

    private void BuildPatientCard(StringBuilder answer, string question, IReadOnlyList<Prescription> rxList)
    {
        var matchedRx = rxList.FirstOrDefault(r => question.Contains(r.Reference, StringComparison.OrdinalIgnoreCase))
            ?? rxList.FirstOrDefault();
        if (matchedRx is null)
        {
            answer.AppendLine("Kayıtlı reçete bulunamadı. Önce Reçete İş Akışı sekmesinden örnek bir DEMO- reçete oluşturun.");
            return;
        }

        var lines = prescriptions.EvaluateLines(matchedRx.Reference);
        answer.AppendLine($"HASTA BİLGİLENDİRME VE SAKLAMA KARTI — {matchedRx.Reference}");
        answer.AppendLine(new string('─', 44));
        answer.AppendLine("Bu kart klinik teşhis içermez; yalnızca genel saklama ve kullanım hatırlatmasıdır.");
        answer.AppendLine();
        foreach (var line in lines)
        {
            var storageHint = line.Product.Contains("2-8", StringComparison.OrdinalIgnoreCase)
                || line.Product.Contains("insülin", StringComparison.OrdinalIgnoreCase)
                ? "Buzdolabında 2–8 °C’de saklayın, dondurmayın."
                : "25 °C altında, kuru ve ışık almayan yerde, çocukların ulaşamayacağı şekilde saklayın.";
            answer.AppendLine($"• {line.Product} ({line.Quantity} kutu)");
            answer.AppendLine($"  Saklama: {storageHint}");
            answer.AppendLine($"  Durum  : {line.StockReadiness}");
        }
        if (lines.Count >= 3)
        {
            answer.AppendLine();
            answer.AppendLine("Çoklu İlaç (Polifarmasi) Hatırlatması: Birden fazla ilaç kullandığınız için hekiminizin belirlediği saatlere uyun ve beklenmeyen bir etki görürseniz hekiminize/eczacınıza danışın.");
        }
    }

    private static bool TryMatchProduct(IReadOnlyList<StockLevel> levels, IReadOnlyList<StockItem> fefo,
        IReadOnlyList<ExpiryRiskItem> risks, string normalized, StringBuilder answer)
    {
        var words = normalized.Split([' ', '?', '.', ',', '!', ':', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length >= 4)
            .ToList();
        if (words.Count == 0)
            return false;

        var matched = levels.Where(item =>
            words.Any(w => item.Name.ToLower(Tr).Contains(w) || item.Gtin.Contains(w))).ToList();
        if (matched.Count == 0)
            return false;

        answer.AppendLine("ÜRÜN BAZLI CANLI STOK SORGUSU");
        answer.AppendLine(new string('─', 44));
        foreach (var item in matched.Take(5))
        {
            var firstBox = fefo.FirstOrDefault(f => f.Gtin == item.Gtin);
            var productRisks = risks.Where(r => r.Gtin == item.Gtin).ToList();
            answer.AppendLine($"• {item.Name} (GTIN: {item.Gtin})");
            answer.AppendLine($"  Rafta: {item.Saleable} | Asgari: {item.Minimum} | Karantina: {item.Quarantined} | Sipariş önerisi: +{item.OrderSuggestion}");
            if (firstBox?.Expiry is {} exp)
                answer.AppendLine($"  İlk çıkacak (FEFO) SKT: {exp:dd.MM.yyyy} (Parti: {firstBox.Lot ?? "-"})");
            if (productRisks.Count > 0)
                answer.AppendLine($"  Miyad riski: {productRisks.Sum(r => r.AtRiskAmount):N2} TL ({productRisks[0].RiskLevel})");
        }
        return true;
    }

    private static string ExtractQuestion(string userPrompt)
    {
        const string marker = "Eczacının Sorusu:";
        var idx = userPrompt.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        return idx >= 0 ? userPrompt[(idx + marker.Length)..].Trim() : userPrompt.Trim();
    }

    private static bool ContainsAny(string text, params string[] keywords) =>
        keywords.Any(text.Contains);
}

public class PharmacyAiService : ModuleServiceBase
{
    private const string SystemPrompt = """
        Sen Türkiye'deki bir serbest eczanenin profesyonel karar destek ve hasta bilgilendirme yapay zeka asistanısın.
        Kurallar:
        - Klinik teşhis koyma, ilaç dozu değiştirme veya reçete yazma.
        - Yanıtlarını Türkçe, net, maddeli, okunaklı ve doğrudan aksiyon alınabilir şekilde ver.
        - Yalnızca verilen canlı eczane verilerine (kritik stok, miyad TL riski, soğuk zincir ihlalleri, yok-ilaç talepleri,
          kurum mutabakat açıkları, kasa özeti ve reçete listesi) dayanarak rakamlı analiz yap.
        - Veride olmayan bir şeyi uydurma; eksik bilgi varsa açıkça belirt.
        """;

    private readonly Reports reports;
    private readonly Quality quality;
    private readonly Sales sales;
    private readonly Prescriptions prescriptions;
    private readonly Reconciliation reconciliation;
    private readonly Finance? finance;
    private readonly GeminiCloudAssistant cloudAssistant;
    private readonly LocalSmartAssistant localAssistant;
    private readonly List<AiChatMessage> messages = [];
    private string? lastInteractionId;

    public PharmacyAiService(Database database, Reports reports, Quality quality, Sales sales,
        Prescriptions prescriptions, Reconciliation reconciliation, HttpClient? httpClient = null,
        Finance? finance = null)
        : base(database)
    {
        this.reports = reports;
        this.quality = quality;
        this.sales = sales;
        this.prescriptions = prescriptions;
        this.reconciliation = reconciliation;
        this.finance = finance;
        cloudAssistant = new GeminiCloudAssistant(httpClient);
        localAssistant = new LocalSmartAssistant(database, reports, quality, sales, prescriptions, reconciliation, finance);
    }

    public override string ModuleTitle => "Yapay Zeka Asistanı";

    public override int CountRecords() => messages.Count;

    public override string BuildSummary() => cloudAssistant.IsConfigured
        ? $"{ModuleTitle}: Gemini Bulut API aktif"
        : $"{ModuleTitle}: Yerel Akıllı Motor aktif";

    public bool IsCloudConfigured => cloudAssistant.IsConfigured;

    public IReadOnlyList<AiChatMessage> ChatHistory => messages.AsReadOnly();

    public void SetSessionApiKey(string? apiKey)
    {
        cloudAssistant.SetSessionApiKey(apiKey);
        lastInteractionId = null;
    }

    public void ResetConversation()
    {
        lastInteractionId = null;
        messages.Clear();
    }

    public async Task<AiResponse> AskQuestionAsync(string? question, CancellationToken cancellationToken = default)
    {
        var cleanQuestion = Validate.Text(question, 400, "Soru veya analiz isteği");
        messages.Add(new AiChatMessage("user", cleanQuestion, "Eczacı", Database.Now));

        var contextPrompt = $"""
            Güncel Eczane Veritabanı Özeti:
            {BuildLiveContextSnapshot()}

            Eczacının Sorusu:
            {cleanQuestion}
            """;

        IAiAssistant primary = cloudAssistant.IsConfigured ? cloudAssistant : localAssistant;
        AiResponse result;
        try
        {
            result = await primary.AskAsync(SystemPrompt, contextPrompt, lastInteractionId, cancellationToken);
            if (result.UsedCloudApi)
                lastInteractionId = result.InteractionId;
        }
        catch (Exception ex) when (primary == cloudAssistant)
        {
            var fallback = await localAssistant.AskAsync(SystemPrompt, cleanQuestion, null, cancellationToken);
            result = fallback with
            {
                EngineName = $"{fallback.EngineName} (Bulut yedeklendi: {ex.Message})"
            };
        }

        messages.Add(new AiChatMessage("assistant", result.Answer, result.EngineName, Database.Now));
        return result;
    }

    public Task<AiResponse> GenerateActionPlanAsync(CancellationToken cancellationToken = default) =>
        AskQuestionAsync(
            "Eczanenin güncel kritik stoklarını, finansal miyad (SKT) risklerini, soğuk zincir ihlallerini, yok-ilaç taleplerini, kasa durumunu ve eksik kurum bildirimlerini öncelik sırasına koyarak bugünkü eczacı aksiyon planını çıkar.",
            cancellationToken);

    public Task<AiResponse> GeneratePatientCardAsync(string? prescriptionReference,
        CancellationToken cancellationToken = default)
    {
        var lines = prescriptions.EvaluateLines(prescriptionReference);
        if (lines.Count == 0)
            throw new RuleException("Bilgilendirme kartı üretmek için reçetede en az bir ilaç satırı olmalı.");

        var itemSummary = string.Join(", ", lines.Select(line => $"{line.Product} ({line.Quantity} kutu)"));
        return AskQuestionAsync(
            $"{prescriptionReference} referanslı reçetedeki şu ürünler için klinik teşhis içermeyen, hastanın kolay anlayacağı sade Türkçe saklama koşulu, genel kullanım dikkati ve çoklu ilaç hasta bilgilendirme kartı hazırla: {itemSummary}",
            cancellationToken);
    }

    public string BuildLiveContextSnapshot()
    {
        var levels = reports.Levels();
        var low = levels.Where(item => item.BelowMinimum).ToList();
        var risks = quality.ExpiryRiskAnalysis();
        var coldBreaches = quality.ColdChainSummaries().Where(item => item.BreachCount > 0).ToList();
        var shortages = sales.Shortages().Where(item => item.Status == "Bekliyor").ToList();
        var unreconciled = reconciliation.DetectUnreconciledItems();
        var cash = finance?.Summary(Database.Today);

        var builder = new StringBuilder();
        builder.AppendLine($"• Ürün Kartı: {levels.Count} | Kritik Stok Altı: {low.Count}");
        foreach (var item in low.Take(6))
            builder.AppendLine($"  - {item.Name}: Rafta {item.Saleable}/{item.Minimum} (+{item.OrderSuggestion} öneri)");
        builder.AppendLine($"• Miyad Riski (60g): {risks.Count} kalem, {risks.Sum(r => r.AtRiskAmount):N2} TL");
        foreach (var risk in risks.Take(4))
            builder.AppendLine($"  - {risk.Name} ({risk.DaysLeft} gün, {risk.AtRiskAmount:N2} TL)");
        builder.AppendLine($"• Soğuk Zincir İhlali: {coldBreaches.Count} dolapta sapma");
        foreach (var b in coldBreaches.Take(3))
            builder.AppendLine($"  - {b.Location}: {b.BreachCount} sapma (maks +{b.MaxDeviation:0.0} °C)");
        builder.AppendLine($"• Bekleyen Yok-İlaç: {shortages.Count} talep ({shortages.Sum(s => s.EstimatedAmount):N2} TL)");
        builder.AppendLine($"• Eksik Kurum Bildirimi: {unreconciled.Count} işlem");
        if (cash is not null)
            builder.AppendLine($"• Bugünkü Kasa: Net nakit {cash.NetCash:N2} TL | Net kart {cash.NetCard:N2} TL");
        return builder.ToString().Trim();
    }
}
