using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace Eczane.Web;

internal sealed class LocalAccounts
{
    private const string AdminName = "eczaci";
    private const string StaffName = "personel";
    private readonly PasswordHasher<string> hasher = new();
    private readonly Dictionary<string, (string Hash, string Role)> accounts = new(StringComparer.OrdinalIgnoreCase);

    public LocalAccounts(IConfiguration config)
    {
        var admin = config["Eczane:AdminPassword"];
        var staff = config["Eczane:StaffPassword"];
        if (config.GetValue<bool>("Eczane:DemoAccess"))
        {
            admin ??= CreateDemoPassword(AdminName);
            staff ??= CreateDemoPassword(StaffName);
        }

        if (admin is null || admin.Length < 16 || staff is { Length: < 16 } || admin == staff)
            throw new InvalidOperationException(
                "Eczane yönetimi için farklı, en az 16 karakterli parolalar tanımla veya yerel demo modunu aç.");
        accounts.Add(AdminName, (hasher.HashPassword(AdminName, admin), "Eczaci"));
        if (staff is not null)
            accounts.Add(StaffName, (hasher.HashPassword(StaffName, staff), "Personel"));
    }

    public async Task<IResult> SignIn(HttpContext context, IAntiforgery antiforgery)
    {
        await antiforgery.ValidateRequestAsync(context);
        var form = await context.Request.ReadFormAsync();
        var name = form["name"].ToString().Trim().ToLowerInvariant();
        var password = form["password"].ToString();

        var exists = accounts.TryGetValue(name, out var account);
        var hash = exists ? account.Hash : accounts[AdminName].Hash;
        if (password.Length > 256 ||
            hasher.VerifyHashedPassword(name, hash, password) == PasswordVerificationResult.Failed || !exists)
            return Results.LocalRedirect("/giris?hata=true");

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, name), new Claim(ClaimTypes.Role, account.Role)],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        return Results.LocalRedirect("/");
    }

    private static string CreateDemoPassword(string account)
    {
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        Console.WriteLine($"Geçici yerel demo hesabı {account} / {password}");
        return password;
    }

    public static async Task<IResult> SignOut(HttpContext context, IAntiforgery antiforgery)
    {
        await antiforgery.ValidateRequestAsync(context);
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.LocalRedirect("/giris");
    }
}
