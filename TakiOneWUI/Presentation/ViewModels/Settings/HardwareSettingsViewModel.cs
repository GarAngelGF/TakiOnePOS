using TakiOneWUI.Infrastructure.Hardware.Printing;
using TakiOneWUI.Infrastructure.Platform.Storage;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Settings;

public sealed class HardwareSettingsViewModel : ViewModelBase
{
    private readonly CajaConfigService _cajaService;
    private readonly IPrinterService _printerService;
    private readonly ILocalImageStorageService _imageStorage;
    private readonly IWindowsStartupService _startupService;
    private readonly ILicenseService _licenseService;
    private readonly IAutoUpdateService _updateService;
    private readonly ISessionContext _session;

    public HardwareSettingsViewModel(
        CajaConfigService cajaService,
        IPrinterService printerService,
        ILocalImageStorageService imageStorage,
        IWindowsStartupService startupService,
        ILicenseService licenseService,
        IAutoUpdateService updateService,
        ISessionContext session)
    {
        _cajaService = cajaService;
        _printerService = printerService;
        _imageStorage = imageStorage;
        _startupService = startupService;
        _licenseService = licenseService;
        _updateService = updateService;
        _session = session;
    }

    public bool InicioAutomaticoHabilitado => _startupService.EstaHabilitado();
    public string HuellaHardware => _licenseService.ObtenerHuellaHardware();
    public bool EsAdministradorPrincipal => _session.EsAdministradorPrincipal;

    public IReadOnlyList<string> ListarImpresorasInstaladas() =>
        _printerService.ListarImpresorasInstaladas();

    public Task<Result<CajaConfigDto>> ObtenerCajaLocalAsync() =>
        _cajaService.ObtenerCajaLocalAsync(_session.SucursalId ?? 0);

    public Task<Result<NegocioConfigDto>> ObtenerNegocioAsync() =>
        _cajaService.ObtenerNegocioAsync(_session.NegocioId ?? 0);

    public Task<Result<NegocioConfigDto>> GuardarModoRedondeoPrecioAsync(string modoRedondeoPrecio) =>
        _cajaService.ActualizarModoRedondeoPrecioAsync(_session.NegocioId ?? 0, modoRedondeoPrecio);

    public string? ResolverRutaLogo(string? storedPath) =>
        _imageStorage.ResolverRutaAbsolutaExistente(storedPath);

    public Task<Result<string>> GuardarLogoLocalAsync(string sourceFilePath, string? previousStoredPath) =>
        _imageStorage.GuardarImagenAsync(sourceFilePath, LocalImageStorageService.BusinessFolder, previousStoredPath);

    public void EliminarLogoLocalSiExiste(string? storedPath) =>
        _imageStorage.EliminarImagenSiExiste(storedPath);

    public Task<Result<NegocioConfigDto>> GuardarConfiguracionAdminPrincipalAsync(
        bool permitirAperturaCajonSinVenta,
        string? ticketEncabezadoTexto,
        string? ticketPieTexto,
        string? logoImagenRuta,
        bool incluirLogoEnTicket) =>
        _cajaService.ActualizarConfiguracionAdminPrincipalAsync(
            _session.NegocioId ?? 0,
            _session.UsuarioId ?? 0,
            permitirAperturaCajonSinVenta,
            ticketEncabezadoTexto,
            ticketPieTexto,
            logoImagenRuta,
            incluirLogoEnTicket);

    public Task<Result<CajaConfigDto>> GuardarCajaSimplificadaAsync(
        CajaConfigDto actual,
        string nombreCaja,
        string? impresoraSeleccionada,
        short anchoPapelMm,
        bool imprimirTicketAutomatico,
        string tecladoVirtualModo,
        bool mostrarPadNumericoPos,
        bool mostrarCuadriculaRapidaPos,
        byte columnasCuadriculaPos)
    {
        var updated = actual with
        {
            NombreCaja = nombreCaja,
            ImpresoraModo = "SPOOLER",
            ImpresoraNombre = string.IsNullOrWhiteSpace(impresoraSeleccionada) ? null : impresoraSeleccionada.Trim(),
            ImpresoraPuertoOIp = null,
            AnchoPapelMm = anchoPapelMm is 58 or 80 ? anchoPapelMm : (short)80,
            ComandoAbrirCajonHex = DrawerTrigger.DefaultPulseHex,
            ImprimirTicketAutomatico = imprimirTicketAutomatico,
            TecladoVirtualModo = tecladoVirtualModo,
            MostrarPadNumericoPos = mostrarPadNumericoPos,
            MostrarCuadriculaRapidaPos = mostrarCuadriculaRapidaPos,
            ColumnasCuadriculaPos = columnasCuadriculaPos
        };

        return _cajaService.GuardarCajaAsync(updated);
    }

    public Result ConfigurarInicioAutomatico(bool habilitar) =>
        _startupService.ConfigurarInicioAutomatico(habilitar);

    public Task<Result<LicenseStatusDto>> ValidarLicenciaAsync() =>
        _licenseService.ValidarLicenciaAsync(_session.NegocioId ?? 0);

    public Task<Result<UpdateCheckResult>> VerificarActualizacionesAsync() =>
        _updateService.VerificarActualizacionAsync();
}
