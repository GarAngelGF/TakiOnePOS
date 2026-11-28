using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TakiOne.MpGateway.Api.Contracts;
using TakiOne.MpGateway.Api.Data;
using TakiOne.MpGateway.Api.Options;
using TakiOne.MpGateway.Api.Security;

namespace TakiOne.MpGateway.Api.Services;

/// <summary>
/// Servicio confidencial de servidor para OAuth 2.0 Authorization Code + PKCE (S256),
/// validación exacta de state y redirect_uri, persistencia cifrada AES-256-GCM y refresh token single-flight.
/// </summary>
public sealed class MercadoPagoOAuthService
{
    public const string HttpClientName = "MercadoPagoOAuth";

    private static readonly ConcurrentDictionary<long, SemaphoreSlim> RefreshLocks = new();

    private readonly IDbContextFactory<MpGatewayDbContext> _dbFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ISecretCipher _cipher;
    private readonly MercadoPagoServerOptions _options;
    private readonly ILogger<MercadoPagoOAuthService> _logger;

    public MercadoPagoOAuthService(
        IDbContextFactory<MpGatewayDbContext> dbFactory,
        IHttpClientFactory httpClientFactory,
        ISecretCipher cipher,
        MercadoPagoServerOptions options,
        ILogger<MercadoPagoOAuthService> logger)
    {
        _dbFactory = dbFactory;
        _httpClientFactory = httpClientFactory;
        _cipher = cipher;
        _options = options;
        _logger = logger;
    }

    public async Task<GatewayResult<StartOAuthResponse>> StartOAuthAsync(
        StartOAuthRequest request,
        CancellationToken ct = default)
    {
        var (isValid, validationError) = _options.ValidateForOAuth();
        if (!isValid)
            return GatewayResult<StartOAuthResponse>.Fail("MP_SERVER_CONFIG_ERROR", validationError!);

        if (request.NegocioId <= 0 || request.SucursalId <= 0 || request.UsuarioId <= 0)
            return GatewayResult<StartOAuthResponse>.Fail("VALIDATION_ERROR", "NegocioId, SucursalId y UsuarioId son obligatorios.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);

        var adminOk = await db.Usuarios
            .AsNoTracking()
            .AnyAsync(u => u.UsuarioId == request.UsuarioId
                        && u.NegocioId == request.NegocioId
                        && u.Activo
                        && u.RolCodigo == "ADMIN", ct)
            .ConfigureAwait(false);

        if (!adminOk)
            return GatewayResult<StartOAuthResponse>.Fail("FORBIDDEN", "Solo un usuario ADMIN activo del negocio puede vincular Mercado Pago.");

        var sucursalOk = await db.Sucursales
            .AsNoTracking()
            .AnyAsync(s => s.SucursalId == request.SucursalId && s.NegocioId == request.NegocioId && s.Activo, ct)
            .ConfigureAwait(false);

        if (!sucursalOk)
            return GatewayResult<StartOAuthResponse>.Fail("NOT_FOUND", "Sucursal no encontrada o inactiva para el negocio.");

        var pkce = PkceGenerator.Generate();
        var encryptedVerifier = _cipher.Encrypt(pkce.CodeVerifier);
        var now = DateTime.UtcNow;
        var expiresAt = now.AddMinutes(_options.SessionTtlMinutes);
        var sessionId = Guid.NewGuid();

        db.OAuthSesiones.Add(new MpOAuthSesion
        {
            StateToken = pkce.State,
            SessionId = sessionId,
            NegocioId = request.NegocioId,
            SucursalId = request.SucursalId,
            UsuarioId = request.UsuarioId,
            RedirectUri = _options.RedirectUri,
            CodeVerifierCifrado = encryptedVerifier.CipherText,
            AlgoritmoCifrado = encryptedVerifier.Algorithm,
            KeyVersion = encryptedVerifier.KeyVersion,
            EquipoOrigen = Truncate(request.EquipoOrigen, 100),
            Estado = "PENDIENTE",
            FechaCreacionUtc = now,
            FechaExpiracionUtc = expiresAt
        });

        db.AuditoriaEventos.Add(BuildAudit(
            request.NegocioId, request.SucursalId, request.UsuarioId, null, null,
            "OAUTH_INICIADO", "OK", null,
            JsonSerializer.Serialize(new { sessionId, site = _options.SiteIdDefault, pkce = pkce.CodeChallengeMethod }),
            request.EquipoOrigen));

        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        var authUrl = $"{_options.AuthBaseUrl}?client_id={Uri.EscapeDataString(_options.ClientId)}" +
                      $"&response_type=code&platform_id=mp&state={Uri.EscapeDataString(pkce.State)}" +
                      $"&redirect_uri={Uri.EscapeDataString(_options.RedirectUri)}" +
                      $"&code_challenge={Uri.EscapeDataString(pkce.CodeChallenge)}" +
                      $"&code_challenge_method={PkceGenerator.MethodS256}";

        _logger.LogInformation("Sesión OAuth PKCE creada. SessionId={SessionId} NegocioId={NegocioId}", sessionId, request.NegocioId);
        return GatewayResult<StartOAuthResponse>.Ok(new StartOAuthResponse(sessionId, authUrl, expiresAt));
    }

    public async Task<OAuthCallbackOutcome> HandleCallbackAsync(
        string? state,
        string? code,
        string? error,
        string? errorDescription,
        string? callerIp = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(state) || state.Length != 64)
            return new OAuthCallbackOutcome(false, null, null, "INVALID_STATE", "El parámetro state es inválido o está ausente.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var now = DateTime.UtcNow;

        MpOAuthSesion? sesion;
        bool claimed;

        if (db.Database.IsRelational())
        {
            var rows = await db.OAuthSesiones
                .Where(s => s.StateToken == state && s.Estado == "PENDIENTE" && s.FechaExpiracionUtc > now)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.Estado, "PROCESANDO"), ct)
                .ConfigureAwait(false);
            claimed = rows == 1;
            sesion = await db.OAuthSesiones.FirstOrDefaultAsync(s => s.StateToken == state, ct).ConfigureAwait(false);
        }
        else
        {
            sesion = await db.OAuthSesiones.FirstOrDefaultAsync(s => s.StateToken == state, ct).ConfigureAwait(false);
            claimed = sesion is not null && sesion.Estado == "PENDIENTE" && sesion.FechaExpiracionUtc > now;
            if (claimed)
            {
                sesion!.Estado = "PROCESANDO";
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
            }
        }

