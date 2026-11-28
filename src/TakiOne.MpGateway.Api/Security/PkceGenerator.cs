using System.Security.Cryptography;
using System.Text;

namespace TakiOne.MpGateway.Api.Security;

public sealed record PkceArtifacts(
    string State,
    string CodeVerifier,
    string CodeChallenge,
    string CodeChallengeMethod);

/// <summary>
/// Generador RFC 7636 para OAuth 2.0 Authorization Code + PKCE (S256) y state anti-CSRF.
/// </summary>
public static class PkceGenerator
{
    public const string MethodS256 = "S256";

    public static PkceArtifacts Generate()
    {
        // 32 bytes -> 64 caracteres hex exactos (256 bits de entropía para [mp].[OAuthSesiones].[StateToken] CHAR(64))
        var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

        // 64 bytes -> 86 caracteres Base64URL (RFC 7636 exige entre 43 y 128 caracteres del alfabeto [A-Za-z0-9-_])
        var codeVerifier = Base64UrlEncode(RandomNumberGenerator.GetBytes(64));
        var codeChallenge = ComputeS256Challenge(codeVerifier);

        return new PkceArtifacts(state, codeVerifier, codeChallenge, MethodS256);
    }

    public static string ComputeS256Challenge(string codeVerifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codeVerifier);
        if (codeVerifier.Length is < 43 or > 128)
            throw new ArgumentOutOfRangeException(nameof(codeVerifier), "RFC 7636 requiere longitud de code_verifier entre 43 y 128 caracteres.");

        var digest = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        return Base64UrlEncode(digest);
    }

    public static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
