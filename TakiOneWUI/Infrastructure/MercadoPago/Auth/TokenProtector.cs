using System.Security.Cryptography;
using System.Text;

namespace TakiOneWUI.Infrastructure.MercadoPago.Auth;

/// <summary>
/// Cifrado local con Windows DPAPI (CurrentUser) para proteger AccessToken, RefreshToken y CodeVerifier en SQL Server.
/// </summary>
public sealed class TokenProtector
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("TakiOnePOS.MercadoPago.DPAPI.v1");

    public byte[] Protect(string plainText)
    {
        ArgumentException.ThrowIfNullOrEmpty(plainText);
        var data = Encoding.UTF8.GetBytes(plainText);
        return ProtectedData.Protect(data, Entropy, DataProtectionScope.CurrentUser);
    }

    public string Unprotect(byte[] cipherBytes)
    {
        ArgumentNullException.ThrowIfNull(cipherBytes);
        if (cipherBytes.Length == 0)
            throw new ArgumentException("Los bytes cifrados no pueden estar vacíos.", nameof(cipherBytes));

        var data = ProtectedData.Unprotect(cipherBytes, Entropy, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(data);
    }
}
