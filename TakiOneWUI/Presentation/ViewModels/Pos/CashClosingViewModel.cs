using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Pos;

public sealed class CashClosingViewModel : ViewModelBase
{
    private readonly CorteCajaService _corteService;
    private readonly AperturaCajonService _cajonService;
    private readonly ISessionContext _session;

    public CashClosingViewModel(
        CorteCajaService corteService,
        AperturaCajonService cajonService,
        ISessionContext session)
    {
        _corteService = corteService;
        _cajonService = cajonService;
        _session = session;
    }

    public ISessionContext Session => _session;

    public Task<Result<PendienteCorteCajaDto>> ObtenerPendienteAsync() =>
        _corteService.ObtenerPendienteCorteAsync(_session.CajaId ?? 0);

    public Task<Result<CorteCajaDto>> EjecutarCorteAsync(decimal efectivoContado, string? observaciones) =>
        _corteService.EjecutarCorteCajaAsync(new EjecutarCorteCajaRequestDto(
            _session.CajaId ?? 0,
            _session.UsuarioId ?? 0,
            efectivoContado,
            observaciones));

    public Task<Result<long>> AbrirCajonManualAsync(string observacion) =>
        _cajonService.RegistrarYAbrirCajonAsync(new RegistrarAperturaCajonRequestDto(
            _session.CajaId ?? 0,
            _session.UsuarioId ?? 0,
            "MANUAL_SIN_VENTA",
            Observacion: observacion,
            EnviarPulsoFisico: true));

    public decimal CalcularDiferencia(decimal esperado, decimal contado) =>
        CorteCajaService.CalcularDiferenciaCierre(esperado, contado);
}
