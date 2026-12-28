using System.Globalization;
using System.Threading.RateLimiting;
using DevExpress.Blazor;
using Eczane.Core;
using Eczane.Web;
using Eczane.Web.Components;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("tr-TR");

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddDevExpressBlazor();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/giris";
    options.AccessDeniedPath = "/erisim";
    options.ExpireTimeSpan = TimeSpan.FromHours(2);
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Configuration.GetValue<bool>("Eczane:DemoAccess")
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("giris", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "yerel",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

var dataPath = builder.Configuration["Eczane:Database"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "eczane.sqlite");
var backups = new Backups(dataPath, TimeProvider.System);
using var maintenanceLock = backups.AcquireMaintenanceLock();

try
{
    if (builder.Configuration["backup"] is {} backupFile)
    {
        Console.WriteLine($"Yedek oluşturuldu. {backups.Backup(backupFile)}");
        return;
    }
    if (builder.Configuration["restore"] is {} restoreFile)
    {
        var previous = backups.Restore(restoreFile);
        Console.WriteLine("Yedek geri yüklendi.");
        if (previous is not null)
            Console.WriteLine($"Önceki veritabanının yedeği. {previous}");
        return;
    }
}
catch (Exception error) when (error is RuleException or IOException or Microsoft.Data.Sqlite.SqliteException)
{
    Console.Error.WriteLine(error.Message);
    Environment.ExitCode = 1;
    return;
}

var accounts = new LocalAccounts(builder.Configuration);
var database = new Database(dataPath, TimeProvider.System);
database.Initialize([Catalog.Schema, Inventory.Schema, Procurement.Schema, Quality.Schema, Sales.Schema,
    Prescriptions.Schema, Reconciliation.Schema, Finance.Schema, Audit.Schema, .. Audit.TriggerSchemas()]);
builder.Services.AddSingleton(database);
builder.Services.AddSingleton<Catalog>();
builder.Services.AddSingleton<Inventory>();
builder.Services.AddSingleton<Procurement>();
builder.Services.AddSingleton<Quality>();
builder.Services.AddSingleton<Sales>();
builder.Services.AddSingleton<Prescriptions>();
builder.Services.AddSingleton<Reconciliation>();
builder.Services.AddSingleton<Finance>();
builder.Services.AddSingleton<Reports>();
builder.Services.AddSingleton(sp => new PharmacyAiService(
    sp.GetRequiredService<Database>(),
    sp.GetRequiredService<Reports>(),
    sp.GetRequiredService<Quality>(),
    sp.GetRequiredService<Sales>(),
    sp.GetRequiredService<Prescriptions>(),
    sp.GetRequiredService<Reconciliation>(),
    finance: sp.GetRequiredService<Finance>()));
builder.Services.AddSingleton<Audit>();

var app = builder.Build();
DemoDataSeeder.SeedIfEmpty(
    app.Services.GetRequiredService<Database>(),
    app.Services.GetRequiredService<Catalog>(),
    app.Services.GetRequiredService<Inventory>(),
    app.Services.GetRequiredService<Procurement>(),
    app.Services.GetRequiredService<Quality>(),
    app.Services.GetRequiredService<Sales>(),
    app.Services.GetRequiredService<Prescriptions>(),
    app.Services.GetRequiredService<Reconciliation>(),
    app.Services.GetRequiredService<Finance>());
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseAntiforgery();
app.MapPost("/oturum/giris", (HttpContext context, IAntiforgery antiforgery) =>
    accounts.SignIn(context, antiforgery)).RequireRateLimiting("giris");
app.MapPost("/oturum/cikis", LocalAccounts.SignOut).RequireAuthorization();
app.MapStaticAssets();
app.MapGet("/rapor/stok.csv", (Reports reports) =>
    Results.File(reports.Csv(), "text/csv; charset=utf-8", "eczane-stok.csv")).RequireAuthorization();
app.MapGet("/rapor/ozet.txt", (Reports reports) =>
    Results.File(reports.ExportWith(new TextSummaryReportExporter()), "text/plain; charset=utf-8", "eczane-ozet.txt")).RequireAuthorization();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
