using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Settings;

public sealed class HardwareSettingsViewModel : ViewModelBase
{
    private readonly CajaConfigService _cajaService;
    private readonly IWindowsStartupService _startupService;
    private readonly ILicenseService _licenseService;
    private readonly IAutoUpdateService _updateService;
    private readonly ISessionContext _session;

    public HardwareSettingsViewModel(
        CajaConfigService cajaService,
        IWindowsStartupService startupService,
        ILicenseService licenseService,
        IAutoUpdateService updateService,
        ISessionContext session)
    {
        _cajaService = cajaService;
        _startupService = startupService;
        _licenseService = licenseService;
        _updateService = updateService;
        _session = session;
    }

    public bool InicioAutomaticoHabilitado => _startupService.EstaHabilitado();
    public string HuellaHardware => _licenseService.ObtenerHuellaHardware();

    public Task<Result<CajaConfigDto>> ObtenerCajaLocalAsync() =>
        _cajaService.ObtenerCajaLocalAsync(_session.SucursalId ?? 0);

    public Task<Result<CajaConfigDto>> GuardarCajaAsync(CajaConfigDto dto) =>
        _cajaService.GuardarCajaAsync(dto);

    public Result ConfigurarInicioAutomatico(bool habilitar) =>
        _startupService.ConfigurarInicioAutomatico(habilitar);

    public Task<Result<LicenseStatusDto>> ValidarLicenciaAsync() =>
        _licenseService.ValidarLicenciaAsync(_session.NegocioId ?? 0);

    public Task<Result<UpdateCheckResult>> VerificarActualizacionesAsync() =>
        _updateService.VerificarActualizacionAsync();
}
