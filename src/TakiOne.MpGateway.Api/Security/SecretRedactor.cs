using System.Text.RegularExpressions;

namespace TakiOne.MpGateway.Api.Security;

/// <summary>
/// Sanitiza mensajes, URLs y excepciones antes de escribir en logs o auditoría para impedir fugas de secretos.
/// </summary>
public static partial class SecretRedactor
{
    public static string Redact(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        var text = BearerRegex().Replace(input, "Bearer [REDACTED]");
        text = MpTokenPrefixRegex().Replace(text, "[REDACTED_MP_TOKEN]");
        text = JsonSecretFieldRegex().Replace(text, "$1\"[REDACTED]\"");
        text = QuerySecretRegex().Replace(text, "$1=[REDACTED]");
        return text;
    }

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.IgnoreCase)]
    private static partial Regex BearerRegex();

    [GeneratedRegex(@"\b(?:APP_USR|TEST|TG)-[A-Za-z0-9\-_]{8,}\b", RegexOptions.IgnoreCase)]
    private static partial Regex MpTokenPrefixRegex();

    [GeneratedRegex(@"(""(?:access_token|refresh_token|client_secret|code_verifier|authorization_code|code)""\s*:\s*)""[^""]*""", RegexOptions.IgnoreCase)]
    private static partial Regex JsonSecretFieldRegex();

    [GeneratedRegex(@"([?&](?:code|client_secret|access_token|refresh_token|code_verifier))=([^&\s""']+)", RegexOptions.IgnoreCase)]
    private static partial Regex QuerySecretRegex();
}
