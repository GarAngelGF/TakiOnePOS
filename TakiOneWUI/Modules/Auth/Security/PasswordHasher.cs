using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace TakiOneWUI.Modules.Auth.Security;

/// <summary>
/// Hashing seguro PBKDF2-HMAC-SHA512 con salt criptográfico aleatorio de 128 bits
/// y comparación en tiempo constante (sin dependencias externas).
/// </summary>
public sealed partial class PasswordHasher : IPasswordHasher
{
    private const string Prefix = "PBKDF2-SHA512";
    private const int SaltSizeBytes = 16;
    private const int HashSizeBytes = 32;
    private const int DefaultIterations = 100_000;

    public string HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        return HashSecret(password);
    }

    public bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(storedHash))
            return false;

        return VerifySecret(password, storedHash);
    }

    public string HashPin(string pin)
    {
        if (!IsValidPinFormat(pin))
            throw new ArgumentException("El PIN debe contener únicamente de 4 a 8 dígitos numéricos.", nameof(pin));

        return HashSecret(pin);
    }

    public bool VerifyPin(string pin, string storedHash)
    {
        if (!IsValidPinFormat(pin) || string.IsNullOrWhiteSpace(storedHash))
            return false;

        return VerifySecret(pin, storedHash);
    }

    public bool IsValidPinFormat(string? pin)
    {
        if (string.IsNullOrEmpty(pin) || pin.Length < 4 || pin.Length > 8)
            return false;

        foreach (var ch in pin)
        {
            if (ch < '0' || ch > '9')
                return false;
        }

        return true;
    }

    public bool IsValidPasswordStrength(string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            return false;

        var hasLetter = false;
        var hasDigit = false;
        foreach (var ch in password)
        {
            if (char.IsLetter(ch)) hasLetter = true;
            if (char.IsDigit(ch)) hasDigit = true;
        }

        return hasLetter && hasDigit;
    }

    public bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        var trimmed = email.Trim();
        return trimmed.Length <= 150 && EmailRegex().IsMatch(trimmed);
    }

    public bool IsValidHexColor(string? colorHex)
    {
        if (string.IsNullOrWhiteSpace(colorHex))
            return false;

        return HexColorRegex().IsMatch(colorHex.Trim());
    }

    private static string HashSecret(string secret)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            secret,
            salt,
            DefaultIterations,
            HashAlgorithmName.SHA512,
            HashSizeBytes);

        return $"{Prefix}${DefaultIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    private static bool VerifySecret(string secret, string storedHash)
    {
        var parts = storedHash.Split('$');
        if (parts.Length != 4 || !string.Equals(parts[0], Prefix, StringComparison.Ordinal))
            return false;

        if (!int.TryParse(parts[1], out var iterations) || iterations < 10_000)
            return false;

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expectedHash = Convert.FromBase64String(parts[3]);

            var actualHash = Rfc2898DeriveBytes.Pbkdf2(
                secret,
                salt,
                iterations,
                HashAlgorithmName.SHA512,
                expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex HexColorRegex();
}
