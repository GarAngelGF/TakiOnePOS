using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Modules.Reports.Exporters;
using TakiOneWUI.Modules.Reports.Services;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Reports;

public sealed class CashCutReportViewModel : ViewModelBase
{
    private readonly ReporteCorteCajaService _corteService;
    private readonly ReporteGastosService _gastosService;
    private readonly ReportDirectPrinter _directPrinter;
    private readonly CajaConfigService _cajaConfigService;
    private readonly ISessionContext _session;

    public CashCutReportViewModel(
        ReporteCorteCajaService corteService,
        ReporteGastosService gastosService,
        ReportDirectPrinter directPrinter,
        CajaConfigService cajaConfigService,
        ISessionContext session)
    {
        _corteService = corteService;
        _gastosService = gastosService;
        _directPrinter = directPrinter;
        _cajaConfigService = cajaConfigService;
        _session = session;
    }

    public int CajaActualId => _session.CajaId ?? 0;

    public Task<Result<IReadOnlyList<ResumenCorteHistorialDto>>> ListarCortesAsync(DateTime? desdeUtc, DateTime? hastaUtc) =>
        _corteService.ListarCortesAsync(_session.SucursalId ?? 0, desdeUtc, hastaUtc);

    public Task<Result<ReporteCorteCajaDto>> GenerarPorCorteAsync(long corteCajaId) =>
        _corteService.GenerarPorCorteAsync(corteCajaId);

    public Task<Result<ReporteCorteCajaDto>> GenerarPendienteActualAsync() =>
        _corteService.GenerarPendienteCajaAsync(_session.CajaId ?? 0);

    public Task<Result<ReporteGastosDto>> GenerarFlujoEfectivoAsync(DateTime desdeUtc, DateTime hastaUtc) =>
        _gastosService.GenerarAsync(_session.SucursalId ?? 0, desdeUtc, hastaUtc);

    public async Task<Result> ImprimirSinCajonAsync(ReporteCorteCajaDto corte)
    {
        var cajaRes = await _cajaConfigService.ObtenerCajaLocalAsync(_session.SucursalId ?? 0);
        if (cajaRes.IsFailure)
            return Result.Fail(cajaRes.ErrorCode!, cajaRes.ErrorMessage!);

        var c = cajaRes.Value!;
        var settings = new PrinterSettings(c.ImpresoraModo, c.ImpresoraNombre, c.ImpresoraPuertoOIp, c.AnchoPapelMm, c.ComandoAbrirCajonHex);
        return await _directPrinter.ImprimirCorteCajaAsync(corte, settings);
    }
}
