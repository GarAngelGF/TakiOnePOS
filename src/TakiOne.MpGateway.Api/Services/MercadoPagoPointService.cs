using System.Globalization;
using System.Net;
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
/// Servicio completo de Mercado Pago Point para terceros (México):
/// Stores (/users/{id}/stores), POS (/pos), Terminales (/terminals/v1/list &amp; /terminals/v1/setup)
/// y Orders API (/v1/orders, /v1/orders/{id}, /v1/orders/{id}/cancel).
/// </summary>
public sealed class MercadoPagoPointService
{
    public const string HttpClientName = "MercadoPagoPoint";

    private readonly IDbContextFactory<MpGatewayDbContext> _dbFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MercadoPagoOAuthService _oauthService;
    private readonly MercadoPagoServerOptions _options;
    private readonly ILogger<MercadoPagoPointService> _logger;

    public MercadoPagoPointService(
        IDbContextFactory<MpGatewayDbContext> dbFactory,
        IHttpClientFactory httpClientFactory,
        MercadoPagoOAuthService oauthService,
        MercadoPagoServerOptions options,
        ILogger<MercadoPagoPointService> logger)
    {
        _dbFactory = dbFactory;
        _httpClientFactory = httpClientFactory;
        _oauthService = oauthService;
        _options = options;
        _logger = logger;
    }

    // ========================================================================
    // 1. SUCURSALES (STORES)
    // ========================================================================
    public async Task<GatewayResult<IReadOnlyList<StoreDto>>> ListStoresAsync(int negocioId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var cuenta = await GetActiveAccountAsync(db, negocioId, ct).ConfigureAwait(false);
        if (cuenta is null)
            return GatewayResult<IReadOnlyList<StoreDto>>.Fail("MP_NOT_LINKED", "Conecta primero tu cuenta de Mercado Pago.");

        var locals = await db.SucursalesMp.AsNoTracking()
            .Where(s => s.MpUserId == cuenta.MpUserId)
            .ToDictionaryAsync(s => s.StoreIdMp, StringComparer.Ordinal, ct)
            .ConfigureAwait(false);

        var resp = await SendWithAutoRefreshAsync(
            cuenta.MpUserId,
            () => new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/users/{cuenta.MpUserId}/stores/search"),
            ct).ConfigureAwait(false);

        if (!resp.Success)
            return GatewayResult<IReadOnlyList<StoreDto>>.Fail(resp.ErrorCode!, resp.ErrorMessage!);

        using var httpResp = resp.Data!;
        var payload = await httpResp.Content.ReadFromJsonAsync<MpStoresSearchResponse>(cancellationToken: ct).ConfigureAwait(false);

        var list = new List<StoreDto>();
        if (payload?.Results is not null)
        {
            foreach (var item in payload.Results)
            {
                if (string.IsNullOrWhiteSpace(item.Id)) continue;
                locals.TryGetValue(item.Id, out var local);
                list.Add(new StoreDto(
                    item.Id,
                    item.ExternalId ?? local?.ExternalStoreId ?? string.Empty,
                    item.Name ?? local?.NombreStoreMp ?? item.Id,
                    local?.SucursalId,
                    local is not null));
            }
        }

        return GatewayResult<IReadOnlyList<StoreDto>>.Ok(list);
    }

