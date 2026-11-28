using TakiOneWUI.Infrastructure.MercadoPago.Auth;
using TakiOneWUI.Infrastructure.MercadoPago.Gateway;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Settings;

/// <summary>
/// ViewModel de vinculación Mercado Pago Point (OAuth 2.0 + PKCE automático,
/// Stores, POS/QR, Terminales y Modo PDV/SELF_SERVICE/STANDALONE).
/// Nunca expone client_secret ni pide authorization_code manual.
/// </summary>
public sealed class MercadoPagoLinkViewModel : ViewModelBase
{
    private readonly OAuthSelfServiceClient _oauthClient;
    private readonly MercadoPagoGatewayClient _gateway;
    private readonly ISessionContext _session;

    public MercadoPagoLinkViewModel(
        OAuthSelfServiceClient oauthClient,
        MercadoPagoGatewayClient gateway,
        ISessionContext session)
    {
        _oauthClient = oauthClient;
        _gateway = gateway;
        _session = session;
    }

    public bool EsAdministrador => _session.EsAdministrador;
    public string NombreSucursalActual => _session.NombreSucursal ?? "Sucursal Principal";
    public string NombreCajaActual => _session.NombreCaja ?? "Caja 1";

    public Task<Result<LinkedAccountStatusDto>> ObtenerEstadoCuentaAsync(CancellationToken ct = default)
    {
        if (!_session.NegocioId.HasValue || _session.NegocioId.Value <= 0)
            return Task.FromResult(Result.Fail<LinkedAccountStatusDto>(ErrorCodes.Unauthorized, "No hay un negocio activo en sesión."));

        return _gateway.GetLinkedAccountStatusAsync(_session.NegocioId.Value, ct);
    }

    public Task<Result<OAuthSessionStatusDto>> ConectarConMercadoPagoAsync(
        Func<Uri, Task<bool>>? browserLauncher = null,
        CancellationToken ct = default)
    {
        if (!_session.EsAdministrador)
            return Task.FromResult(Result.Fail<OAuthSessionStatusDto>(ErrorCodes.Forbidden, "Solo un administrador puede vincular Mercado Pago."));

        if (!_session.NegocioId.HasValue || !_session.SucursalId.HasValue || !_session.UsuarioId.HasValue)
            return Task.FromResult(Result.Fail<OAuthSessionStatusDto>(ErrorCodes.Unauthorized, "Contexto de sesión incompleto."));

        return _oauthClient.ConectarCuentaAutomaticoAsync(
            _session.NegocioId.Value,
            _session.SucursalId.Value,
            _session.UsuarioId.Value,
            browserLauncher,
            ct);
    }

    public Task<Result<LinkedAccountStatusDto>> RenovarTokenAhoraAsync(CancellationToken ct = default)
    {
        if (!_session.EsAdministrador || !_session.NegocioId.HasValue || !_session.UsuarioId.HasValue)
            return Task.FromResult(Result.Fail<LinkedAccountStatusDto>(ErrorCodes.Forbidden, "Requiere sesión de administrador."));

        return _gateway.ForceRefreshAccountAsync(_session.NegocioId.Value, _session.UsuarioId.Value, ct);
    }

    public Task<Result<bool>> DesvincularCuentaAsync(CancellationToken ct = default)
    {
        if (!_session.EsAdministrador || !_session.NegocioId.HasValue || !_session.UsuarioId.HasValue)
            return Task.FromResult(Result.Fail<bool>(ErrorCodes.Forbidden, "Requiere sesión de administrador."));

        return _gateway.RevokeAccountAsync(_session.NegocioId.Value, _session.UsuarioId.Value, ct);
    }

    public Task<Result<List<MpStoreDto>>> ListarSucursalesMpAsync(CancellationToken ct = default)
    {
        if (!_session.NegocioId.HasValue)
            return Task.FromResult(Result.Fail<List<MpStoreDto>>(ErrorCodes.Unauthorized, "Sin negocio en sesión."));

        return _gateway.ListStoresAsync(_session.NegocioId.Value, ct);
    }

