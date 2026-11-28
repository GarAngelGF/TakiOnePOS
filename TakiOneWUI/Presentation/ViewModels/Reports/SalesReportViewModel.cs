using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Modules.Reports.Exporters;
using TakiOneWUI.Modules.Reports.Services;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Reports;

public sealed class SalesReportViewModel : ViewModelBase
{
    private readonly ReporteVentasService _reporteService;
    private readonly CsvReportExporter _csvExporter;
    private readonly PdfReportExporter _pdfExporter;
    private readonly ReportDirectPrinter _directPrinter;
    private readonly CajaConfigService _cajaConfigService;
    private readonly ISessionContext _session;

    public SalesReportViewModel(
        ReporteVentasService reporteService,
        CsvReportExporter csvExporter,
        PdfReportExporter pdfExporter,
        ReportDirectPrinter directPrinter,
        CajaConfigService cajaConfigService,
        ISessionContext session)
    {
        _reporteService = reporteService;
        _csvExporter = csvExporter;
        _pdfExporter = pdfExporter;
        _directPrinter = directPrinter;
        _cajaConfigService = cajaConfigService;
        _session = session;
    }

    public Task<Result<ReporteVentasSeparadoDto>> GenerarAsync(DateOnly desde, DateOnly hasta) =>
        _reporteService.GenerarAsync(_session.SucursalId ?? 0, desde, hasta);

    public Task<Result<IReadOnlyList<VentaPorProductoDto>>> GenerarVentaPorProductoAsync(DateTime desdeUtc, DateTime hastaUtc) =>
        _reporteService.GenerarVentaPorProductoAsync(_session.SucursalId ?? 0, desdeUtc, hastaUtc);

    public async Task<string> ExportarCsvAsync(ReporteVentasSeparadoDto rep)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "TakiOneReportes", $"Ventas_{rep.Desde:yyyyMMdd}_{rep.Hasta:yyyyMMdd}.csv");
        var headers = new[] { "Modalidad", "Fecha", "Folio", "Estado", "Ingreso", "Costo", "Ganancia" };
        var rows = rep.DetalleMostrador.Concat(rep.DetallePedidosAnticipo)
            .Select(r => (IReadOnlyList<string>)new[] { r.ModalidadVenta, r.FechaUtc?.ToString("yyyy-MM-dd") ?? "", r.Folio, r.Estado, r.IngresoVenta.ToString("0.00"), r.CostoTotal.ToString("0.00"), r.GananciaBruta.ToString("0.00") })
            .ToList();

        await _csvExporter.ExportarArchivoAsync(path, headers, rows);
        return path;
    }

    public async Task<string> ExportarPdfAsync(ReporteVentasSeparadoDto rep)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "TakiOneReportes", $"Ventas_{rep.Desde:yyyyMMdd}_{rep.Hasta:yyyyMMdd}.pdf");
        var lines = new List<string>
        {
            $"VENTAS MOSTRADOR -> Docs: {rep.VentasMostrador.CantidadDocumentos} | Ingresos: {rep.VentasMostrador.TotalIngresos:C2} | Ganancia: {rep.VentasMostrador.GananciaBruta:C2}",
            $"PEDIDOS ANTICIPO -> Docs: {rep.PedidosConAnticipo.CantidadDocumentos} | Cobrado: {rep.PedidosConAnticipo.TotalIngresos:C2} | Ganancia: {rep.PedidosConAnticipo.GananciaBruta:C2}",
            $"TOTAL COMBINADO  -> Ingresos: {rep.IngresoTotalCombinado:C2} | Ganancia Bruta: {rep.GananciaBrutaCombinada:C2}",
            ""
        };
        lines.AddRange(rep.DetalleMostrador.Select(x => $"[MOSTRADOR] {x.Folio} | {x.Estado} | Ing: {x.IngresoVenta:C2} | Gan: {x.GananciaBruta:C2}"));
        lines.AddRange(rep.DetallePedidosAnticipo.Select(x => $"[ANTICIPO]  {x.Folio} | {x.Estado} | Cob: {x.IngresoVenta:C2} | Gan: {x.GananciaBruta:C2}"));

        await _pdfExporter.ExportarArchivoAsync(path, "Reporte de Ventas Separado - TakiOne POS", $"Periodo: {rep.Desde:dd/MM/yyyy} - {rep.Hasta:dd/MM/yyyy}", lines);
        return path;
    }

    public async Task<Result> ImprimirDirectoSinCajonAsync(ReporteVentasSeparadoDto rep)
    {
        var cajaRes = await _cajaConfigService.ObtenerCajaLocalAsync(_session.SucursalId ?? 0);
        if (cajaRes.IsFailure)
            return Result.Fail(cajaRes.ErrorCode!, cajaRes.ErrorMessage!);

        var c = cajaRes.Value!;
        var settings = new PrinterSettings(c.ImpresoraModo, c.ImpresoraNombre, c.ImpresoraPuertoOIp, c.AnchoPapelMm, c.ComandoAbrirCajonHex);
        return await _directPrinter.ImprimirReporteVentasAsync(rep, settings);
    }
}
