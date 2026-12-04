using TakiOneWUI.Modules.Reports.Exporters;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.PurchasesReturns;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Modules.Suppliers.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Reports;

public sealed class PurchasesHistoryViewModel : ViewModelBase
{
    private readonly CompraService _compraService;
    private readonly ProveedorService _proveedorService;
    private readonly ISessionContext _session;
    private readonly CsvReportExporter _csvExporter;
    private readonly PdfReportExporter _pdfExporter;

    public PurchasesHistoryViewModel(
        CompraService compraService,
        ProveedorService proveedorService,
        ISessionContext session,
        CsvReportExporter csvExporter,
        PdfReportExporter pdfExporter)
    {
        _compraService = compraService;
        _proveedorService = proveedorService;
        _session = session;
        _csvExporter = csvExporter;
        _pdfExporter = pdfExporter;
    }

    public Task<Result<IReadOnlyList<ProveedorDto>>> ListarProveedoresAsync() =>
        _proveedorService.ListarAsync(_session.NegocioId ?? 0, incluirInactivos: true);

    public Task<Result<IReadOnlyList<CompraDto>>> ListarComprasAsync(
        DateOnly desde,
        DateOnly hasta,
        int? proveedorId = null)
    {
        var desdeUtc = desde.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
        var hastaUtc = hasta.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Local).ToUniversalTime();
        return _compraService.ListarAsync(_session.SucursalId ?? 0, desdeUtc, hastaUtc, proveedorId);
    }

    public async Task<string> ExportarCsvAsync(
        DateOnly desde,
        DateOnly hasta,
        IReadOnlyList<CompraDto> compras)
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "TakiOneReportes",
            $"HistorialCompras_{desde:yyyyMMdd}_{hasta:yyyyMMdd}.csv");

        var headers = new[] { "CompraId", "FechaLocal", "Proveedor", "FolioDocumento", "PagoDesdeCaja", "Estado", "Total", "Productos" };
        var rows = compras.Select(c =>
        {
            var local = DateTime.SpecifyKind(c.FechaCompraUtc, DateTimeKind.Utc).ToLocalTime();
            var productos = c.Detalles is null
                ? string.Empty
                : string.Join(" | ", c.Detalles.Select(d => $"{d.CodigoProducto} {d.ProductoNombre} x{d.Cantidad:0.###} ({d.Subtotal:0.00})"));

            return (IReadOnlyList<string>)new[]
            {
                c.CompraId.ToString(),
                local.ToString("yyyy-MM-dd HH:mm"),
                c.ProveedorNombre,
                c.FolioDocumento ?? string.Empty,
                c.PagadaDesdeCaja ? "SI" : "NO",
                c.Estado,
                c.TotalCompra.ToString("0.00"),
                productos
            };
        }).ToList();

        await _csvExporter.ExportarArchivoAsync(path, headers, rows);
        return path;
    }

    public async Task<string> ExportarPdfAsync(
        DateOnly desde,
        DateOnly hasta,
        IReadOnlyList<CompraDto> compras)
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "TakiOneReportes",
            $"HistorialCompras_{desde:yyyyMMdd}_{hasta:yyyyMMdd}.pdf");

        var total = compras.Sum(c => c.TotalCompra);
        var pagadasCaja = compras.Where(c => c.PagadaDesdeCaja).Sum(c => c.TotalCompra);

        var lines = new List<string>
        {
            $"TOTAL COMPRAS: {compras.Count} | MONTO TOTAL: {total:C2} | PAGADO DESDE CAJA: {pagadasCaja:C2}",
            ""
        };

        foreach (var c in compras)
        {
            var local = DateTime.SpecifyKind(c.FechaCompraUtc, DateTimeKind.Utc).ToLocalTime();
            lines.Add($"#{c.CompraId} | {local:dd/MM/yyyy HH:mm} | {c.ProveedorNombre} | {(c.PagadaDesdeCaja ? "Caja" : "Externo")} | {c.TotalCompra:C2}");
            if (c.Detalles is not null)
            {
                foreach (var d in c.Detalles)
                    lines.Add($"   - [{d.CodigoProducto}] {d.ProductoNombre}: {d.Cantidad:0.###} x {d.CostoUnitario:C2} = {d.Subtotal:C2}");
            }
        }

        await _pdfExporter.ExportarArchivoAsync(
            path,
            "Historial de Compras - TakiOne POS",
            $"Periodo: {desde:dd/MM/yyyy} - {hasta:dd/MM/yyyy}",
            lines);

        return path;
    }
}
