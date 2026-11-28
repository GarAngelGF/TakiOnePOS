using System.Text;

namespace TakiOneWUI.Infrastructure.Hardware.Printing;

/// <summary>
/// Constructor de tickets compactos (58 mm = 32 cols, 80 mm = 48 cols) y payloads ESC/POS.
/// </summary>
public sealed class TicketBuilder
{
    private static readonly byte[] EscInit = [0x1B, 0x40];
    private static readonly byte[] CutPaper = [0x1D, 0x56, 0x42, 0x00];

    public int ObtenerColumnas(short anchoPapelMm) => anchoPapelMm == 58 ? 32 : 48;

    public string ConstruirTicketVenta(
        string nombreNegocio,
        string nombreSucursal,
        string folio,
        DateTime fechaUtc,
        IReadOnlyList<(string Nombre, decimal Cantidad, decimal PrecioUnit, decimal Subtotal)> items,
        decimal subtotal,
        decimal descuentos,
        decimal total,
        decimal pagado,
        decimal cambio,
        string? pieTicket,
        short anchoPapelMm = 80)
    {
        var cols = ObtenerColumnas(anchoPapelMm);
        var sep = new string('-', cols);
        var sb = new StringBuilder();

        sb.AppendLine(Centrar(nombreNegocio, cols));
        sb.AppendLine(Centrar(nombreSucursal, cols));
        sb.AppendLine(sep);
        sb.AppendLine($"Folio: {folio}");
        sb.AppendLine($"Fecha: {fechaUtc.ToLocalTime():dd/MM/yyyy HH:mm}");
        sb.AppendLine(sep);

        foreach (var item in items)
        {
            sb.AppendLine(Truncar(item.Nombre, cols));
            sb.AppendLine(AlinearDosColumnas($"  {item.Cantidad:0.###} x {item.PrecioUnit:C2}", $"{item.Subtotal:C2}", cols));
        }

        sb.AppendLine(sep);
        sb.AppendLine(AlinearDosColumnas("Subtotal:", $"{subtotal:C2}", cols));
        if (descuentos > 0m)
            sb.AppendLine(AlinearDosColumnas("Descuentos:", $"-{descuentos:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("TOTAL:", $"{total:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("Pagado:", $"{pagado:C2}", cols));
        if (cambio > 0m)
            sb.AppendLine(AlinearDosColumnas("Cambio:", $"{cambio:C2}", cols));

        if (!string.IsNullOrWhiteSpace(pieTicket))
        {
            sb.AppendLine(sep);
            sb.AppendLine(Centrar(pieTicket, cols));
        }

        sb.AppendLine();
        sb.AppendLine();
        return sb.ToString();
    }

    public byte[] ConstruirPayloadEscPos(string texto, byte[]? pulsoCajon = null)
    {
        using var ms = new MemoryStream();
        ms.Write(EscInit);

        var body = Encoding.Latin1.GetBytes(NormalizarTextoTermico(texto));
        ms.Write(body);
        ms.Write("\n\n\n"u8);
        ms.Write(CutPaper);

        if (pulsoCajon is { Length: > 0 })
            ms.Write(pulsoCajon);

        return ms.ToArray();
    }

    private static string Centrar(string text, int cols)
    {
        var trimmed = Truncar(text.Trim(), cols);
        var pad = Math.Max(0, (cols - trimmed.Length) / 2);
        return new string(' ', pad) + trimmed;
    }

    private static string AlinearDosColumnas(string left, string right, int cols)
    {
        var spaces = Math.Max(1, cols - left.Length - right.Length);
        return left + new string(' ', spaces) + right;
    }

    private static string Truncar(string text, int max) =>
        text.Length <= max ? text : text[..max];

    private static string NormalizarTextoTermico(string input) =>
        input.Replace('á', 'a').Replace('é', 'e').Replace('í', 'i').Replace('ó', 'o').Replace('ú', 'u').Replace('ñ', 'n')
             .Replace('Á', 'A').Replace('É', 'E').Replace('Í', 'I').Replace('Ó', 'O').Replace('Ú', 'U').Replace('Ñ', 'N');
}