        if (sesion is null)
            return new OAuthCallbackOutcome(false, null, null, "STATE_NOT_FOUND", "No existe una sesión OAuth válida para el state recibido.");

        if (!claimed)
        {
            if (sesion.Estado == "PENDIENTE" && sesion.FechaExpiracionUtc <= now)
            {
                sesion.Estado = "EXPIRADA";
                sesion.CodigoError = "SESSION_EXPIRED";
                sesion.MensajeError = "La sesión OAuth expiró antes de recibir el callback.";
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
            }

            return new OAuthCallbackOutcome(false, sesion.SessionId, sesion.MpUserIdResultado, "STATE_EXPIRED_OR_USED", "La sesión OAuth expiró o ya fue procesada.");
        }

        if (!string.IsNullOrWhiteSpace(error) || string.IsNullOrWhiteSpace(code))
        {
            var canceled = string.Equals(error, "access_denied", StringComparison.OrdinalIgnoreCase);
            sesion.Estado = canceled ? "CANCELADA" : "ERROR";
            sesion.CodigoError = Truncate(error ?? "MISSING_CODE", 60);
            sesion.MensajeError = Truncate(
                canceled
                    ? "Autorización cancelada por el vendedor en Mercado Pago."
                    : SecretRedactor.Redact(errorDescription ?? "Mercado Pago no devolvió código de autorización."),
                300);

            db.AuditoriaEventos.Add(BuildAudit(
                sesion.NegocioId, sesion.SucursalId, sesion.UsuarioId, null, null,
                "OAUTH_FALLIDO", "ERROR", sesion.CodigoError, null, callerIp));
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            return new OAuthCallbackOutcome(false, sesion.SessionId, null, sesion.CodigoError, sesion.MensajeError);
        }

