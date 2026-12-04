using TakiOneWUI.Modules.Reports.Exporters;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Modules.Suppliers.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Reports;

public sealed class SuppliersHistoryViewModel : ViewModelBase
{
    private readonly ProveedorService _proveedorService;
    private readonly ISessionContext _session;
    private readonly CsvReportExporter _csvExporter;
    private readonly PdfReportExporter _pdfExporter;

    public SuppliersHistoryViewModel(
        ProveedorService proveedorService,
        ISessionContext session,
        CsvReportExporter csvExporter,
        PdfReportExporter pdfExporter)
    {
        _proveedorService = proveedorService;
        _session = session;
        _csvExporter = csvExporter;
        _pdfExporter = pdfExporter;
    }

    public Task<Result<IReadOnlyList<ProveedorDto>>> ListarAsync(string? termino = null, bool incluirInactivos = true) =>
        _proveedorService.ListarAsync(_session.NegocioId ?? 0, termino, incluirInactivos);

    public Task<Result<ProveedorDto>> ActualizarAsync(
        int proveedorId,
        string nombreComercial,
        string? contacto,
        string telefono,
        string? correo,
        string? rfc,
        string? notas,
        bool activo) =>
        _proveedorService.GuardarAsync(new GuardarProveedorRequestDto(
            proveedorId,
            _session.NegocioId ?? 0,
            nombreComercial,
            contacto,
            telefono,
            correo,
            rfc,
            notas,
            activo));

    public Task<Result> CambiarEstadoAsync(int proveedorId, bool activo) =>
        _proveedorService.CambiarEstadoAsync(_session.NegocioId ?? 0, proveedorId, activo);

    public async Task<string> ExportarCsvAsync(IReadOnlyList<ProveedorDto> proveedores)
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "TakiOneReportes",
            $"Proveedores_{DateTime.Now:yyyyMMdd_HHmm}.csv");

        var headers = new[] { "ProveedorId", "NombreComercial", "Contacto", "Telefono", "Correo", "RFC", "Estado", "Notas" };
        var rows = proveedores.Select(p => (IReadOnlyList<string>)new[]
        {
            p.ProveedorId.ToString(),
            p.NombreComercial,
            p.NombreContacto ?? string.Empty,
            p.Telefono,
            p.Correo ?? string.Empty,
            p.Rfc ?? string.Empty,
            p.Activo ? "ACTIVO" : "INACTIVO",
            p.Notas ?? string.Empty
        }).ToList();

        await _csvExporter.ExportarArchivoAsync(path, headers, rows);
        return path;
    }

    public async Task<string> ExportarPdfAsync(IReadOnlyList<ProveedorDto> proveedores)
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "TakiOneReportes",
            $"Proveedores_{DateTime.Now:yyyyMMdd_HHmm}.pdf");

        var activos = proveedores.Count(p => p.Activo);
        var lines = new List<string>
        {
            $"TOTAL PROVEEDORES: {proveedores.Count} | ACTIVOS: {activos} | INACTIVOS: {proveedores.Count - activos}",
            ""
        };

        foreach (var p in proveedores)
        {
            lines.Add($"[{ (p.Activo ? "ACTIVO" : "INACTIVO") }] {p.NombreComercial} | Tel: {p.Telefono} | Contacto: {p.NombreContacto ?? "-"} | RFC: {p.Rfc ?? "-"}");
        }

        await _pdfExporter.ExportarArchivoAsync(
            path,
            "Directorio e Historial de Proveedores - TakiOne POS",
            $"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}",
            lines);

        return path;
    }
}
