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
    private readonly ReportDirectPrinter _directPrinter;
    private readonly CajaConfigService _cajaConfigService;
    private readonly ISessionContext _session;

    public CashCutReportViewModel(
        ReporteCorteCajaService corteService,
        ReportDirectPrinter directPrinter,
        CajaConfigService cajaConfigService,
        ISessionContext session)
    {
        _corteService = corteService;
        _directPrinter = directPrinter;
        _cajaConfigService = cajaConfigService;
        _session = session;
    }

    public long? SesionActualId => _session.SesionCajaId;

    public Task<Result<ReporteCorteCajaDto>> GenerarAsync(long sesionCajaId) =>
        _corteService.GenerarPorSesionAsync(sesionCajaId);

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
