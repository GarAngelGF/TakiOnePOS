namespace TakiOne.MpGateway.Api.Contracts;

public sealed record GatewayResult<T>(bool Success, T? Data, string? ErrorCode = null, string? ErrorMessage = null)
{
    public static GatewayResult<T> Ok(T data) => new(true, data);
    public static GatewayResult<T> Fail(string code, string message) => new(false, default, code, message);
}

// ===== OAuth 2.0 + PKCE =====
public sealed record StartOAuthRequest(
    int NegocioId,
    int SucursalId,
    int UsuarioId,
    string? EquipoOrigen = null);

public sealed record StartOAuthResponse(
    Guid SessionId,
    string AuthorizationUrl,
    DateTime ExpiresAtUtc);

public sealed record OAuthSessionStatusResponse(
    Guid SessionId,
    string Estado,
    long? MpUserId,
    string? CodigoError,
    string? MensajeError,
    DateTime ExpiresAtUtc,
    DateTime? CompletedAtUtc);

public sealed record OAuthCallbackOutcome(
    bool Success,
    Guid? SessionId,
    long? MpUserId,
    string? ErrorCode,
    string? ErrorMessage);

public sealed record LinkedAccountStatusResponse(
    bool Vinculada,
    long? MpUserId,
    string? CorreoCuentaMp,
    string? NombreTitularMp,
    string? SiteId,
    bool LiveMode,
    string? EstadoVinculacion,
    DateTime? FechaAutorizacionUtc,
    DateTime? TokenExpiraEnUtc,
    DateTime? RefreshTokenExpiraEnUtc,
    DateTime? UltimoRefreshUtc,
    int IntentosRefreshFallidos,
    string? UltimoErrorRefresh);

public sealed record RefreshAccountRequest(int NegocioId, int UsuarioId, bool Force = true);
public sealed record RevokeAccountRequest(int NegocioId, int UsuarioId);

// ===== Stores & POS =====
public sealed record CreateOrLinkStoreRequest(
    int NegocioId,
    int SucursalId,
    int UsuarioId,
    string? ExistingStoreIdMp,
    string? Nombre,
    string? StreetNumber,
    string? StreetName,
    string? CityName,
    string? StateName,
    double? Latitude = null,
    double? Longitude = null,
    string? Reference = null);

public sealed record StoreDto(
    string StoreIdMp,
    string ExternalStoreId,
    string Nombre,
    int? SucursalIdLocal,
    bool VinculadaEnLocal);

public sealed record CreateOrLinkPosRequest(
    int NegocioId,
    int SucursalId,
    int CajaId,
    int UsuarioId,
    string StoreIdMp,
    string? ExistingPosIdMp,
    string? Nombre,
    bool FixedAmount = false,
    int? Category = null);

public sealed record PosDto(
    string PosIdMp,
    string StoreIdMp,
    string ExternalPosId,
    string Nombre,
    int? CajaIdLocal,
    string? QrData,
    string? QrImageUrl,
    bool VinculadaEnLocal);

// ===== Terminals & Operating Mode =====
public sealed record TerminalDto(
    string DeviceId,
    long MpUserId,
    string? StoreIdMp,
    string? PosIdMp,
    string? ExternalPosId,
    int? SucursalId,
    int? CajaId,
    string AliasTerminal,
    string ModoOperacion,
    string EstadoOnboarding,
    bool Activo,
    DateTime UltimaVerificacionUtc);

public sealed record AssignTerminalRequest(
    int NegocioId,
    int SucursalId,
    int CajaId,
    int UsuarioId,
    string? AliasTerminal = null);

public sealed record UpdateOperatingModeRequest(
    int NegocioId,
    int UsuarioId,
    string OperatingMode);

// ===== Orders API (/v1/orders) =====
public sealed record CreatePointOrderRequest(
    int CajaId,
    int UsuarioId,
    string OrigenTipo,
    decimal Monto,
    string Descripcion,
    long? PagoVentaId = null,
    long? AbonoPedidoId = null,
    string? ReferenciaExterna = null,
    string? PrintOnTerminal = null);

public sealed record PointOrderResultDto(
    Guid IntencionPagoId,
    string? MpOrderId,
    string? MpOrderPaymentId,
    long? MpPaymentId,
    string Estado,
    string? TipoTarjeta,
    string? Ultimos4Digitos,
    string ApiVersion);

public sealed record CancelPointOrderRequest(int UsuarioId);