    public async Task<GatewayResult<StoreDto>> CreateOrLinkStoreAsync(CreateOrLinkStoreRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var cuenta = await GetActiveAccountAsync(db, request.NegocioId, ct).ConfigureAwait(false);
        if (cuenta is null)
            return GatewayResult<StoreDto>.Fail("MP_NOT_LINKED", "Conecta primero tu cuenta de Mercado Pago.");

        var sucursal = await db.Sucursales.AsNoTracking()
            .FirstOrDefaultAsync(s => s.SucursalId == request.SucursalId && s.NegocioId == request.NegocioId && s.Activo, ct)
            .ConfigureAwait(false);
        if (sucursal is null)
            return GatewayResult<StoreDto>.Fail("NOT_FOUND", "Sucursal local no encontrada.");

        string storeIdMp;
        string externalStoreId;
        string nombreStore;

        if (!string.IsNullOrWhiteSpace(request.ExistingStoreIdMp))
        {
            storeIdMp = request.ExistingStoreIdMp.Trim();
            externalStoreId = $"TAKIONESUC{sucursal.SucursalId}";
            nombreStore = string.IsNullOrWhiteSpace(request.Nombre) ? sucursal.Nombre : request.Nombre.Trim();
        }
        else
        {
            externalStoreId = $"TAKIONESUC{sucursal.SucursalId}";
            nombreStore = string.IsNullOrWhiteSpace(request.Nombre) ? sucursal.Nombre : request.Nombre.Trim();

            var body = new Dictionary<string, object?>
            {
                ["name"] = nombreStore,
                ["external_id"] = externalStoreId,
                ["location"] = new Dictionary<string, object?>
                {
                    ["street_number"] = string.IsNullOrWhiteSpace(request.StreetNumber) ? "SN" : request.StreetNumber.Trim(),
                    ["street_name"] = string.IsNullOrWhiteSpace(request.StreetName) ? (sucursal.Direccion ?? "Centro") : request.StreetName.Trim(),
                    ["city_name"] = string.IsNullOrWhiteSpace(request.CityName) ? "Ciudad de México" : request.CityName.Trim(),
                    ["state_name"] = string.IsNullOrWhiteSpace(request.StateName) ? "Ciudad de México" : request.StateName.Trim(),
                    ["latitude"] = request.Latitude ?? 19.4326,
                    ["longitude"] = request.Longitude ?? -99.1332,
                    ["reference"] = string.IsNullOrWhiteSpace(request.Reference) ? sucursal.Nombre : request.Reference.Trim()
                }
            };

            var resp = await SendWithAutoRefreshAsync(
                cuenta.MpUserId,
                () =>
                {
                    var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/users/{cuenta.MpUserId}/stores");
                    req.Content = JsonContent.Create(body);
                    return req;
                },
                ct).ConfigureAwait(false);

            if (!resp.Success)
                return GatewayResult<StoreDto>.Fail(resp.ErrorCode!, resp.ErrorMessage!);

            using var httpResp = resp.Data!;
            var created = await httpResp.Content.ReadFromJsonAsync<MpStoreItem>(cancellationToken: ct).ConfigureAwait(false);
            if (created is null || string.IsNullOrWhiteSpace(created.Id))
                return GatewayResult<StoreDto>.Fail("MP_API_ERROR", "Mercado Pago no devolvió store_id al crear la sucursal.");

            storeIdMp = created.Id;
            externalStoreId = created.ExternalId ?? externalStoreId;
            nombreStore = created.Name ?? nombreStore;
        }

        var now = DateTime.UtcNow;
        var entity = await db.SucursalesMp.FirstOrDefaultAsync(s => s.StoreIdMp == storeIdMp, ct).ConfigureAwait(false);
        if (entity is null)
        {
            entity = new MpSucursal
            {
                StoreIdMp = storeIdMp,
                MpUserId = cuenta.MpUserId,
                SucursalId = sucursal.SucursalId,
                ExternalStoreId = externalStoreId,
                NombreStoreMp = nombreStore,
                Activo = true,
                FechaCreacionUtc = now,
                FechaActualizacionUtc = now
            };
            db.SucursalesMp.Add(entity);
        }
        else
        {
            entity.SucursalId = sucursal.SucursalId;
            entity.ExternalStoreId = externalStoreId;
            entity.NombreStoreMp = nombreStore;
            entity.Activo = true;
            entity.FechaActualizacionUtc = now;
        }

        db.AuditoriaEventos.Add(MercadoPagoOAuthService.BuildAudit(
            request.NegocioId, sucursal.SucursalId, request.UsuarioId, cuenta.MpUserId, null,
            "STORE_CREADA", "OK", null, JsonSerializer.Serialize(new { storeIdMp, externalStoreId }), null));

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return GatewayResult<StoreDto>.Ok(new StoreDto(storeIdMp, externalStoreId, nombreStore, sucursal.SucursalId, true));
    }

    // ========================================================================
    // 2. CAJAS / POS
    // ========================================================================
    public async Task<GatewayResult<IReadOnlyList<PosDto>>> ListPosAsync(
        int negocioId, string? storeIdMp = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var cuenta = await GetActiveAccountAsync(db, negocioId, ct).ConfigureAwait(false);
        if (cuenta is null)
            return GatewayResult<IReadOnlyList<PosDto>>.Fail("MP_NOT_LINKED", "Conecta primero tu cuenta de Mercado Pago.");

        var locals = await db.CajasPosMp.AsNoTracking()
            .ToDictionaryAsync(p => p.PosIdMp, StringComparer.Ordinal, ct)
            .ConfigureAwait(false);

        var url = $"{BaseUrl}/pos";
        if (!string.IsNullOrWhiteSpace(storeIdMp))
            url += $"?store_id={Uri.EscapeDataString(storeIdMp.Trim())}";

        var resp = await SendWithAutoRefreshAsync(
            cuenta.MpUserId,
            () => new HttpRequestMessage(HttpMethod.Get, url),
            ct).ConfigureAwait(false);

        if (!resp.Success)
            return GatewayResult<IReadOnlyList<PosDto>>.Fail(resp.ErrorCode!, resp.ErrorMessage!);

        using var httpResp = resp.Data!;
        var payload = await httpResp.Content.ReadFromJsonAsync<MpPosSearchResponse>(cancellationToken: ct).ConfigureAwait(false);

        var list = new List<PosDto>();
        if (payload?.Results is not null)
        {
            foreach (var item in payload.Results)
            {
                var posIdStr = ReadJsonId(item.Id);
                if (string.IsNullOrWhiteSpace(posIdStr)) continue;
                locals.TryGetValue(posIdStr, out var local);
                list.Add(new PosDto(
                    posIdStr,
                    ReadJsonId(item.StoreId) ?? local?.StoreIdMp ?? string.Empty,
                    item.ExternalId ?? local?.ExternalPosId ?? string.Empty,
                    item.Name ?? local?.NombrePosMp ?? posIdStr,
                    local?.CajaId,
                    item.Qr?.TemplateDocument ?? local?.QrData,
                    item.Qr?.Image ?? item.Qr?.TemplateImage ?? local?.QrImageUrl,
                    local is not null));
            }
        }

        return GatewayResult<IReadOnlyList<PosDto>>.Ok(list);
    }

