namespace TakiOne.MpGateway.Api.Options;

/// <summary>
/// Configuración confidencial del servidor BFF para Mercado Pago (México / MLM).
/// ClientSecret y EncryptionMasterKeyBase64 deben provenir de UserSecrets, variables de entorno o Key Vault;
/// nunca deben viajar ni almacenarse en el cliente de escritorio TakiOneWUI.
/// </summary>
public sealed class MercadoPagoServerOptions
{
    public const string SectionName = "MercadoPago";

    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = string.Empty;
    public string AuthBaseUrl { get; set; } = "https://auth.mercadopago.com.mx/authorization";
    public string ApiBaseUrl { get; set; } = "https://api.mercadopago.com";
    public string SiteIdDefault { get; set; } = "MLM";
    public string DesktopReturnScheme { get; set; } = "takione://mp/oauth-done";
    public int SessionTtlMinutes { get; set; } = 10;
    public int RefreshSkewMinutes { get; set; } = 60;
    public string DefaultPrintOnTerminal { get; set; } = "seller_ticket";
    public string OrderExpirationTime { get; set; } = "PT16M";
    public string GatewayApiKey { get; set; } = string.Empty;
    public string EncryptionKeyVersion { get; set; } = "v1";
    public string EncryptionMasterKeyBase64 { get; set; } = string.Empty;

    public (bool IsValid, string? ErrorMessage) ValidateForOAuth()
    {
        if (string.IsNullOrWhiteSpace(ClientId))
            return (false, "MercadoPago:ClientId no está configurado en el servidor (UserSecrets o variable de entorno).");

        if (string.IsNullOrWhiteSpace(ClientSecret))
            return (false, "MercadoPago:ClientSecret no está configurado en el servidor (UserSecrets o variable de entorno).");

        if (string.IsNullOrWhiteSpace(RedirectUri) ||
            !Uri.TryCreate(RedirectUri, UriKind.Absolute, out var redirect) ||
            !string.Equals(redirect.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return (false, "MercadoPago:RedirectUri debe ser una URL absoluta HTTPS exactamente igual a la registrada en Mercado Pago Developers.");
        }

        if (string.IsNullOrWhiteSpace(AuthBaseUrl) || !Uri.TryCreate(AuthBaseUrl, UriKind.Absolute, out _))
            return (false, "MercadoPago:AuthBaseUrl no es una URL válida.");

        if (SessionTtlMinutes is < 2 or > 15)
            return (false, "MercadoPago:SessionTtlMinutes debe estar entre 2 y 15 minutos.");

        return (true, null);
    }
}
