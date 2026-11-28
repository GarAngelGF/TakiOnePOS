using TakiOneWUI.Modules.Sales.CashSessions;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Pos;

public sealed class CashSessionViewModel : ViewModelBase
{
    private readonly SesionCajaService _sesionService;
    private readonly AperturaCajonService _cajonService;
    private readonly ISessionContext _session;

    public CashSessionViewModel(
        SesionCajaService sesionService,
        AperturaCajonService cajonService,
        ISessionContext session)
    {
        _sesionService = sesionService;
        _cajonService = cajonService;
        _session = session;
    }

    public Task<Result<SesionCajaDto?>> ObtenerActivaAsync() =>
        _sesionService.ObtenerSesionAbiertaAsync(_session.CajaId ?? 0);

    public Task<Result<SesionCajaDto>> AbrirAsync(decimal fondoInicial) =>
        _sesionService.AbrirSesionAsync(new AbrirSesionCajaRequestDto(
            _session.CajaId ?? 0,
            _session.UsuarioId ?? 0,
            fondoInicial));

    public Task<Result<SesionCajaDto>> CerrarAsync(long sesionCajaId, decimal efectivoContado, string? obs) =>
        _sesionService.CerrarSesionAsync(new CerrarSesionCajaRequestDto(
            sesionCajaId,
            _session.UsuarioId ?? 0,
            efectivoContado,
            obs));

    public Task<Result<long>> AbrirCajonManualAsync(long sesionCajaId, string observacion) =>
        _cajonService.RegistrarYAbrirCajonAsync(new RegistrarAperturaCajonRequestDto(
            sesionCajaId,
            _session.UsuarioId ?? 0,
            "MANUAL_SIN_VENTA",
            Observacion: observacion,
            EnviarPulsoFisico: true));
}