        // Validación estricta de coincidencia exacta de redirect_uri (carácter por carácter)
        if (!string.Equals(sesion.RedirectUri, _options.RedirectUri, StringComparison.Ordinal))
        {
            sesion.Estado = "ERROR";
            sesion.CodigoError = "REDIRECT_URI_MISMATCH";
            sesion.MensajeError = "redirect_uri no coincide exactamente con la sesión autorizada.";
            db.AuditoriaEventos.Add(BuildAudit(
                sesion.NegocioId, sesion.SucursalId, sesion.UsuarioId, null, null,
                "OAUTH_FALLIDO", "BLOQUEADO", sesion.CodigoError, null, callerIp));
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            return new OAuthCallbackOutcome(false, sesion.SessionId, null, sesion.CodigoError, sesion.MensajeError);
        }

        try
        {
            var codeVerifier = _cipher.Decrypt(sesion.CodeVerifierCifrado, sesion.KeyVersion);
            var client = _httpClientFactory.CreateClient(HttpClientName);

            using var req = new HttpRequestMessage(HttpMethod.Post, $"{_options.ApiBaseUrl.TrimEnd('/')}/oauth/token");
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            req.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = _options.ClientId,
                ["client_secret"] = _options.ClientSecret,
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = sesion.RedirectUri,
                ["code_verifier"] = codeVerifier
            });

            using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                sesion.Estado = "ERROR";
                sesion.CodigoError = $"MP_OAUTH_HTTP_{(int)resp.StatusCode}";
                sesion.MensajeError = $"Mercado Pago rechazó el intercambio de token (HTTP {(int)resp.StatusCode}).";
                db.AuditoriaEventos.Add(BuildAudit(
                    sesion.NegocioId, sesion.SucursalId, sesion.UsuarioId, null, null,
                    "OAUTH_FALLIDO", "ERROR", sesion.CodigoError, null, callerIp));
                await db.SaveChangesAsync(ct).ConfigureAwait(false);

                _logger.LogWarning("Intercambio OAuth rechazado por Mercado Pago. SessionId={SessionId} StatusCode={StatusCode}",
                    sesion.SessionId, (int)resp.StatusCode);
                return new OAuthCallbackOutcome(false, sesion.SessionId, null, sesion.CodigoError, sesion.MensajeError);
            }

            var token = await resp.Content.ReadFromJsonAsync<MpTokenResponse>(cancellationToken: ct).ConfigureAwait(false);
            if (token is null || token.UserId <= 0 || string.IsNullOrWhiteSpace(token.AccessToken) || string.IsNullOrWhiteSpace(token.RefreshToken))
            {
                sesion.Estado = "ERROR";
                sesion.CodigoError = "INCOMPLETE_TOKEN_PAYLOAD";
                sesion.MensajeError = "La respuesta de Mercado Pago no incluyó access_token, refresh_token y user_id.";
                db.AuditoriaEventos.Add(BuildAudit(
                    sesion.NegocioId, sesion.SucursalId, sesion.UsuarioId, null, null,
                    "OAUTH_FALLIDO", "ERROR", sesion.CodigoError, null, callerIp));
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                return new OAuthCallbackOutcome(false, sesion.SessionId, null, sesion.CodigoError, sesion.MensajeError);
            }

            // Protección multi-tenant: evitar sobrescribir una cuenta activa de otro negocio
            var existente = await db.CuentasVinculadas
                .FirstOrDefaultAsync(c => c.MpUserId == token.UserId, ct)
                .ConfigureAwait(false);

            if (existente is not null && existente.NegocioId != sesion.NegocioId && existente.EstadoVinculacion == "ACTIVA")
            {
                sesion.Estado = "ERROR";
                sesion.CodigoError = "ACCOUNT_OWNED_BY_OTHER_TENANT";
                sesion.MensajeError = "Esta cuenta de Mercado Pago ya está activa en otro negocio.";
                db.AuditoriaEventos.Add(BuildAudit(
                    sesion.NegocioId, sesion.SucursalId, sesion.UsuarioId, token.UserId, null,
                    "OAUTH_FALLIDO", "BLOQUEADO", sesion.CodigoError, null, callerIp));
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                return new OAuthCallbackOutcome(false, sesion.SessionId, null, sesion.CodigoError, sesion.MensajeError);
            }

            // Si el negocio tenía otra cuenta MP activa distinta, marcarla como DESVINCULADA antes de activar la nueva
            var otrasActivas = await db.CuentasVinculadas
                .Where(c => c.NegocioId == sesion.NegocioId && c.MpUserId != token.UserId && c.EstadoVinculacion == "ACTIVA")
                .ToListAsync(ct)
                .ConfigureAwait(false);

            var completado = DateTime.UtcNow;
            foreach (var otra in otrasActivas)
            {
                otra.EstadoVinculacion = "DESVINCULADA";
                otra.FechaRevocacionUtc = completado;
            }

            var profile = await TryFetchUserProfileAsync(token.AccessToken, ct).ConfigureAwait(false);
            var encAccess = _cipher.Encrypt(token.AccessToken);
            var encRefresh = _cipher.Encrypt(token.RefreshToken);

            if (existente is null)
            {
                existente = new MpCuentaVinculada
                {
                    MpUserId = token.UserId,
                    NegocioId = sesion.NegocioId,
                    VinculadoPorUsuarioId = sesion.UsuarioId,
                    FechaVinculacionUtc = completado
                };
                db.CuentasVinculadas.Add(existente);
            }

            existente.NegocioId = sesion.NegocioId;
            existente.VinculadoPorUsuarioId = sesion.UsuarioId;
            existente.CorreoCuentaMp = Truncate(profile?.Email ?? existente.CorreoCuentaMp, 150);
            existente.NombreTitularMp = Truncate(profile?.DisplayName ?? existente.NombreTitularMp, 150);
            existente.SiteId = Truncate(profile?.SiteId ?? _options.SiteIdDefault, 10);
            existente.PublicKey = Truncate(token.PublicKey ?? existente.PublicKey, 120);
            existente.LiveMode = token.LiveMode;
            existente.AccessTokenCifrado = encAccess.CipherText;
            existente.RefreshTokenCifrado = encRefresh.CipherText;
            existente.AlgoritmoCifrado = encAccess.Algorithm;
            existente.KeyVersion = encAccess.KeyVersion;
            existente.TokenExpiraEnUtc = completado.AddSeconds(Math.Max(60, token.ExpiresIn));
            existente.RefreshTokenExpiraEnUtc = completado.AddDays(180);
            existente.ScopeAutorizado = Truncate(token.Scope, 250);
            existente.EstadoVinculacion = "ACTIVA";
            existente.FechaAutorizacionUtc = completado;
            existente.UltimoRefreshUtc = completado;
            existente.FechaRevocacionUtc = null;
            existente.IntentosRefreshFallidos = 0;
            existente.UltimoErrorRefresh = null;

            sesion.Estado = "COMPLETADA";
            sesion.MpUserIdResultado = token.UserId;
            sesion.FechaCompletadoUtc = completado;
            sesion.CodigoError = null;
            sesion.MensajeError = null;

            db.AuditoriaEventos.Add(BuildAudit(
                sesion.NegocioId, sesion.SucursalId, sesion.UsuarioId, token.UserId, null,
                "OAUTH_COMPLETADO", "OK", null,
                JsonSerializer.Serialize(new { sesion.SessionId, token.LiveMode, siteId = existente.SiteId }),
                callerIp));

            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            _logger.LogInformation("Vinculación OAuth MP completada. SessionId={SessionId} MpUserId={MpUserId} LiveMode={LiveMode}",
                sesion.SessionId, token.UserId, token.LiveMode);

            return new OAuthCallbackOutcome(true, sesion.SessionId, token.UserId, null, null);
        }
        catch (Exception ex)
        {
            sesion.Estado = "ERROR";
            sesion.CodigoError = "OAUTH_EXCHANGE_EXCEPTION";
            sesion.MensajeError = Truncate(SecretRedactor.Redact(ex.Message), 300);
            db.AuditoriaEventos.Add(BuildAudit(
                sesion.NegocioId, sesion.SucursalId, sesion.UsuarioId, null, null,
                "OAUTH_FALLIDO", "ERROR", sesion.CodigoError, null, callerIp));
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            _logger.LogError("Error inesperado en callback OAuth MP. SessionId={SessionId} Error={Error}",
                sesion.SessionId, SecretRedactor.Redact(ex.Message));
            return new OAuthCallbackOutcome(false, sesion.SessionId, null, sesion.CodigoError, "Error al completar la vinculación con Mercado Pago.");
        }
    }

    public async Task<GatewayResult<OAuthSessionStatusResponse>> GetSessionStatusAsync(
        Guid sessionId,
        int negocioId,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var sesion = await db.OAuthSesiones
            .FirstOrDefaultAsync(s => s.SessionId == sessionId && s.NegocioId == negocioId, ct)
            .ConfigureAwait(false);

        if (sesion is null)
            return GatewayResult<OAuthSessionStatusResponse>.Fail("NOT_FOUND", "Sesión OAuth no encontrada.");

        if (sesion.Estado == "PENDIENTE" && sesion.FechaExpiracionUtc <= DateTime.UtcNow)
        {
            sesion.Estado = "EXPIRADA";
            sesion.CodigoError = "SESSION_EXPIRED";
            sesion.MensajeError = "La sesión OAuth expiró.";
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        return GatewayResult<OAuthSessionStatusResponse>.Ok(new OAuthSessionStatusResponse(
            sesion.SessionId,
            sesion.Estado,
            sesion.MpUserIdResultado,
            sesion.CodigoError,
            sesion.MensajeError,
            sesion.FechaExpiracionUtc,
            sesion.FechaCompletadoUtc));
    }

    public async Task<GatewayResult<LinkedAccountStatusResponse>> GetLinkedAccountStatusAsync(
        int negocioId,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var cuenta = await db.CuentasVinculadas
            .AsNoTracking()
            .Where(c => c.NegocioId == negocioId && c.EstadoVinculacion != "DESVINCULADA")
            .OrderByDescending(c => c.EstadoVinculacion == "ACTIVA")
            .ThenByDescending(c => c.FechaAutorizacionUtc)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        if (cuenta is null)
        {
            return GatewayResult<LinkedAccountStatusResponse>.Ok(new LinkedAccountStatusResponse(
                false, null, null, null, null, false, null, null, null, null, null, 0, null));
        }

        return GatewayResult<LinkedAccountStatusResponse>.Ok(new LinkedAccountStatusResponse(
            cuenta.EstadoVinculacion == "ACTIVA",
            cuenta.MpUserId,
            cuenta.CorreoCuentaMp,
            cuenta.NombreTitularMp,
            cuenta.SiteId,
            cuenta.LiveMode,
            cuenta.EstadoVinculacion,
            cuenta.FechaAutorizacionUtc,
            cuenta.TokenExpiraEnUtc,
            cuenta.RefreshTokenExpiraEnUtc,
            cuenta.UltimoRefreshUtc,
            cuenta.IntentosRefreshFallidos,
            cuenta.UltimoErrorRefresh));
    }

    public async Task<GatewayResult<LinkedAccountStatusResponse>> ForceRefreshAccountAsync(
        RefreshAccountRequest request,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var cuenta = await db.CuentasVinculadas
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.NegocioId == request.NegocioId && c.EstadoVinculacion == "ACTIVA", ct)
            .ConfigureAwait(false);

        if (cuenta is null)
            return GatewayResult<LinkedAccountStatusResponse>.Fail("NOT_FOUND", "No existe una cuenta Mercado Pago activa para este negocio.");

        var tokenRes = await GetValidAccessTokenAsync(cuenta.MpUserId, request.Force, ct).ConfigureAwait(false);
        if (!tokenRes.Success)
            return GatewayResult<LinkedAccountStatusResponse>.Fail(tokenRes.ErrorCode!, tokenRes.ErrorMessage!);

        return await GetLinkedAccountStatusAsync(request.NegocioId, ct).ConfigureAwait(false);
    }

    public async Task<GatewayResult<bool>> RevokeAccountAsync(
        RevokeAccountRequest request,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var adminOk = await db.Usuarios
            .AsNoTracking()
            .AnyAsync(u => u.UsuarioId == request.UsuarioId && u.NegocioId == request.NegocioId && u.Activo && u.RolCodigo == "ADMIN", ct)
            .ConfigureAwait(false);

        if (!adminOk)
            return GatewayResult<bool>.Fail("FORBIDDEN", "Solo un ADMIN puede desvincular la cuenta Mercado Pago.");

        var cuenta = await db.CuentasVinculadas
            .FirstOrDefaultAsync(c => c.NegocioId == request.NegocioId && c.EstadoVinculacion == "ACTIVA", ct)
            .ConfigureAwait(false);

        if (cuenta is null)
            return GatewayResult<bool>.Fail("NOT_FOUND", "No hay una cuenta activa para desvincular.");

        var now = DateTime.UtcNow;
        var wiped = _cipher.Encrypt($"REVOKED:{Guid.NewGuid():N}");
        cuenta.AccessTokenCifrado = wiped.CipherText;
        cuenta.RefreshTokenCifrado = wiped.CipherText;
        cuenta.AlgoritmoCifrado = wiped.Algorithm;
        cuenta.KeyVersion = wiped.KeyVersion;
        cuenta.EstadoVinculacion = "DESVINCULADA";
        cuenta.FechaRevocacionUtc = now;

        var terminales = await db.TerminalesPoint
            .Where(t => t.MpUserId == cuenta.MpUserId && t.Activo)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        foreach (var t in terminales)
        {
            t.Activo = false;
            t.CajaId = null;
            t.EstadoOnboarding = "INACTIVA";
        }

        db.AuditoriaEventos.Add(BuildAudit(
            request.NegocioId, null, request.UsuarioId, cuenta.MpUserId, null,
            "CUENTA_REVOCADA", "OK", null, null, null));

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return GatewayResult<bool>.Ok(true);
    }

    public async Task<GatewayResult<string>> GetValidAccessTokenAsync(
        long mpUserId,
        bool forceRefresh = false,
        CancellationToken ct = default)
    {
        var gate = RefreshLocks.GetOrAdd(mpUserId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
            var cuenta = await db.CuentasVinculadas
                .FirstOrDefaultAsync(c => c.MpUserId == mpUserId, ct)
                .ConfigureAwait(false);

            if (cuenta is null || cuenta.EstadoVinculacion != "ACTIVA")
                return GatewayResult<string>.Fail("MP_NOT_LINKED", "La cuenta de Mercado Pago no está activa o requiere reautorización.");

            var threshold = DateTime.UtcNow.AddMinutes(Math.Max(5, _options.RefreshSkewMinutes));
            if (!forceRefresh && cuenta.TokenExpiraEnUtc > threshold)
            {
                return GatewayResult<string>.Ok(_cipher.Decrypt(cuenta.AccessTokenCifrado, cuenta.KeyVersion));
            }

            if (string.IsNullOrWhiteSpace(_options.ClientId) || string.IsNullOrWhiteSpace(_options.ClientSecret))
                return GatewayResult<string>.Fail("MP_SERVER_CONFIG_ERROR", "ClientId/ClientSecret no configurados para renovar token.");

            var currentRefreshToken = _cipher.Decrypt(cuenta.RefreshTokenCifrado, cuenta.KeyVersion);
            var client = _httpClientFactory.CreateClient(HttpClientName);

            using var req = new HttpRequestMessage(HttpMethod.Post, $"{_options.ApiBaseUrl.TrimEnd('/')}/oauth/token");
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            req.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = _options.ClientId,
                ["client_secret"] = _options.ClientSecret,
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = currentRefreshToken
            });

            using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                cuenta.IntentosRefreshFallidos = (byte)Math.Min(255, cuenta.IntentosRefreshFallidos + 1);
                cuenta.UltimoErrorRefresh = $"HTTP {(int)resp.StatusCode} al renovar token.";
                if ((int)resp.StatusCode is 400 or 401)
                    cuenta.EstadoVinculacion = "PENDIENTE_REAUTORIZACION";

                db.AuditoriaEventos.Add(BuildAudit(
                    cuenta.NegocioId, null, cuenta.VinculadoPorUsuarioId, mpUserId, null,
                    "TOKEN_REFRESH_FALLIDO", "ERROR", $"HTTP_{(int)resp.StatusCode}", null, null));
                await db.SaveChangesAsync(ct).ConfigureAwait(false);

                _logger.LogWarning("Fallo en refresh token MP. MpUserId={MpUserId} StatusCode={StatusCode}", mpUserId, (int)resp.StatusCode);
                return GatewayResult<string>.Fail("MP_REFRESH_FAILED", "No se pudo renovar el token de Mercado Pago. Vuelve a conectar tu cuenta.");
            }

            var refreshed = await resp.Content.ReadFromJsonAsync<MpTokenResponse>(cancellationToken: ct).ConfigureAwait(false);
            if (refreshed is null || string.IsNullOrWhiteSpace(refreshed.AccessToken))
                return GatewayResult<string>.Fail("MP_REFRESH_FAILED", "Mercado Pago devolvió una respuesta de refresh incompleta.");

            var now = DateTime.UtcNow;
            var newRefreshPlain = string.IsNullOrWhiteSpace(refreshed.RefreshToken) ? currentRefreshToken : refreshed.RefreshToken;
            var encAccess = _cipher.Encrypt(refreshed.AccessToken);
            var encRefresh = _cipher.Encrypt(newRefreshPlain);

            cuenta.AccessTokenCifrado = encAccess.CipherText;
            cuenta.RefreshTokenCifrado = encRefresh.CipherText;
            cuenta.AlgoritmoCifrado = encAccess.Algorithm;
            cuenta.KeyVersion = encAccess.KeyVersion;
            cuenta.TokenExpiraEnUtc = now.AddSeconds(Math.Max(60, refreshed.ExpiresIn));
            if (!string.IsNullOrWhiteSpace(refreshed.RefreshToken))
                cuenta.RefreshTokenExpiraEnUtc = now.AddDays(180);
            cuenta.UltimoRefreshUtc = now;
            cuenta.IntentosRefreshFallidos = 0;
            cuenta.UltimoErrorRefresh = null;

            db.AuditoriaEventos.Add(BuildAudit(
                cuenta.NegocioId, null, cuenta.VinculadoPorUsuarioId, mpUserId, null,
                "TOKEN_REFRESCADO", "OK", null, null, null));
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            _logger.LogInformation("Token MP renovado con éxito. MpUserId={MpUserId}", mpUserId);
            return GatewayResult<string>.Ok(refreshed.AccessToken);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<MpUserProfile?> TryFetchUserProfileAsync(string accessToken, CancellationToken ct)
    {
        try
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{_options.ApiBaseUrl.TrimEnd('/')}/users/me");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                return null;

            var dto = await resp.Content.ReadFromJsonAsync<MpUsersMeResponse>(cancellationToken: ct).ConfigureAwait(false);
            if (dto is null)
                return null;

            var fullName = string.Join(" ", new[] { dto.FirstName, dto.LastName }.Where(s => !string.IsNullOrWhiteSpace(s))).Trim();
            return new MpUserProfile(dto.Email, string.IsNullOrWhiteSpace(fullName) ? dto.Nickname : fullName, dto.SiteId);
        }
        catch
        {
            return null;
        }
    }

    internal static MpAuditoriaEvento BuildAudit(
        int negocioId, int? sucursalId, int? usuarioId, long? mpUserId, string? deviceId,
        string tipoEvento, string resultado, string? codigoError, string? detalleJson, string? equipoOIp) =>
        new()
        {
            CorrelationId = Guid.NewGuid(),
            NegocioId = negocioId,
            SucursalId = sucursalId,
            UsuarioId = usuarioId,
            MpUserId = mpUserId,
            DeviceId = Truncate(deviceId, 100),
            TipoEvento = tipoEvento,
            Resultado = resultado,
            CodigoError = Truncate(codigoError, 60),
            DetalleJson = Truncate(SecretRedactor.Redact(detalleJson), 1000),
            EquipoOIp = Truncate(equipoOIp, 100),
            FechaEventoUtc = DateTime.UtcNow
        };

    private static string? Truncate(string? value, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : (value.Length <= maxLength ? value.Trim() : value.Trim()[..maxLength]);

    private sealed record MpUserProfile(string? Email, string? DisplayName, string? SiteId);

    private sealed class MpTokenResponse
    {
        [JsonPropertyName("access_token")] public string AccessToken { get; set; } = string.Empty;
        [JsonPropertyName("refresh_token")] public string RefreshToken { get; set; } = string.Empty;
        [JsonPropertyName("expires_in")] public int ExpiresIn { get; set; }
        [JsonPropertyName("user_id")] public long UserId { get; set; }
        [JsonPropertyName("scope")] public string? Scope { get; set; }
        [JsonPropertyName("public_key")] public string? PublicKey { get; set; }
        [JsonPropertyName("live_mode")] public bool LiveMode { get; set; }
    }

    private sealed class MpUsersMeResponse
    {
        [JsonPropertyName("email")] public string? Email { get; set; }
        [JsonPropertyName("nickname")] public string? Nickname { get; set; }
        [JsonPropertyName("first_name")] public string? FirstName { get; set; }
        [JsonPropertyName("last_name")] public string? LastName { get; set; }
        [JsonPropertyName("site_id")] public string? SiteId { get; set; }
    }
}
