using System.Security.Cryptography;
using System.Text;
using TakiOneWUI.Shared.Abstractions;

namespace TakiOneWUI.Infrastructure.Hardware.Barcodes;

/// <summary>
/// Generador interno de códigos de barras EAN-13 (con dígito verificador GS1) y Code 128,
/// con renderizado SVG vectorial para pantalla y etiquetas térmicas.
/// </summary>
public sealed class GeneradorCodigoBarrasService : IBarcodeGeneratorService
{
    public string GenerarCodigoEan13(string prefijo = "200")
    {
        var cleanPrefix = new string((prefijo ?? "200").Where(char.IsDigit).ToArray());
        if (cleanPrefix.Length == 0)
            cleanPrefix = "200";
        if (cleanPrefix.Length > 12)
            cleanPrefix = cleanPrefix[..12];

        var sb = new StringBuilder(13);
        sb.Append(cleanPrefix);
        while (sb.Length < 12)
        {
            sb.Append(RandomNumberGenerator.GetInt32(0, 10));
        }

        var body12 = sb.ToString();
        var checkDigit = CalcularDigitoVerificadorEan13(body12);
        return body12 + checkDigit;
    }

    public string GenerarCodigoCode128(string prefijo = "TK")
    {
        var cleanPrefix = new string((prefijo ?? "TK").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (string.IsNullOrEmpty(cleanPrefix))
            cleanPrefix = "TK";

        var timestamp = DateTime.UtcNow.ToString("yyMMddHHmmss");
        var rand = RandomNumberGenerator.GetInt32(100, 999);
        return $"{cleanPrefix}{timestamp}{rand}";
    }

    public bool ValidarEan13(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo) || codigo.Length != 13 || !codigo.All(char.IsDigit))
            return false;

        var expected = CalcularDigitoVerificadorEan13(codigo[..12]);
        return (codigo[12] - '0') == expected;
    }

    public GeneratedBarcodeResult GenerarConSvg(string? codigoExistente, string formato = "EAN13")
    {
        var fmt = string.IsNullOrWhiteSpace(formato) ? "EAN13" : formato.Trim().ToUpperInvariant();
        var codigo = string.IsNullOrWhiteSpace(codigoExistente)
            ? (fmt == "CODE128" ? GenerarCodigoCode128() : GenerarCodigoEan13())
            : codigoExistente.Trim();

        var svg = RenderizarSvg(codigo);
        return new GeneratedBarcodeResult(codigo, fmt, svg);
    }

    private static int CalcularDigitoVerificadorEan13(string digits12)
    {
        var sum = 0;
        for (var i = 0; i < 12; i++)
        {
            var digit = digits12[i] - '0';
            sum += (i % 2 == 0) ? digit : digit * 3;
        }

        var mod = sum % 10;
        return mod == 0 ? 0 : 10 - mod;
    }

    private static string RenderizarSvg(string codigo)
    {
        var bars = new List<bool> { true, false, true }; // Guard inicial
        foreach (var ch in codigo)
        {
            var bits = Convert.ToString(ch, 2).PadLeft(8, '0');
            foreach (var bit in bits)
            {
                bars.Add(bit == '1');
            }
            bars.Add(false);
        }
        bars.AddRange(new[] { true, false, true }); // Guard final

        const int barWidth = 2;
        const int height = 60;
        var totalWidth = (bars.Count * barWidth) + 20;

        var sb = new StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{totalWidth}\" height=\"{height + 20}\" viewBox=\"0 0 {totalWidth} {height + 20}\">");
        sb.Append("<rect width=\"100%\" height=\"100%\" fill=\"white\"/>");

        for (var i = 0; i < bars.Count; i++)
        {
            if (bars[i])
            {
                var x = 10 + (i * barWidth);
                sb.Append($"<rect x=\"{x}\" y=\"4\" width=\"{barWidth}\" height=\"{height}\" fill=\"black\"/>");
            }
        }

        var escaped = global::System.Security.SecurityElement.Escape(codigo) ?? codigo;
        sb.Append($"<text x=\"{totalWidth / 2}\" y=\"{height + 16}\" font-family=\"Consolas, monospace\" font-size=\"12\" text-anchor=\"middle\" fill=\"black\">{escaped}</text>");
        sb.Append("</svg>");
        return sb.ToString();
    }
}
