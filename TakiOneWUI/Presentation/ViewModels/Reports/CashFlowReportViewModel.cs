using TakiOneWUI.Infrastructure.Hardware.Printing;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Modules.Reports.Exporters;
using TakiOneWUI.Modules.Reports.Services;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Reports;

/// <summary>
/// ViewModel de solo lectura/auditoría para consultar, filtrar, exportar e imprimir
/// el historial completo de movimientos de Flujo de Efectivo en Reportes y Auditoría.
/// </summary>
public sealed class CashFlowReportViewModel : ViewModelBase
{
    private readonly ReporteGastosService _gastosService;
    private readonly CsvReportExporter _csvExporter;
    private readonly ReportDirectPrinter _directPrinter;
    private readonly CajaConfigService _cajaConfigService;
    private readonly ISessionContext _session;

    public CashFlowReportViewModel(
        ReporteGastosService gastosService,
        CsvReportExporter csvExporter,
        ReportDirectPrinter directPrinter,
        CajaConfigService cajaConfigService,
        ISessionContext session)
    {
        _gastosService = gastosService;
        _csvExporter = csvExporter;
        _directPrinter = directPrinter;
        _cajaConfigService = cajaConfigService;
        _session = session;
    }

    public Task<Result<ReporteGastosDto>> ConsultarAsync(
        DateTime desdeUtc,
        DateTime hastaUtc,
        string? naturalezaFiltro = null,
        bool incluirAutomaticos = false,
        string estadoCorte = "TODOS") =>
        _gastosService.GenerarAuditoriaAsync(
            _session.SucursalId ?? 0,
            desdeUtc,
            hastaUtc,
            naturalezaFiltro,
            incluirAutomaticos,
            estadoCorte);

    public async Task<string> ExportarCsvAsync(ReporteGastosDto reporte)
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "TakiOneReportes",
            $"FlujoEfectivo_{reporte.DesdeUtc.ToLocalTime():yyyyMMdd}_{reporte.HastaUtc.ToLocalTime():yyyyMMdd}.csv");

        var headers = new[]
        {
            "Id", "FechaHora", "Caja", "Naturaleza", "Categoria", "Concepto",
            "MontoNeto", "SaldoPrevio", "SaldoPosterior", "Usuario", "Autorizo", "Corte"
        };

        var rows = reporte.Movimientos
            .Select(m => (IReadOnlyList<string>)new[]
            {
                m.MovimientoCajaId.ToString(),
                m.FechaHoraLocalTexto,
                m.NombreCaja,
                m.NaturalezaNombre,
                m.CategoriaNombre,
                m.Concepto,
                m.MontoNeto.ToString("0.00"),
                m.SaldoPrevio.ToString("0.00"),
                m.SaldoPosterior.ToString("0.00"),
                m.UsuarioNombre,
                m.AutorizadoPorNombre ?? string.Empty,
                m.EstadoCorteTexto
            })
            .ToList();

        await _csvExporter.ExportarArchivoAsync(path, headers, rows);
        return path;
    }

    public async Task<Result> ImprimirSinCajonAsync(ReporteGastosDto reporte)
    {
        var cajaRes = await _cajaConfigService.ObtenerCajaLocalAsync(_session.SucursalId ?? 0);
        if (cajaRes.IsFailure)
            return Result.Fail(cajaRes.ErrorCode!, cajaRes.ErrorMessage!);

        var c = cajaRes.Value!;
        var settings = new PrinterSettings("SPOOLER", c.ImpresoraNombre, null, c.AnchoPapelMm, DrawerTrigger.DefaultPulseHex);
        return await _directPrinter.ImprimirReporteFlujoEfectivoAsync(reporte, settings);
    }
}
