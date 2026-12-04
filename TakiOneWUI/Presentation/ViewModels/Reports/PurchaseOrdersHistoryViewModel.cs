using TakiOneWUI.Modules.Reports.Exporters;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Modules.Suppliers.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Reports;

public sealed class PurchaseOrdersHistoryViewModel : ViewModelBase
{
    private readonly OrdenCompraService _ordenService;
    private readonly ProveedorService _proveedorService;
    private readonly ISessionContext _session;
    private readonly CsvReportExporter _csvExporter;
    private readonly PdfReportExporter _pdfExporter;

    public PurchaseOrdersHistoryViewModel(
        OrdenCompraService ordenService,
        ProveedorService proveedorService,
        ISessionContext session,
        CsvReportExporter csvExporter,
        PdfReportExporter pdfExporter)
    {
        _ordenService = ordenService;
        _proveedorService = proveedorService;
        _session = session;
        _csvExporter = csvExporter;
        _pdfExporter = pdfExporter;
    }

    public Task<Result<IReadOnlyList<ProveedorDto>>> ListarProveedoresAsync() =>
        _proveedorService.ListarAsync(_session.NegocioId ?? 0, incluirInactivos: true);

    public Task<Result<IReadOnlyList<OrdenCompraDto>>> ListarOrdenesAsync(
        DateOnly desde,
        DateOnly hasta,
        int? proveedorId = null,
        string? estado = null)
    {
        var desdeUtc = desde.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
        var hastaUtc = hasta.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Local).ToUniversalTime();
        return _ordenService.ListarAsync(_session.SucursalId ?? 0, proveedorId, estado, desdeUtc, hastaUtc);
    }

    public Task<Result> CambiarEstadoAsync(long ordenId, string nuevoEstado) =>
        _ordenService.ActualizarEstadoAsync(ordenId, nuevoEstado);

    public async Task<string> ExportarCsvAsync(
        DateOnly desde,
        DateOnly hasta,
        IReadOnlyList<OrdenCompraDto> ordenes)
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "TakiOneReportes",
            $"OrdenesCompra_{desde:yyyyMMdd}_{hasta:yyyyMMdd}.csv");

        var headers = new[] { "Folio", "FechaEmision", "EntregaEstimada", "Proveedor", "Estado", "TotalEstimado", "Partidas" };
        var rows = ordenes.Select(o =>
        {
            var local = DateTime.SpecifyKind(o.FechaEmisionUtc, DateTimeKind.Utc).ToLocalTime();
            var partidas = string.Join(" | ", o.Detalles.Select(d => $"{d.CodigoProducto} {d.ProductoNombre} x{d.CantidadSolicitada:0.###}"));
            return (IReadOnlyList<string>)new[]
            {
                o.FolioOrden,
                local.ToString("yyyy-MM-dd HH:mm"),
                o.FechaEstimadaEntrega?.ToString("yyyy-MM-dd") ?? string.Empty,
                o.ProveedorNombre,
                o.Estado,
                o.TotalEstimado.ToString("0.00"),
                partidas
            };
        }).ToList();

        await _csvExporter.ExportarArchivoAsync(path, headers, rows);
        return path;
    }

    public async Task<string> ExportarPdfAsync(
        DateOnly desde,
        DateOnly hasta,
        IReadOnlyList<OrdenCompraDto> ordenes)
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "TakiOneReportes",
            $"OrdenesCompra_{desde:yyyyMMdd}_{hasta:yyyyMMdd}.pdf");

        var lines = new List<string>
        {
            $"TOTAL ORDENES: {ordenes.Count} | MONTO ESTIMADO: {ordenes.Sum(o => o.TotalEstimado):C2}",
            ""
        };

        foreach (var o in ordenes)
        {
            var local = DateTime.SpecifyKind(o.FechaEmisionUtc, DateTimeKind.Utc).ToLocalTime();
            lines.Add($"{o.FolioOrden} | {local:dd/MM/yyyy} | {o.ProveedorNombre} | {o.Estado} | {o.TotalEstimado:C2}");
            foreach (var d in o.Detalles)
                lines.Add($"   - [{d.CodigoProducto}] {d.ProductoNombre}: {d.CantidadSolicitada:0.###} x {d.CostoUnitarioEstimado:C2} = {d.SubtotalEstimado:C2}");
        }

        await _pdfExporter.ExportarArchivoAsync(
            path,
            "Historial de Ordenes de Compra - TakiOne POS",
            $"Periodo: {desde:dd/MM/yyyy} - {hasta:dd/MM/yyyy}",
            lines);

        return path;
    }
}
