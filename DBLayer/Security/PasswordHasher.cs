using System.Security.Cryptography;
using System.Text;

namespace DBLayer.Security;

/// <summary>
/// Salted PBKDF2 (HMAC-SHA256) password hashing using only the .NET base library.
/// Stored format: <c>pbkdf2$&lt;iterations&gt;$&lt;salt base64&gt;$&lt;hash base64&gt;</c> (≈ 90 chars, fits pass_master.password_text).
/// Old rows that still hold a plain-text password keep working and are re-hashed on the next successful login.
/// </summary>
public static class PasswordHasher
{
    private const string Prefix = "pbkdf2";
    private const int Iterations = 100_000;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    public static string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashBytes);
        return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool IsHashed(string? stored) => stored is not null && stored.StartsWith(Prefix + "$", StringComparison.Ordinal);

    /// <summary>Checks a password against a stored value. Comparison is constant-time in both the hashed and the legacy case.</summary>
    public static bool Verify(string password, string? stored)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(stored)) return false;

        if (!IsHashed(stored))
        {
            // legacy plain-text row
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(password), Encoding.UTF8.GetBytes(stored));
        }

        var parts = stored.Split('$');
        if (parts.Length != 4 || !int.TryParse(parts[1], out var iterations) || iterations < 1) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>True when a stored value should be replaced by a fresh hash (plain text or weaker settings).</summary>
    public static bool NeedsRehash(string stored) =>
        !IsHashed(stored) || stored.Split('$') is not [_, var it, _, _] || !int.TryParse(it, out var n) || n < Iterations;
}
