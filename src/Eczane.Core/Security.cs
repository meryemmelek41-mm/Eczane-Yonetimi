using System.Security.Cryptography;
using System.Text;

namespace Eczane.Core;

public enum PharmacyRole
{
    Personel,
    Eczaci
}

public sealed record UserSession(string UserName, PharmacyRole Role)
{
    public bool IsPharmacist => Role == PharmacyRole.Eczaci;
    public string RoleDisplayName => IsPharmacist ? "Eczacı (Tam Yetki)" : "Personel (Kısıtlı Yetki)";
}

public interface IAuthProvider
{
    bool IsDemoMode { get; }
    string? DemoAdminPassword { get; }
    string? DemoStaffPassword { get; }
    UserSession Authenticate(string? userName, string? password);
}

public sealed class EphemeralAccountProvider : IAuthProvider
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100_000;

    private readonly Dictionary<string, (byte[] Salt, byte[] Hash, PharmacyRole Role)> accounts =
        new(StringComparer.OrdinalIgnoreCase);

    public bool IsDemoMode { get; }
    public string? DemoAdminPassword { get; }
    public string? DemoStaffPassword { get; }

    public EphemeralAccountProvider()
    {
        var adminEnv = Environment.GetEnvironmentVariable("ECZANE_ADMIN_PASSWORD");
        var staffEnv = Environment.GetEnvironmentVariable("ECZANE_STAFF_PASSWORD");

        if (!string.IsNullOrWhiteSpace(adminEnv) && adminEnv.Length >= 16)
        {
            IsDemoMode = false;
            Register("eczaci", adminEnv, PharmacyRole.Eczaci);
            if (!string.IsNullOrWhiteSpace(staffEnv) && staffEnv.Length >= 16 && staffEnv != adminEnv)
                Register("personel", staffEnv, PharmacyRole.Personel);
            return;
        }

        IsDemoMode = true;
        DemoAdminPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        DemoStaffPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        Register("eczaci", DemoAdminPassword, PharmacyRole.Eczaci);
        Register("personel", DemoStaffPassword, PharmacyRole.Personel);
    }

    public UserSession Authenticate(string? userName, string? password)
    {
        var cleanName = (userName ?? string.Empty).Trim().ToLowerInvariant();
        var cleanPassword = password ?? string.Empty;

        var exists = accounts.TryGetValue(cleanName, out var record);
        var fallback = accounts["eczaci"];
        var salt = exists ? record.Salt : fallback.Salt;
        var expectedHash = exists ? record.Hash : fallback.Hash;

        var candidateHash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(cleanPassword),
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        var matched = CryptographicOperations.FixedTimeEquals(candidateHash, expectedHash) && exists;
        if (!matched)
            throw new RuleException("Kullanıcı adı veya parola geçersiz.");

        return new UserSession(cleanName, record.Role);
    }

    private void Register(string userName, string password, PharmacyRole role)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);
        accounts[userName] = (salt, hash, role);
    }
}
