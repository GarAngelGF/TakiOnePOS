using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Modules.Reports.Services;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Reports;

public sealed class CashCutReportViewModel : ViewModelBase
{
    private readonly ReporteCorteCajaService _corteService;
    private readonly PosTicketPrintService _ticketPrintService;
    private readonly ISessionContext _session;

    public CashCutReportViewModel(
        ReporteCorteCajaService corteService,
        PosTicketPrintService ticketPrintService,
        ISessionContext session)
    {
        _corteService = corteService;
        _ticketPrintService = ticketPrintService;
        _session = session;
    }

    public int CajaActualId => _session.CajaId ?? 0;

    public Task<Result<IReadOnlyList<ResumenCorteHistorialDto>>> ListarCortesAsync(DateTime? desdeUtc, DateTime? hastaUtc) =>
        _corteService.ListarCortesAsync(_session.SucursalId ?? 0, desdeUtc, hastaUtc);

    public Task<Result<ReporteCorteCajaDto>> GenerarPorCorteAsync(long corteCajaId) =>
        _corteService.GenerarPorCorteAsync(corteCajaId);

    public Task<Result<ReporteCorteCajaDto>> GenerarPendienteActualAsync() =>
        _corteService.GenerarPendienteCajaAsync(_session.CajaId ?? 0);

    public Task<Result<ReporteCorteCajaDto>> GenerarResumenGeneralPeriodoAsync(
        DateTime? desdeUtc,
        DateTime? hastaUtc,
        bool incluirPendienteActual = false) =>
        _corteService.GenerarResumenAcumuladoAsync(
            _session.SucursalId ?? 0,
            desdeUtc,
            hastaUtc,
            incluirPendienteCajaActual: incluirPendienteActual,
            cajaIdFiltro: null);

    public TotalesConsolidadosCorteDto CalcularTotalesKpi(ReporteCorteCajaDto reporte) =>
        ReporteCorteCajaService.CalcularTotalesConsolidados(reporte);

    public Task<Result> ImprimirSinCajonAsync(ReporteCorteCajaDto corte) =>
        _ticketPrintService.ImprimirCorteCajaTermicoAsync(corte);
}