    public async Task<GatewayResult<PosDto>> CreateOrLinkPosAsync(CreateOrLinkPosRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var cuenta = await GetActiveAccountAsync(db, request.NegocioId, ct).ConfigureAwait(false);
        if (cuenta is null)
            return GatewayResult<PosDto>.Fail("MP_NOT_LINKED", "Conecta primero tu cuenta de Mercado Pago.");

        var store = await db.SucursalesMp
            .FirstOrDefaultAsync(s => s.StoreIdMp == request.StoreIdMp && s.MpUserId == cuenta.MpUserId, ct)
            .ConfigureAwait(false);
        if (store is null)
            return GatewayResult<PosDto>.Fail("NOT_FOUND", "Primero vincula o crea la Sucursal (Store) en Mercado Pago.");

        var caja = await db.Cajas.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CajaId == request.CajaId && c.SucursalId == request.SucursalId && c.Activo, ct)
            .ConfigureAwait(false);
        if (caja is null)
            return GatewayResult<PosDto>.Fail("NOT_FOUND", "Caja local no encontrada.");

        string posIdMp;
        string externalPosId = $"TAKIONEPOS{caja.CajaId}";
        string nombrePos = string.IsNullOrWhiteSpace(request.Nombre) ? caja.NombreCaja : request.Nombre.Trim();
        string? qrData = null;
        string? qrImageUrl = null;

        if (!string.IsNullOrWhiteSpace(request.ExistingPosIdMp))
        {
            posIdMp = request.ExistingPosIdMp.Trim();
        }
        else
        {
            var body = new Dictionary<string, object?>
            {
                ["name"] = nombrePos,
                ["fixed_amount"] = request.FixedAmount,
                ["store_id"] = long.TryParse(store.StoreIdMp, out var numericStore) ? numericStore : store.StoreIdMp,
                ["external_store_id"] = store.ExternalStoreId,
                ["external_id"] = externalPosId
            };

            if (request.Category.HasValue)
                body["category"] = request.Category.Value;

            var resp = await SendWithAutoRefreshAsync(
                cuenta.MpUserId,
                () =>
                {
                    var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/pos");
                    req.Content = JsonContent.Create(body);
                    return req;
                },
                ct).ConfigureAwait(false);

            if (!resp.Success)
                return GatewayResult<PosDto>.Fail(resp.ErrorCode!, resp.ErrorMessage!);

            using var httpResp = resp.Data!;
            var created = await httpResp.Content.ReadFromJsonAsync<MpPosItem>(cancellationToken: ct).ConfigureAwait(false);
            posIdMp = ReadJsonId(created?.Id) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(posIdMp))
                return GatewayResult<PosDto>.Fail("MP_API_ERROR", "Mercado Pago no devolvió pos_id al crear la caja.");

