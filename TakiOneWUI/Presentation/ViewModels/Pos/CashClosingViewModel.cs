using TakiOneWUI.Modules.Reports.Services;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Pos;

public sealed class CashClosingViewModel : ViewModelBase
{
    private readonly CorteCajaService _corteService;
    private readonly ReporteCorteCajaService _reporteCorteService;
    private readonly PosTicketPrintService _ticketPrintService;
    private readonly ISessionContext _session;

    private TotalesConsolidadosCorteDto _totalesActuales = new(0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m);

    public CashClosingViewModel(
        CorteCajaService corteService,
        ReporteCorteCajaService reporteCorteService,
        PosTicketPrintService ticketPrintService,
        ISessionContext session)
    {
        _corteService = corteService;
        _reporteCorteService = reporteCorteService;
        _ticketPrintService = ticketPrintService;
        _session = session;
    }

    public ISessionContext Session => _session;

    public TotalesConsolidadosCorteDto TotalesActuales
    {
        get => _totalesActuales;
        private set
        {
            if (SetProperty(ref _totalesActuales, value))
            {
                OnPropertyChanged(nameof(IngresosEfectivoTotal));
                OnPropertyChanged(nameof(TarjetaYTransferenciaTotal));
                OnPropertyChanged(nameof(RetirosYSalidasTotal));
                OnPropertyChanged(nameof(DineroRestanteEsperado));
            }
        }
    }

    public decimal IngresosEfectivoTotal => _totalesActuales.IngresosEfectivo;
    public decimal TarjetaYTransferenciaTotal => _totalesActuales.TarjetaYTransferencia;
    public decimal RetirosYSalidasTotal => _totalesActuales.TotalRetirosYSalidasEfectivo;
    public decimal DineroRestanteEsperado => _totalesActuales.DineroRestanteEsperado;

    public TotalesConsolidadosCorteDto AplicarResumenPendiente(PendienteCorteCajaDto pendiente)
    {
        var totales = CorteCajaService.CalcularTotalesConsolidados(pendiente);
        TotalesActuales = totales;
        return totales;
    }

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

    public async Task<Result> ImprimirCorteActualAsync(
        decimal? efectivoContadoCapturado,
        string? observacionesCapturadas,
        CorteCajaDto? ultimoCorteCerrado = null,
        CancellationToken cancellationToken = default)
    {
        var cajaId = _session.CajaId ?? 0;
        if (cajaId <= 0)
            return Result.Fail(ErrorCodes.ValidationError, "No hay una estación de caja activa para imprimir.");

        if (ultimoCorteCerrado is not null && !efectivoContadoCapturado.HasValue)
        {
            var corteRes = await _reporteCorteService.GenerarPorCorteAsync(ultimoCorteCerrado.CorteCajaId, cancellationToken).ConfigureAwait(false);
            if (corteRes.IsFailure)
                return Result.Fail(corteRes.ErrorCode!, corteRes.ErrorMessage!);

            return await _ticketPrintService.ImprimirCorteCajaTermicoAsync(corteRes.Value!, cancellationToken).ConfigureAwait(false);
        }

        var pendRes = await _reporteCorteService.GenerarPendienteCajaAsync(cajaId, cancellationToken).ConfigureAwait(false);
        if (pendRes.IsFailure)
            return Result.Fail(pendRes.ErrorCode!, pendRes.ErrorMessage!);

        var rep = pendRes.Value!;
        var conteoCapturado = efectivoContadoCapturado.HasValue ? Math.Round(efectivoContadoCapturado.Value, 2, MidpointRounding.AwayFromZero) : (decimal?)null;
        var diferencia = conteoCapturado.HasValue ? CalcularDiferencia(rep.EfectivoEsperado, conteoCapturado.Value) : (decimal?)null;
        var obsFinal = string.IsNullOrWhiteSpace(observacionesCapturadas) ? rep.ObservacionesCierre : observacionesCapturadas.Trim();

        rep = rep with
        {
            UsuarioCierreNombre = !string.IsNullOrWhiteSpace(_session.NombreUsuario) ? _session.NombreUsuario! : rep.UsuarioCierreNombre,
            EfectivoContado = conteoCapturado,
            Diferencia = diferencia,
            ObservacionesCierre = obsFinal
        };

        return await _ticketPrintService.ImprimirCorteCajaTermicoAsync(rep, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result> ImprimirAcumuladoDiaAsync(CancellationToken cancellationToken = default)
    {
        if (!_session.SucursalId.HasValue || _session.SucursalId.Value <= 0)
            return Result.Fail(ErrorCodes.ValidationError, "No hay una sucursal activa para imprimir el acumulado del día.");

        var (inicioDiaUtc, finDiaUtc) = CorteCajaService.ObtenerRangoDiaLocalEnUtc();
        var acumuladoRes = await _reporteCorteService.GenerarResumenAcumuladoAsync(
            _session.SucursalId.Value,
            inicioDiaUtc,
            finDiaUtc,
            incluirPendienteCajaActual: true,
            cajaIdFiltro: _session.CajaId,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (acumuladoRes.IsFailure)
            return Result.Fail(acumuladoRes.ErrorCode!, acumuladoRes.ErrorMessage!);

        var rep = acumuladoRes.Value!;
        if ((rep.CantidadCortesConsolidados ?? 0) == 0)
            return Result.Fail(ErrorCodes.NotFound, "No hay cortes ni movimientos registrados en el día de hoy para imprimir.");

        return await _ticketPrintService.ImprimirCorteCajaTermicoAsync(rep, cancellationToken).ConfigureAwait(false);
    }
}
