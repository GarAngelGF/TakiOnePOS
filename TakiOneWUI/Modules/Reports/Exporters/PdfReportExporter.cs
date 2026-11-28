using System.Globalization;
using System.Text;

namespace TakiOneWUI.Modules.Reports.Exporters;

/// <summary>
/// Generador nativo de reportes PDF 1.4 limpios y minimalistas (sin dependencias externas).
/// </summary>
public sealed class PdfReportExporter
{
    public byte[] GenerarPdfBytes(string titulo, string subtitulo, IReadOnlyList<string> lineasContenido)
    {
        const int maxLinesPerPage = 44;
        var paginas = new List<List<string>>();
        var todasLasLineas = new List<string>
        {
            titulo,
            subtitulo,
            new string('-', 86)
        };
        todasLasLineas.AddRange(lineasContenido);

        for (var i = 0; i < todasLasLineas.Count; i += maxLinesPerPage)
        {
            paginas.Add(todasLasLineas.Skip(i).Take(maxLinesPerPage).ToList());
        }

        if (paginas.Count == 0)
            paginas.Add(new List<string> { titulo });

        // Objetos PDF: 1=Catalog, 2=Pages, 3=Font Helvetica, luego por cada página: PageObj + ContentObj
        var objects = new List<string>
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n"
        };

        var kidsRefs = new StringBuilder();
        var nextObjId = 4;
        var pageObjs = new List<(int PageId, int ContentId, string Stream)>();

        foreach (var pageLines in paginas)
        {
            var pageId = nextObjId++;
            var contentId = nextObjId++;
            kidsRefs.Append(CultureInfo.InvariantCulture, $"{pageId} 0 R ");

            var stream = new StringBuilder();
            stream.AppendLine("BT");
            stream.AppendLine("/F1 10 Tf");
            stream.AppendLine("42 756 Td");
            stream.AppendLine("15 TL");

            for (var idx = 0; idx < pageLines.Count; idx++)
            {
                var safe = EscapePdfText(pageLines[idx]);
                stream.AppendLine(idx == 0 ? $"({safe}) Tj" : $"T* ({safe}) Tj");
            }

            stream.AppendLine("ET");
            pageObjs.Add((pageId, contentId, stream.ToString()));
        }

        objects.Add($"2 0 obj\n<< /Type /Pages /Kids [{kidsRefs}] /Count {pageObjs.Count} >>\nendobj\n");
        objects.Add("3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>\nendobj\n");

        foreach (var (pageId, contentId, stream) in pageObjs)
        {
            objects.Add($"{pageId} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentId} 0 R >>\nendobj\n");
            var streamBytes = Encoding.Latin1.GetByteCount(stream);
            objects.Add($"{contentId} 0 obj\n<< /Length {streamBytes} >>\nstream\n{stream}endstream\nendobj\n");
        }

        using var ms = new MemoryStream();
        void WriteAscii(string s)
        {
            var b = Encoding.Latin1.GetBytes(s);
            ms.Write(b, 0, b.Length);
        }

        WriteAscii("%PDF-1.4\n");
        var offsets = new List<long> { 0 };
        foreach (var obj in objects)
        {
            offsets.Add(ms.Position);
            WriteAscii(obj);
        }

        var xrefPos = ms.Position;
        WriteAscii($"xref\n0 {offsets.Count}\n");
        WriteAscii("0000000000 65535 f \n");
        for (var i = 1; i < offsets.Count; i++)
        {
            WriteAscii($"{offsets[i]:0000000000} 00000 n \n");
        }

        WriteAscii($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");
        return ms.ToArray();
    }

    public async Task ExportarArchivoAsync(
        string rutaArchivo,
        string titulo,
        string subtitulo,
        IReadOnlyList<string> lineasContenido,
        CancellationToken cancellationToken = default)
    {
        var bytes = GenerarPdfBytes(titulo, subtitulo, lineasContenido);
        var dir = Path.GetDirectoryName(rutaArchivo);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        await File.WriteAllBytesAsync(rutaArchivo, bytes, cancellationToken).ConfigureAwait(false);
    }

    private static string EscapePdfText(string input)
    {
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            var ascii = ch switch
            {
                'á' => 'a', 'é' => 'e', 'í' => 'i', 'ó' => 'o', 'ú' => 'u', 'ñ' => 'n',
                'Á' => 'A', 'É' => 'E', 'Í' => 'I', 'Ó' => 'O', 'Ú' => 'U', 'Ñ' => 'N',
                _ when ch >= 32 && ch <= 126 => ch,
                _ => ' '
            };

            if (ascii is '(' or ')' or '\\')
                sb.Append('\\');

            sb.Append(ascii);
        }

        return sb.ToString();
    }
}
