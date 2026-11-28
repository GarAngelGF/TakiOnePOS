using System.Net.Http.Json;
using System.Text.Json;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Infrastructure.MercadoPago.Gateway;

public sealed record GatewayEnvelope<T>(bool Success, T? Data, string? ErrorCode, string? ErrorMessage);

public sealed record StartOAuthDto(Guid SessionId, string AuthorizationUrl, DateTime ExpiresAtUtc);

public sealed record OAuthSessionStatusDto(
    Guid SessionId,
    string Estado,
    long? MpUserId,
    string? CodigoError,
    string? MensajeError,
    DateTime ExpiresAtUtc,
    DateTime? CompletedAtUtc);

public sealed record LinkedAccountStatusDto(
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

public sealed record MpStoreDto(
    string StoreIdMp,
    string ExternalStoreId,
    string Nombre,
    int? SucursalIdLocal,
    bool VinculadaEnLocal);

public sealed record MpPosDto(
    string PosIdMp,
    string StoreIdMp,
    string ExternalPosId,
    string Nombre,
    int? CajaIdLocal,
    string? QrData,
    string? QrImageUrl,
    bool VinculadaEnLocal);

public sealed record MpTerminalDto(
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

public sealed record MpPointOrderDto(
    Guid IntencionPagoId,
    string? MpOrderId,
    string? MpOrderPaymentId,
    long? MpPaymentId,
    string Estado,
    string? TipoTarjeta,
    string? Ultimos4Digitos,
    string ApiVersion);

/// <summary>
/// Cliente HTTP hacia TakiOne.MpGateway.Api (backend confidencial local por tienda o remoto HTTPS).
/// TakiOneWUI jamás accede a ClientSecret ni intercambia tokens directamente con Mercado Pago.
/// </summary>
public sealed class MercadoPagoGatewayClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly MercadoPagoGatewayOptions _options;
    private readonly ResiliencePipeline _resilience;

    public MercadoPagoGatewayClient(
        MercadoPagoGatewayOptions options,
        HttpClient? httpClient = null,
        ResiliencePipeline? resilience = null)
    {
        _options = options;
        _resilience = resilience ?? new ResiliencePipeline();

        if (httpClient is not null)
        {
            _http = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(2)
            };
            _http = new HttpClient(handler)
            {
                BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/"),
                Timeout = TimeSpan.FromSeconds(20)
            };
            _ownsHttpClient = true;
        }
    }

    public Task<Result<StartOAuthDto>> StartOAuthAsync(
        int negocioId, int sucursalId, int usuarioId, string? equipoOrigen, CancellationToken ct = default) =>
        SendAsync<StartOAuthDto>(HttpMethod.Post, "api/mp/oauth/start", new
        {
            negocioId,
            sucursalId,
            usuarioId,
            equipoOrigen
        }, ct);

    public Task<Result<OAuthSessionStatusDto>> GetOAuthSessionStatusAsync(
        Guid sessionId, int negocioId, CancellationToken ct = default) =>
        SendAsync<OAuthSessionStatusDto>(HttpMethod.Get, $"api/mp/oauth/sessions/{sessionId:D}/status?negocioId={negocioId}", null, ct);

    public Task<Result<LinkedAccountStatusDto>> GetLinkedAccountStatusAsync(
        int negocioId, CancellationToken ct = default) =>
        SendAsync<LinkedAccountStatusDto>(HttpMethod.Get, $"api/mp/oauth/account?negocioId={negocioId}", null, ct);

    public Task<Result<LinkedAccountStatusDto>> ForceRefreshAccountAsync(
        int negocioId, int usuarioId, CancellationToken ct = default) =>
        SendAsync<LinkedAccountStatusDto>(HttpMethod.Post, "api/mp/oauth/refresh", new
        {
            negocioId,
            usuarioId,
            force = true
        }, ct);

    public Task<Result<bool>> RevokeAccountAsync(
        int negocioId, int usuarioId, CancellationToken ct = default) =>
        SendAsync<bool>(HttpMethod.Post, "api/mp/oauth/revoke", new
        {
            negocioId,
            usuarioId
        }, ct);

    public Task<Result<List<MpStoreDto>>> ListStoresAsync(int negocioId, CancellationToken ct = default) =>
        SendAsync<List<MpStoreDto>>(HttpMethod.Get, $"api/mp/stores?negocioId={negocioId}", null, ct);

    public Task<Result<MpStoreDto>> CreateOrLinkStoreAsync(
        int negocioId, int sucursalId, int usuarioId,
        string? existingStoreIdMp, string? nombre,
        string? streetNumber, string? streetName, string? cityName, string? stateName,
        CancellationToken ct = default) =>
        SendAsync<MpStoreDto>(HttpMethod.Post, "api/mp/stores", new
        {
            negocioId,
            sucursalId,
            usuarioId,
            existingStoreIdMp,
            nombre,
            streetNumber,
            streetName,
            cityName,
            stateName
        }, ct);

    public Task<Result<List<MpPosDto>>> ListPosAsync(int negocioId, string? storeIdMp = null, CancellationToken ct = default)
    {
        var path = $"api/mp/pos?negocioId={negocioId}";
        if (!string.IsNullOrWhiteSpace(storeIdMp))
            path += $"&storeIdMp={Uri.EscapeDataString(storeIdMp.Trim())}";
        return SendAsync<List<MpPosDto>>(HttpMethod.Get, path, null, ct);
    }

    public Task<Result<MpPosDto>> CreateOrLinkPosAsync(
        int negocioId, int sucursalId, int cajaId, int usuarioId,
        string storeIdMp, string? existingPosIdMp, string? nombre, bool fixedAmount = false,
        CancellationToken ct = default) =>
        SendAsync<MpPosDto>(HttpMethod.Post, "api/mp/pos", new
        {
            negocioId,
            sucursalId,
            cajaId,
            usuarioId,
            storeIdMp,
            existingPosIdMp,
            nombre,
            fixedAmount
        }, ct);

    public Task<Result<List<MpTerminalDto>>> DiscoverTerminalsAsync(
        int negocioId, int sucursalId, int usuarioId, string? storeIdMp = null, string? posIdMp = null,
        CancellationToken ct = default)
    {
        var path = $"api/mp/terminals?negocioId={negocioId}&sucursalId={sucursalId}&usuarioId={usuarioId}";
        if (!string.IsNullOrWhiteSpace(storeIdMp)) path += $"&storeIdMp={Uri.EscapeDataString(storeIdMp.Trim())}";
        if (!string.IsNullOrWhiteSpace(posIdMp)) path += $"&posIdMp={Uri.EscapeDataString(posIdMp.Trim())}";
        return SendAsync<List<MpTerminalDto>>(HttpMethod.Get, path, null, ct);
    }

    public Task<Result<MpTerminalDto>> AssignTerminalToCajaAsync(
        string deviceId, int negocioId, int sucursalId, int cajaId, int usuarioId, string? aliasTerminal = null,
        CancellationToken ct = default) =>
        SendAsync<MpTerminalDto>(HttpMethod.Post, $"api/mp/terminals/{Uri.EscapeDataString(deviceId)}/assign", new
        {
            negocioId,
            sucursalId,
            cajaId,
            usuarioId,
            aliasTerminal
        }, ct);

    public Task<Result<MpTerminalDto>> UpdateOperatingModeAsync(
        string deviceId, int negocioId, int usuarioId, string operatingMode,
        CancellationToken ct = default) =>
        SendAsync<MpTerminalDto>(HttpMethod.Patch, $"api/mp/terminals/{Uri.EscapeDataString(deviceId)}/operating-mode", new
        {
            negocioId,
            usuarioId,
            operatingMode
        }, ct);

    public Task<Result<MpPointOrderDto>> CreatePointOrderAsync(
        int cajaId, int usuarioId, string origenTipo, decimal monto, string descripcion,
        long? pagoVentaId, long? abonoPedidoId, string? referenciaExterna, string? printOnTerminal = null,
        CancellationToken ct = default) =>
        SendAsync<MpPointOrderDto>(HttpMethod.Post, "api/mp/orders", new
        {
            cajaId,
            usuarioId,
            origenTipo,
            monto,
            descripcion,
            pagoVentaId,
            abonoPedidoId,
            referenciaExterna,
            printOnTerminal
        }, ct);

    public Task<Result<MpPointOrderDto>> GetPointOrderStatusAsync(Guid intencionPagoId, CancellationToken ct = default) =>
        SendAsync<MpPointOrderDto>(HttpMethod.Get, $"api/mp/orders/{intencionPagoId:D}", null, ct);

    public Task<Result<MpPointOrderDto>> CancelPointOrderAsync(Guid intencionPagoId, int usuarioId, CancellationToken ct = default) =>
        SendAsync<MpPointOrderDto>(HttpMethod.Post, $"api/mp/orders/{intencionPagoId:D}/cancel", new { usuarioId }, ct);

    private async Task<Result<T>> SendAsync<T>(HttpMethod method, string relativePath, object? payload, CancellationToken ct)
    {
        var exec = await _resilience.ExecuteAsync(async token =>
        {
            using var req = new HttpRequestMessage(method, relativePath);
            if (!string.IsNullOrWhiteSpace(_options.GatewayApiKey))
                req.Headers.Add("X-TakiOne-Gateway-Key", _options.GatewayApiKey);

            if (payload is not null)
                req.Content = JsonContent.Create(payload);

            using var resp = await _http.SendAsync(req, token).ConfigureAwait(false);
            GatewayEnvelope<T>? envelope = null;
            try
            {
                envelope = await resp.Content.ReadFromJsonAsync<GatewayEnvelope<T>>(JsonOptions, token).ConfigureAwait(false);
            }
            catch
            {
                // Respuesta no-JSON del servidor
            }

            if (envelope is not null)
                return envelope;

            if (!resp.IsSuccessStatusCode)
            {
                return new GatewayEnvelope<T>(false, default, $"GATEWAY_HTTP_{(int)resp.StatusCode}",
                    $"El backend TakiOne.MpGateway.Api respondió HTTP {(int)resp.StatusCode}.");
            }

            return new GatewayEnvelope<T>(false, default, ErrorCodes.ExternalServiceUnavailable, "Respuesta vacía de TakiOne.MpGateway.Api.");
        }, ErrorCodes.PaymentTerminalUnavailable, ct).ConfigureAwait(false);

        if (exec.IsFailure)
            return Result.Fail<T>(exec.ErrorCode!, $"No se pudo comunicar con TakiOne.MpGateway.Api ({_options.BaseUrl}): {exec.ErrorMessage}");

        var env = exec.Value!;
        return env.Success && env.Data is not null
            ? Result.Ok(env.Data)
            : Result.Fail<T>(env.ErrorCode ?? ErrorCodes.ExternalServiceUnavailable, env.ErrorMessage ?? "Error en TakiOne.MpGateway.Api.");
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
            _http.Dispose();
    }
}
