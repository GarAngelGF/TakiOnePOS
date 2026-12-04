using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Pos;

public sealed class CashClosingViewModel : ViewModelBase
{
    private readonly CorteCajaService _corteService;
    private readonly ISessionContext _session;

    public CashClosingViewModel(
        CorteCajaService corteService,
        ISessionContext session)
    {
        _corteService = corteService;
        _session = session;
    }

    public ISessionContext Session => _session;

    public Task<Result<PendienteCorteCajaDto>> ObtenerPendienteAsync() =>
        _corteService.ObtenerPendienteCorteAsync(_session.CajaId ?? 0);

    public Task<Result<IReadOnlyList<CorteCajaDto>>> ListarCortesAutomaticosPendientesAsync() =>
        _corteService.ListarCortesPendientesConteoAsync(_session.SucursalId ?? 0, _session.CajaId);

    public Task<Result<CorteCajaDto>> RegistrarConteoAutomaticoAsync(
        long corteCajaId,
        decimal efectivoContado,
        string? observaciones) =>
        _corteService.RegistrarConteoCorteAutomaticoAsync(
            corteCajaId,
            _session.UsuarioId ?? 0,
            efectivoContado,
            observaciones);

    public Task<Result<CorteCajaDto>> EjecutarCorteAsync(decimal efectivoContado, string? observaciones) =>
        _corteService.EjecutarCorteCajaAsync(new EjecutarCorteCajaRequestDto(
            _session.CajaId ?? 0,
            _session.UsuarioId ?? 0,
            efectivoContado,
            observaciones));

    public decimal CalcularDiferencia(decimal esperado, decimal contado) =>
        CorteCajaService.CalcularDiferenciaCierre(esperado, contado);
}