    public Task<Result<MpStoreDto>> CrearOVincularSucursalMpAsync(
        string? existingStoreIdMp,
        string? nombre,
        string? streetNumber,
        string? streetName,
        string? cityName,
        string? stateName,
        CancellationToken ct = default)
    {
        if (!_session.EsAdministrador || !_session.NegocioId.HasValue || !_session.SucursalId.HasValue || !_session.UsuarioId.HasValue)
            return Task.FromResult(Result.Fail<MpStoreDto>(ErrorCodes.Forbidden, "Requiere sesión de administrador."));

        return _gateway.CreateOrLinkStoreAsync(
            _session.NegocioId.Value,
            _session.SucursalId.Value,
            _session.UsuarioId.Value,
            existingStoreIdMp,
            nombre,
            streetNumber,
            streetName,
            cityName,
            stateName,
            ct);
    }

    public Task<Result<List<MpPosDto>>> ListarCajasPosMpAsync(string? storeIdMp = null, CancellationToken ct = default)
    {
        if (!_session.NegocioId.HasValue)
            return Task.FromResult(Result.Fail<List<MpPosDto>>(ErrorCodes.Unauthorized, "Sin negocio en sesión."));

        return _gateway.ListPosAsync(_session.NegocioId.Value, storeIdMp, ct);
    }

    public Task<Result<MpPosDto>> CrearOVincularCajaPosMpAsync(
        string storeIdMp,
        string? existingPosIdMp,
        string? nombre,
        CancellationToken ct = default)
    {
        if (!_session.EsAdministrador || !_session.NegocioId.HasValue || !_session.SucursalId.HasValue ||
            !_session.CajaId.HasValue || !_session.UsuarioId.HasValue)
            return Task.FromResult(Result.Fail<MpPosDto>(ErrorCodes.Forbidden, "Requiere sesión de administrador y caja activa."));

        return _gateway.CreateOrLinkPosAsync(
            _session.NegocioId.Value,
            _session.SucursalId.Value,
            _session.CajaId.Value,
            _session.UsuarioId.Value,
            storeIdMp,
            existingPosIdMp,
            nombre,
            fixedAmount: false,
            ct);
    }

    public Task<Result<List<MpTerminalDto>>> DetectarTerminalesAsync(string? storeIdMp = null, string? posIdMp = null, CancellationToken ct = default)
    {
        if (!_session.NegocioId.HasValue || !_session.SucursalId.HasValue || !_session.UsuarioId.HasValue)
            return Task.FromResult(Result.Fail<List<MpTerminalDto>>(ErrorCodes.Unauthorized, "Contexto de sesión incompleto."));

        return _gateway.DiscoverTerminalsAsync(_session.NegocioId.Value, _session.SucursalId.Value, _session.UsuarioId.Value, storeIdMp, posIdMp, ct);
    }

    public Task<Result<MpTerminalDto>> AsignarTerminalACajaActualAsync(string deviceId, string? alias = null, CancellationToken ct = default)
    {
        if (!_session.EsAdministrador || !_session.NegocioId.HasValue || !_session.SucursalId.HasValue ||
            !_session.CajaId.HasValue || !_session.UsuarioId.HasValue)
            return Task.FromResult(Result.Fail<MpTerminalDto>(ErrorCodes.Forbidden, "Requiere sesión de administrador y caja activa."));

        return _gateway.AssignTerminalToCajaAsync(
            deviceId, _session.NegocioId.Value, _session.SucursalId.Value, _session.CajaId.Value, _session.UsuarioId.Value, alias, ct);
    }

    public Task<Result<MpTerminalDto>> CambiarModoOperacionAsync(string deviceId, string operatingMode, CancellationToken ct = default)
    {
        if (!_session.EsAdministrador || !_session.NegocioId.HasValue || !_session.UsuarioId.HasValue)
            return Task.FromResult(Result.Fail<MpTerminalDto>(ErrorCodes.Forbidden, "Requiere sesión de administrador."));

        return _gateway.UpdateOperatingModeAsync(deviceId, _session.NegocioId.Value, _session.UsuarioId.Value, operatingMode, ct);
    }
}