            externalPosId = created?.ExternalId ?? externalPosId;
            nombrePos = created?.Name ?? nombrePos;
            qrData = created?.Qr?.TemplateDocument;
            qrImageUrl = created?.Qr?.Image ?? created?.Qr?.TemplateImage;
        }

        var now = DateTime.UtcNow;
        var entity = await db.CajasPosMp.FirstOrDefaultAsync(p => p.PosIdMp == posIdMp, ct).ConfigureAwait(false);
        if (entity is null)
        {
            entity = new MpCajaPos
            {
                PosIdMp = posIdMp,
                StoreIdMp = store.StoreIdMp,
                CajaId = caja.CajaId,
                ExternalPosId = externalPosId,
                NombrePosMp = nombrePos,
                FixedAmount = request.FixedAmount,
                QrData = qrData,
                QrImageUrl = qrImageUrl,
                Activo = true,
                FechaCreacionUtc = now,
                FechaActualizacionUtc = now
            };
            db.CajasPosMp.Add(entity);
        }
        else
        {
            entity.StoreIdMp = store.StoreIdMp;
            entity.CajaId = caja.CajaId;
            entity.ExternalPosId = externalPosId;
            entity.NombrePosMp = nombrePos;
            entity.FixedAmount = request.FixedAmount;
            entity.QrData = qrData ?? entity.QrData;
            entity.QrImageUrl = qrImageUrl ?? entity.QrImageUrl;
            entity.Activo = true;
            entity.FechaActualizacionUtc = now;
        }

        db.AuditoriaEventos.Add(MercadoPagoOAuthService.BuildAudit(
            request.NegocioId, request.SucursalId, request.UsuarioId, cuenta.MpUserId, null,
            "POS_CREADO", "OK", null, JsonSerializer.Serialize(new { posIdMp, store.StoreIdMp, externalPosId }), null));

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return GatewayResult<PosDto>.Ok(new PosDto(
            posIdMp, store.StoreIdMp, externalPosId, nombrePos, caja.CajaId, entity.QrData, entity.QrImageUrl, true));
    }

    // ========================================================================
    // 3. TERMINALES POINT Y MODO DE OPERACIÓN (PDV / SELF_SERVICE / STANDALONE)
    // ========================================================================
    public async Task<GatewayResult<IReadOnlyList<TerminalDto>>> DiscoverTerminalsAsync(
        int negocioId,
        int sucursalId,
        int usuarioId,
        string? storeIdMp = null,
        string? posIdMp = null,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var cuenta = await GetActiveAccountAsync(db, negocioId, ct).ConfigureAwait(false);
        if (cuenta is null)
            return GatewayResult<IReadOnlyList<TerminalDto>>.Fail("MP_NOT_LINKED", "Conecta primero tu cuenta de Mercado Pago.");

        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(storeIdMp)) query.Add($"store_id={Uri.EscapeDataString(storeIdMp.Trim())}");
        if (!string.IsNullOrWhiteSpace(posIdMp)) query.Add($"pos_id={Uri.EscapeDataString(posIdMp.Trim())}");
        var url = $"{BaseUrl}/terminals/v1/list" + (query.Count > 0 ? "?" + string.Join("&", query) : string.Empty);

        var resp = await SendWithAutoRefreshAsync(
            cuenta.MpUserId,
            () => new HttpRequestMessage(HttpMethod.Get, url),
            ct).ConfigureAwait(false);

        if (!resp.Success)
            return GatewayResult<IReadOnlyList<TerminalDto>>.Fail(resp.ErrorCode!, resp.ErrorMessage!);

        using var httpResp = resp.Data!;
        var payload = await httpResp.Content.ReadFromJsonAsync<MpTerminalsListResponse>(cancellationToken: ct).ConfigureAwait(false);
        var discovered = payload?.Data?.Terminals ?? new List<MpTerminalItem>();

        var knownPosIds = await db.CajasPosMp.AsNoTracking()
            .Select(p => p.PosIdMp)
            .ToHashSetAsync(StringComparer.Ordinal, ct)
            .ConfigureAwait(false);

        var now = DateTime.UtcNow;
        var resultList = new List<TerminalDto>();

        foreach (var item in discovered)
        {
            if (string.IsNullOrWhiteSpace(item.Id))
                continue;

            var normalizedMode = NormalizeOperatingMode(item.OperatingMode);
            var itemPosId = ReadJsonId(item.PosId);
            var validFkPosId = itemPosId is not null && knownPosIds.Contains(itemPosId) ? itemPosId : null;
            var itemStoreId = ReadJsonId(item.StoreId);
            var onboardingState = normalizedMode is "PDV" or "SELF_SERVICE"
                ? "MODO_INTEGRADO_ACTIVO"
                : (itemPosId is not null ? "VINCULADA_POS" : "PENDIENTE_APP_MP");

            var existing = await db.TerminalesPoint.FirstOrDefaultAsync(t => t.DeviceId == item.Id, ct).ConfigureAwait(false);
            if (existing is null)
            {
                existing = new MpTerminalPoint
                {
                    DeviceId = item.Id,
                    MpUserId = cuenta.MpUserId,
                    SucursalId = sucursalId,
                    AliasTerminal = item.Id.Length > 80 ? item.Id[..80] : item.Id,
                    ModoOperacion = normalizedMode,
                    StoreIdMp = itemStoreId,
                    PosIdMp = validFkPosId,
                    ExternalId = item.ExternalPosId,
                    ModeloDispositivo = ExtractModelFromDeviceId(item.Id),
                    EstadoOnboarding = onboardingState,
                    Activo = true,
                    FechaVinculacionUtc = now,
                    UltimaVerificacionUtc = now
                };
                db.TerminalesPoint.Add(existing);
            }
            else
            {
                existing.MpUserId = cuenta.MpUserId;
                existing.ModoOperacion = normalizedMode;
                existing.StoreIdMp = itemStoreId ?? existing.StoreIdMp;
                existing.PosIdMp = validFkPosId ?? existing.PosIdMp;
                existing.ExternalId = item.ExternalPosId ?? existing.ExternalId;
                existing.EstadoOnboarding = onboardingState;
                existing.UltimaVerificacionUtc = now;
            }

            resultList.Add(ToDto(existing, itemPosId));
        }

        db.AuditoriaEventos.Add(MercadoPagoOAuthService.BuildAudit(
            negocioId, sucursalId, usuarioId, cuenta.MpUserId, null,
            "TERMINAL_DESCUBIERTA", "OK", null, JsonSerializer.Serialize(new { count = resultList.Count }), null));

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return GatewayResult<IReadOnlyList<TerminalDto>>.Ok(resultList);
    }

    public async Task<GatewayResult<TerminalDto>> AssignTerminalToCajaAsync(
        string deviceId, AssignTerminalRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var cuenta = await GetActiveAccountAsync(db, request.NegocioId, ct).ConfigureAwait(false);
        if (cuenta is null)
            return GatewayResult<TerminalDto>.Fail("MP_NOT_LINKED", "Conecta primero tu cuenta de Mercado Pago.");

        var caja = await db.Cajas.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CajaId == request.CajaId && c.SucursalId == request.SucursalId && c.Activo, ct)
            .ConfigureAwait(false);
        if (caja is null)
            return GatewayResult<TerminalDto>.Fail("NOT_FOUND", "Caja local no encontrada en la sucursal.");

        var terminal = await db.TerminalesPoint
            .FirstOrDefaultAsync(t => t.DeviceId == deviceId && t.MpUserId == cuenta.MpUserId, ct)
            .ConfigureAwait(false);
        if (terminal is null)
            return GatewayResult<TerminalDto>.Fail("NOT_FOUND", "Terminal no encontrada. Ejecuta primero 'Detectar terminales'.");

        // Respetar índice único UX_MpTerminalesPoint_UnaActivaPorCaja
        var prevBound = await db.TerminalesPoint
            .Where(t => t.CajaId == request.CajaId && t.DeviceId != deviceId && t.Activo)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        foreach (var prev in prevBound)
            prev.CajaId = null;

        terminal.SucursalId = request.SucursalId;
        terminal.CajaId = request.CajaId;
        terminal.Activo = true;
        if (!string.IsNullOrWhiteSpace(request.AliasTerminal))
            terminal.AliasTerminal = request.AliasTerminal.Trim();
        terminal.UltimaVerificacionUtc = DateTime.UtcNow;

        db.AuditoriaEventos.Add(MercadoPagoOAuthService.BuildAudit(
            request.NegocioId, request.SucursalId, request.UsuarioId, cuenta.MpUserId, deviceId,
            "TERMINAL_ASIGNADA", "OK", null, JsonSerializer.Serialize(new { request.CajaId }), null));

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return GatewayResult<TerminalDto>.Ok(ToDto(terminal, terminal.PosIdMp));
    }

    public async Task<GatewayResult<TerminalDto>> UpdateOperatingModeAsync(
        string deviceId, UpdateOperatingModeRequest request, CancellationToken ct = default)
    {
        var mode = request.OperatingMode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (mode is not ("PDV" or "SELF_SERVICE" or "STANDALONE"))
            return GatewayResult<TerminalDto>.Fail("VALIDATION_ERROR", "OperatingMode debe ser PDV, SELF_SERVICE o STANDALONE.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var cuenta = await GetActiveAccountAsync(db, request.NegocioId, ct).ConfigureAwait(false);
        if (cuenta is null)
            return GatewayResult<TerminalDto>.Fail("MP_NOT_LINKED", "Conecta primero tu cuenta de Mercado Pago.");

        var terminal = await db.TerminalesPoint
            .FirstOrDefaultAsync(t => t.DeviceId == deviceId && t.MpUserId == cuenta.MpUserId, ct)
            .ConfigureAwait(false);
        if (terminal is null)
            return GatewayResult<TerminalDto>.Fail("NOT_FOUND", "Terminal no encontrada.");

        var resp = await SendWithAutoRefreshAsync(
            cuenta.MpUserId,
            () =>
            {
                var req = new HttpRequestMessage(HttpMethod.Patch, $"{BaseUrl}/terminals/v1/setup");
                req.Content = JsonContent.Create(new
                {
                    terminals = new[]
                    {
                        new { id = deviceId, operating_mode = mode }
                    }
                });
                return req;
            },
            ct).ConfigureAwait(false);

        if (!resp.Success)
            return GatewayResult<TerminalDto>.Fail(resp.ErrorCode!, resp.ErrorMessage!);

        using var _ = resp.Data!;
        terminal.ModoOperacion = mode;
        terminal.EstadoOnboarding = mode == "STANDALONE" ? "VINCULADA_POS" : "MODO_INTEGRADO_ACTIVO";
        terminal.UltimaVerificacionUtc = DateTime.UtcNow;

        db.AuditoriaEventos.Add(MercadoPagoOAuthService.BuildAudit(
            request.NegocioId, terminal.SucursalId, request.UsuarioId, cuenta.MpUserId, deviceId,
            "MODO_OPERACION_CAMBIADO", "OK", null, JsonSerializer.Serialize(new { operatingMode = mode }), null));

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return GatewayResult<TerminalDto>.Ok(ToDto(terminal, terminal.PosIdMp));
    }

    // ========================================================================
    // 4. ORDERS API (/v1/orders, /v1/orders/{id}, /v1/orders/{id}/cancel)
    // ========================================================================
    public async Task<GatewayResult<PointOrderResultDto>> CreatePointOrderAsync(
        CreatePointOrderRequest request, CancellationToken ct = default)
    {
        if (request.Monto <= 0m)
            return GatewayResult<PointOrderResultDto>.Fail("VALIDATION_ERROR", "El monto debe ser mayor a cero.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var terminal = await db.TerminalesPoint.AsNoTracking()
            .FirstOrDefaultAsync(t => t.CajaId == request.CajaId && t.Activo, ct)
            .ConfigureAwait(false);

        if (terminal is null)
            return GatewayResult<PointOrderResultDto>.Fail("TERMINAL_NOT_BOUND", "No hay una terminal Point activa asignada a esta caja.");

        if (terminal.ModoOperacion == "STANDALONE")
            return GatewayResult<PointOrderResultDto>.Fail("TERMINAL_NOT_INTEGRATED", "La terminal está en modo STANDALONE. Cambia su modo a PDV o SELF_SERVICE en Configuración.");

        var cuenta = await db.CuentasVinculadas.AsNoTracking()
            .FirstOrDefaultAsync(c => c.MpUserId == terminal.MpUserId && c.EstadoVinculacion == "ACTIVA", ct)
            .ConfigureAwait(false);

        if (cuenta is null)
            return GatewayResult<PointOrderResultDto>.Fail("MP_NOT_LINKED", "La cuenta de Mercado Pago vinculada no está activa.");

        var now = DateTime.UtcNow;
        var intencion = new MpIntencionPago
        {
            IntencionPagoId = Guid.NewGuid(),
            DeviceId = terminal.DeviceId,
            UsuarioId = request.UsuarioId,
            OrigenTipo = request.OrigenTipo.Trim().ToUpperInvariant(),
            PagoVentaId = request.PagoVentaId,
            AbonoPedidoId = request.AbonoPedidoId,
            ApiVersion = "ORDERS_V1",
            Monto = request.Monto,
            Estado = "CREADA",
            FechaCreacionUtc = now,
            FechaActualizacionUtc = now
        };
        db.IntencionesPago.Add(intencion);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        var idempotencyKey = intencion.IntencionPagoId.ToString("N");
        var extRef = string.IsNullOrWhiteSpace(request.ReferenciaExterna) ? idempotencyKey : request.ReferenciaExterna.Trim();
        var printMode = ResolvePrintOnTerminal(request.PrintOnTerminal, terminal.ModoOperacion);
        var amountStr = request.Monto.ToString("0.00", CultureInfo.InvariantCulture);

        var orderPayload = new
        {
            type = "point",
            external_reference = extRef,
            description = string.IsNullOrWhiteSpace(request.Descripcion) ? "Cobro TakiOne POS" : request.Descripcion.Trim(),
            expiration_time = string.IsNullOrWhiteSpace(_options.OrderExpirationTime) ? "PT16M" : _options.OrderExpirationTime,
            transactions = new
            {
                payments = new[]
                {
                    new { amount = amountStr }
                }
            },
            config = new
            {
                point = new
                {
                    terminal_id = terminal.DeviceId,
                    print_on_terminal = printMode
                }
            }
        };

        var resp = await SendWithAutoRefreshAsync(
            terminal.MpUserId,
            () =>
            {
                var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/v1/orders");
                req.Headers.Add("X-Idempotency-Key", idempotencyKey);
                req.Content = JsonContent.Create(orderPayload);
                return req;
            },
            ct).ConfigureAwait(false);

        if (!resp.Success)
        {
            intencion.Estado = "ERROR";
            intencion.CodigoError = resp.ErrorCode;
            intencion.MensajeError = SecretRedactor.Redact(resp.ErrorMessage);
            intencion.FechaActualizacionUtc = DateTime.UtcNow;
            db.AuditoriaEventos.Add(MercadoPagoOAuthService.BuildAudit(
                cuenta.NegocioId, terminal.SucursalId, request.UsuarioId, terminal.MpUserId, terminal.DeviceId,
                "ORDER_CREADA", "ERROR", resp.ErrorCode, null, null));
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return GatewayResult<PointOrderResultDto>.Fail(resp.ErrorCode!, resp.ErrorMessage!);
        }

        using var httpResp = resp.Data!;
        var order = await httpResp.Content.ReadFromJsonAsync<MpOrderResponse>(cancellationToken: ct).ConfigureAwait(false);
        ApplyOrderResponse(intencion, order);

        db.AuditoriaEventos.Add(MercadoPagoOAuthService.BuildAudit(
            cuenta.NegocioId, terminal.SucursalId, request.UsuarioId, terminal.MpUserId, terminal.DeviceId,
            "ORDER_CREADA", "OK", null, JsonSerializer.Serialize(new { intencion.MpOrderId, intencion.Estado }), null));

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return GatewayResult<PointOrderResultDto>.Ok(ToOrderDto(intencion));
    }

    public async Task<GatewayResult<PointOrderResultDto>> GetPointOrderStatusAsync(
        Guid intencionPagoId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var intencion = await db.IntencionesPago.FirstOrDefaultAsync(i => i.IntencionPagoId == intencionPagoId, ct).ConfigureAwait(false);
        if (intencion is null)
            return GatewayResult<PointOrderResultDto>.Fail("NOT_FOUND", "Orden de cobro no encontrada.");

        if (string.IsNullOrWhiteSpace(intencion.MpOrderId))
            return GatewayResult<PointOrderResultDto>.Ok(ToOrderDto(intencion));

        var terminal = await db.TerminalesPoint.AsNoTracking()
            .FirstOrDefaultAsync(t => t.DeviceId == intencion.DeviceId, ct)
            .ConfigureAwait(false);
        if (terminal is null)
            return GatewayResult<PointOrderResultDto>.Fail("NOT_FOUND", "Terminal asociada a la orden no encontrada.");

        var resp = await SendWithAutoRefreshAsync(
            terminal.MpUserId,
            () => new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/v1/orders/{Uri.EscapeDataString(intencion.MpOrderId)}"),
            ct).ConfigureAwait(false);

        if (!resp.Success)
            return GatewayResult<PointOrderResultDto>.Fail(resp.ErrorCode!, resp.ErrorMessage!);

        using var httpResp = resp.Data!;
        var order = await httpResp.Content.ReadFromJsonAsync<MpOrderResponse>(cancellationToken: ct).ConfigureAwait(false);
        ApplyOrderResponse(intencion, order);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        return GatewayResult<PointOrderResultDto>.Ok(ToOrderDto(intencion));
    }

    public async Task<GatewayResult<PointOrderResultDto>> CancelPointOrderAsync(
        Guid intencionPagoId, int usuarioId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var intencion = await db.IntencionesPago.FirstOrDefaultAsync(i => i.IntencionPagoId == intencionPagoId, ct).ConfigureAwait(false);
        if (intencion is null)
            return GatewayResult<PointOrderResultDto>.Fail("NOT_FOUND", "Orden de cobro no encontrada.");

        var terminal = await db.TerminalesPoint.AsNoTracking()
            .FirstOrDefaultAsync(t => t.DeviceId == intencion.DeviceId, ct)
            .ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(intencion.MpOrderId) && terminal is not null)
        {
            var cancelKey = Guid.NewGuid().ToString("N");
            var resp = await SendWithAutoRefreshAsync(
                terminal.MpUserId,
                () =>
                {
                    var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/v1/orders/{Uri.EscapeDataString(intencion.MpOrderId)}/cancel");
                    req.Headers.Add("X-Idempotency-Key", cancelKey);
                    req.Headers.Add("x-allow-cancelable-status", "at_terminal");
                    return req;
                },
                ct).ConfigureAwait(false);

            if (!resp.Success)
                return GatewayResult<PointOrderResultDto>.Fail(resp.ErrorCode!, resp.ErrorMessage!);

            resp.Data?.Dispose();
        }

        intencion.Estado = "CANCELED";
        intencion.FechaActualizacionUtc = DateTime.UtcNow;

        if (terminal is not null)
        {
            var cuenta = await db.CuentasVinculadas.AsNoTracking()
                .FirstOrDefaultAsync(c => c.MpUserId == terminal.MpUserId, ct)
                .ConfigureAwait(false);
            if (cuenta is not null)
            {
                db.AuditoriaEventos.Add(MercadoPagoOAuthService.BuildAudit(
                    cuenta.NegocioId, terminal.SucursalId, usuarioId, terminal.MpUserId, terminal.DeviceId,
                    "ORDER_CANCELADA", "OK", null, JsonSerializer.Serialize(new { intencion.MpOrderId }), null));
            }
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return GatewayResult<PointOrderResultDto>.Ok(ToOrderDto(intencion));
    }

    // ========================================================================
    // Helpers de HTTP con Auto-Refresh ante 401 (sin reintentar otros 4xx)
    // ========================================================================
    private string BaseUrl => _options.ApiBaseUrl.TrimEnd('/');

    private async Task<GatewayResult<HttpResponseMessage>> SendWithAutoRefreshAsync(
        long mpUserId,
        Func<HttpRequestMessage> requestFactory,
        CancellationToken ct)
    {
        var tokenResult = await _oauthService.GetValidAccessTokenAsync(mpUserId, false, ct).ConfigureAwait(false);
        if (!tokenResult.Success)
            return GatewayResult<HttpResponseMessage>.Fail(tokenResult.ErrorCode!, tokenResult.ErrorMessage!);

        var client = _httpClientFactory.CreateClient(HttpClientName);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var req = requestFactory();
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenResult.Data!);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            HttpResponseMessage resp;
            try
            {
                resp = await client.SendAsync(req, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Error de red hacia Mercado Pago: {Message}", SecretRedactor.Redact(ex.Message));
                return GatewayResult<HttpResponseMessage>.Fail("MP_NETWORK_ERROR", "No se pudo conectar con Mercado Pago. Verifica tu conexión a Internet.");
            }

            if (resp.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                resp.Dispose();
                tokenResult = await _oauthService.GetValidAccessTokenAsync(mpUserId, forceRefresh: true, ct).ConfigureAwait(false);
                if (!tokenResult.Success)
                    return GatewayResult<HttpResponseMessage>.Fail(tokenResult.ErrorCode!, tokenResult.ErrorMessage!);
                continue;
            }

            if (!resp.IsSuccessStatusCode)
            {
                var status = (int)resp.StatusCode;
                resp.Dispose();
                return GatewayResult<HttpResponseMessage>.Fail($"MP_HTTP_{status}", $"Mercado Pago respondió HTTP {status}.");
            }

            return GatewayResult<HttpResponseMessage>.Ok(resp);
        }

        return GatewayResult<HttpResponseMessage>.Fail("MP_UNAUTHORIZED", "Autorización rechazada por Mercado Pago.");
    }

    private static Task<MpCuentaVinculada?> GetActiveAccountAsync(MpGatewayDbContext db, int negocioId, CancellationToken ct) =>
        db.CuentasVinculadas.AsNoTracking()
            .FirstOrDefaultAsync(c => c.NegocioId == negocioId && c.EstadoVinculacion == "ACTIVA", ct);

    private string ResolvePrintOnTerminal(string? requested, string operatingMode)
    {
        var value = string.IsNullOrWhiteSpace(requested) ? _options.DefaultPrintOnTerminal : requested.Trim().ToLowerInvariant();
        if (operatingMode == "PDV" && value == "buyer_ticket")
            return "seller_ticket";
        return value is "seller_ticket" or "no_ticket" or "buyer_ticket" ? value : "seller_ticket";
    }

    private static void ApplyOrderResponse(MpIntencionPago intencion, MpOrderResponse? order)
    {
        if (order is null)
            return;

        intencion.MpOrderId = order.Id ?? intencion.MpOrderId;
        var payment = order.Transactions?.Payments?.FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(payment?.Id))
        {
            intencion.MpOrderPaymentId = payment.Id;
            if (long.TryParse(payment.Id, out var numericPaymentId))
                intencion.MpPaymentId = numericPaymentId;
        }

        var normalized = NormalizeOrderStatus(order.Status, payment?.Status);
        if (normalized == "FINISHED" && intencion.MpPaymentId is null && string.IsNullOrWhiteSpace(intencion.MpOrderPaymentId))
            normalized = "PROCESSED";

        intencion.Estado = normalized;
        intencion.TipoTarjeta = Truncate(payment?.PaymentMethod?.Type, 20) ?? intencion.TipoTarjeta;

        var last4 = payment?.Card?.LastFourDigits?.Trim();
        if (!string.IsNullOrEmpty(last4) && last4.Length == 4 && last4.All(char.IsDigit))
            intencion.Ultimos4Digitos = last4;

        intencion.FechaActualizacionUtc = DateTime.UtcNow;
    }

    public static string NormalizeOrderStatus(string? orderStatus, string? paymentStatus = null) =>
        orderStatus?.Trim().ToLowerInvariant() switch
        {
            "created" => "OPEN",
            "at_terminal" => "AT_TERMINAL",
            "action_required" => "ACTION_REQUIRED",
            "processing" => "PROCESSING",
            "processed" => string.Equals(paymentStatus, "approved", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(paymentStatus)
                ? "FINISHED"
                : "PROCESSED",
            "canceled" or "cancelled" => "CANCELED",
            "expired" => "EXPIRED",
            "failed" => "FAILED",
            "refunded" => "REFUNDED",
            _ => "ERROR"
        };

    private static string NormalizeOperatingMode(string? mode) =>
        mode?.Trim().ToUpperInvariant() switch
        {
            "PDV" => "PDV",
            "SELF_SERVICE" => "SELF_SERVICE",
            "STANDALONE" => "STANDALONE",
            _ => "STANDALONE"
        };

    private static string? ExtractModelFromDeviceId(string deviceId)
    {
        var idx = deviceId.IndexOf("__", StringComparison.Ordinal);
        return idx > 0 ? deviceId[..Math.Min(idx, 60)] : null;
    }

    private static string? ReadJsonId(JsonElement? el)
    {
        if (!el.HasValue || el.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return null;
        return el.Value.ValueKind switch
        {
            JsonValueKind.String => el.Value.GetString(),
            JsonValueKind.Number => el.Value.GetRawText(),
            _ => null
        };
    }

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : (value.Length <= max ? value : value[..max]);

    private static TerminalDto ToDto(MpTerminalPoint t, string? rawPosId) => new(
        t.DeviceId, t.MpUserId, t.StoreIdMp, rawPosId ?? t.PosIdMp, t.ExternalId,
        t.SucursalId, t.CajaId, t.AliasTerminal, t.ModoOperacion, t.EstadoOnboarding, t.Activo, t.UltimaVerificacionUtc);

    private static PointOrderResultDto ToOrderDto(MpIntencionPago i) => new(
        i.IntencionPagoId, i.MpOrderId, i.MpOrderPaymentId, i.MpPaymentId,
        i.Estado, i.TipoTarjeta, i.Ultimos4Digitos, i.ApiVersion);

    // ===== Modelos internos JSON de Mercado Pago =====
    private sealed class MpStoresSearchResponse
    {
        [JsonPropertyName("results")] public List<MpStoreItem>? Results { get; set; }
    }

    private sealed class MpStoreItem
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("external_id")] public string? ExternalId { get; set; }
    }

    private sealed class MpPosSearchResponse
    {
        [JsonPropertyName("results")] public List<MpPosItem>? Results { get; set; }
    }

    private sealed class MpPosItem
    {
        [JsonPropertyName("id")] public JsonElement? Id { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("store_id")] public JsonElement? StoreId { get; set; }
        [JsonPropertyName("external_id")] public string? ExternalId { get; set; }
        [JsonPropertyName("qr")] public MpPosQr? Qr { get; set; }
    }

    private sealed class MpPosQr
    {
        [JsonPropertyName("image")] public string? Image { get; set; }
        [JsonPropertyName("template_document")] public string? TemplateDocument { get; set; }
        [JsonPropertyName("template_image")] public string? TemplateImage { get; set; }
    }

    private sealed class MpTerminalsListResponse
    {
        [JsonPropertyName("data")] public MpTerminalsListData? Data { get; set; }
    }

    private sealed class MpTerminalsListData
    {
        [JsonPropertyName("terminals")] public List<MpTerminalItem>? Terminals { get; set; }
    }

    private sealed class MpTerminalItem
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("pos_id")] public JsonElement? PosId { get; set; }
        [JsonPropertyName("store_id")] public JsonElement? StoreId { get; set; }
        [JsonPropertyName("external_pos_id")] public string? ExternalPosId { get; set; }
        [JsonPropertyName("operating_mode")] public string? OperatingMode { get; set; }
    }

    private sealed class MpOrderResponse
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("status")] public string? Status { get; set; }
        [JsonPropertyName("transactions")] public MpOrderTransactions? Transactions { get; set; }
    }

    private sealed class MpOrderTransactions
    {
        [JsonPropertyName("payments")] public List<MpOrderPayment>? Payments { get; set; }
    }

    private sealed class MpOrderPayment
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("status")] public string? Status { get; set; }
        [JsonPropertyName("payment_method")] public MpOrderPaymentMethod? PaymentMethod { get; set; }
        [JsonPropertyName("card")] public MpOrderCard? Card { get; set; }
    }

    private sealed class MpOrderPaymentMethod
    {
        [JsonPropertyName("type")] public string? Type { get; set; }
    }

    private sealed class MpOrderCard
    {
        [JsonPropertyName("last_four_digits")] public string? LastFourDigits { get; set; }
    }
}
