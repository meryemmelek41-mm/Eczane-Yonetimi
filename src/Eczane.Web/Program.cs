using System.Globalization;
using DevExpress.Blazor;
using Eczane.Core;
using Eczane.Web.Components;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("tr-TR");

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddDevExpressBlazor();
var dataPath = builder.Configuration["Eczane:Database"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "eczane.sqlite");
var database = new Database(dataPath, TimeProvider.System);
database.Initialize(Catalog.Schema, Inventory.Schema, Procurement.Schema, Quality.Schema, Sales.Schema, Prescriptions.Schema, Reconciliation.Schema, Finance.Schema);
builder.Services.AddSingleton(database);
builder.Services.AddSingleton<Catalog>();
builder.Services.AddSingleton<Inventory>();
builder.Services.AddSingleton<Procurement>();
builder.Services.AddSingleton<Quality>();
builder.Services.AddSingleton<Sales>();
builder.Services.AddSingleton<Prescriptions>();
builder.Services.AddSingleton<Reconciliation>();
builder.Services.AddSingleton<Finance>();

var app = builder.Build();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
