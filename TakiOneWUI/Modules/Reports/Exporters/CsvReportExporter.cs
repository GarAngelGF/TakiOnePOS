using System.Text;

namespace TakiOneWUI.Modules.Reports.Exporters;

/// <summary>
/// Exportador CSV compatible con RFC-4180 y UTF-8 con BOM para apertura limpia en Excel/Sheets.
/// </summary>
public sealed class CsvReportExporter
{
    public string ExportarATexto(IReadOnlyList<string> encabezados, IReadOnlyList<IReadOnlyList<string>> filas)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", encabezados.Select(Escape)));

        foreach (var fila in filas)
        {
            sb.AppendLine(string.Join(",", fila.Select(Escape)));
        }

        return sb.ToString();
    }

    public async Task ExportarArchivoAsync(
        string rutaArchivo,
        IReadOnlyList<string> encabezados,
        IReadOnlyList<IReadOnlyList<string>> filas,
        CancellationToken cancellationToken = default)
    {
        var contenido = ExportarATexto(encabezados, filas);
        var dir = Path.GetDirectoryName(rutaArchivo);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        await File.WriteAllTextAsync(rutaArchivo, contenido, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), cancellationToken)
            .ConfigureAwait(false);
    }

    private static string Escape(string? valor)
    {
        if (string.IsNullOrEmpty(valor))
            return string.Empty;

        var needsQuotes = valor.Contains(',') || valor.Contains('"') || valor.Contains('\n') || valor.Contains('\r');
        return needsQuotes ? $"\"{valor.Replace("\"", "\"\"")}\"" : valor;
    }
}
