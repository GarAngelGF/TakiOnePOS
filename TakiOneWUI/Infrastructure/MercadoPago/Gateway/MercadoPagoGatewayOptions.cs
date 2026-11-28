namespace TakiOneWUI.Infrastructure.MercadoPago.Gateway;

/// <summary>
/// Configuración no secreta del cliente desktop TakiOneWUI hacia el backend confidencial TakiOne.MpGateway.Api.
/// ClientSecret jamás existe en este cliente.
/// </summary>
public sealed record MercadoPagoGatewayOptions(
    string BaseUrl = "https://localhost:7145",
    string? GatewayApiKey = null);
