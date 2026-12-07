using System.Text;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Modules.Reports.Services;

namespace TakiOneWUI.Infrastructure.Hardware.Printing;

/// <summary>
/// Constructor de tickets compactos (58 mm = 32 cols, 80 mm = 48 cols) y payloads ESC/POS
/// con soporte para textos personalizados de encabezado/pie, desglose de efectivo/cambio y logo raster GS v 0.
/// </summary>
public sealed class TicketBuilder
{
    private static readonly byte[] EscInit = [0x1B, 0x40];
    private static readonly byte[] AlignCenter = [0x1B, 0x61, 0x01];
    private static readonly byte[] AlignLeft = [0x1B, 0x61, 0x00];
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
        short anchoPapelMm = 80,
        string? textoEncabezado = null,
        bool esPagoEfectivo = false,
        string? metodoPagoEtiqueta = null)
    {
        var cols = ObtenerColumnas(anchoPapelMm);
        var sep = new string('-', cols);
        var sb = new StringBuilder();

        AppendWrappedCentered(sb, nombreNegocio, cols);
        AppendWrappedCentered(sb, nombreSucursal, cols);
        if (!string.IsNullOrWhiteSpace(textoEncabezado))
            AppendWrappedCentered(sb, textoEncabezado, cols);

        sb.AppendLine(sep);
        sb.AppendLine($"Folio: {folio}");
        sb.AppendLine($"Fecha: {ConvertirALocal(fechaUtc):dd/MM/yyyy HH:mm}");
        if (!string.IsNullOrWhiteSpace(metodoPagoEtiqueta))
            sb.AppendLine($"Pago: {Truncar(metodoPagoEtiqueta.Trim(), Math.Max(1, cols - 6))}");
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

        if (esPagoEfectivo)
        {
            sb.AppendLine(AlinearDosColumnas("Efectivo recibido:", $"{pagado:C2}", cols));
            sb.AppendLine(AlinearDosColumnas("Cambio:", $"{Math.Max(0m, cambio):C2}", cols));
        }
        else
        {
            sb.AppendLine(AlinearDosColumnas("Pagado:", $"{pagado:C2}", cols));
            if (cambio > 0m)
                sb.AppendLine(AlinearDosColumnas("Cambio:", $"{cambio:C2}", cols));
        }

        if (!string.IsNullOrWhiteSpace(pieTicket))
        {
            sb.AppendLine(sep);
            AppendWrappedCentered(sb, pieTicket, cols);
        }

        sb.AppendLine();
        sb.AppendLine();
        return sb.ToString();
    }

    public string ConstruirComprobantePedido(
        string nombreNegocio,
        string nombreSucursal,
        string folioPedido,
        string tipoOperacion,
        string clienteNombre,
        string clienteTelefono,
        DateTime fechaUtc,
        decimal totalPedido,
        decimal totalAbonado,
        decimal saldoPendiente,
        decimal montoCobradoAhora,
        string metodoPagoEtiqueta,
        bool esPagoEfectivo,
        decimal efectivoRecibido,
        decimal cambio,
        string? pieTicket,
        short anchoPapelMm = 80,
        string? textoEncabezado = null)
    {
        var cols = ObtenerColumnas(anchoPapelMm);
        var sep = new string('-', cols);
        var sb = new StringBuilder();

        AppendWrappedCentered(sb, nombreNegocio, cols);
        AppendWrappedCentered(sb, nombreSucursal, cols);
        if (!string.IsNullOrWhiteSpace(textoEncabezado))
            AppendWrappedCentered(sb, textoEncabezado, cols);

        sb.AppendLine(sep);
        AppendWrappedCentered(sb, tipoOperacion, cols);
        sb.AppendLine($"Folio: {folioPedido}");
        sb.AppendLine($"Fecha: {ConvertirALocal(fechaUtc):dd/MM/yyyy HH:mm}");
        sb.AppendLine($"Cliente: {Truncar(clienteNombre, Math.Max(1, cols - 9))}");
        sb.AppendLine($"Tel: {Truncar(clienteTelefono, Math.Max(1, cols - 5))}");
        sb.AppendLine($"Metodo: {Truncar(metodoPagoEtiqueta, Math.Max(1, cols - 8))}");
        sb.AppendLine(sep);

        sb.AppendLine(AlinearDosColumnas("Total Pedido:", $"{totalPedido:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("TOTAL COBRADO:", $"{montoCobradoAhora:C2}", cols));

        if (esPagoEfectivo)
        {
            sb.AppendLine(AlinearDosColumnas("Efectivo recibido:", $"{efectivoRecibido:C2}", cols));
            sb.AppendLine(AlinearDosColumnas("Cambio:", $"{Math.Max(0m, cambio):C2}", cols));
        }

        sb.AppendLine(sep);
        sb.AppendLine(AlinearDosColumnas("Abonado acumulado:", $"{totalAbonado:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("Saldo pendiente:", $"{Math.Max(0m, saldoPendiente):C2}", cols));

        if (!string.IsNullOrWhiteSpace(pieTicket))
        {
            sb.AppendLine(sep);
            AppendWrappedCentered(sb, pieTicket, cols);
        }

        sb.AppendLine();
        sb.AppendLine();
        return sb.ToString();
    }

    public string ConstruirTicketCorteCaja(
        string nombreNegocio,
        string nombreSucursal,
        ReporteCorteCajaDto corte,
        short anchoPapelMm = 80,
        string? textoEncabezado = null,
        string? pieTicket = null)
    {
        var cols = ObtenerColumnas(anchoPapelMm);
        var sep = new string('-', cols);
        var sb = new StringBuilder();
        var tot = ReporteCorteCajaService.CalcularTotalesConsolidados(corte);

        AppendWrappedCentered(sb, nombreNegocio, cols);
        AppendWrappedCentered(sb, nombreSucursal, cols);
        if (!string.IsNullOrWhiteSpace(textoEncabezado))
            AppendWrappedCentered(sb, textoEncabezado, cols);

        sb.AppendLine(sep);
        var titulo = corte.CantidadCortesConsolidados.HasValue
            ? $"RESUMEN GENERAL ({corte.CantidadCortesConsolidados.Value} CORTES)"
            : (corte.EsPendiente ? $"CORTE ACTUAL - {corte.NombreCaja}" : $"CORTE DE CAJA #{corte.CorteCajaId}");
        AppendWrappedCentered(sb, titulo, cols);
        sb.AppendLine($"Caja: {Truncar(corte.NombreCaja, Math.Max(1, cols - 6))}");
        sb.AppendLine($"Resp.: {Truncar(corte.UsuarioCierreNombre, Math.Max(1, cols - 7))}");
        sb.AppendLine($"Inicio: {ConvertirALocal(corte.FechaInicioPeriodoUtc):dd/MM/yyyy HH:mm}");
        if (corte.FechaCierreUtc.HasValue)
            sb.AppendLine($"Cierre: {ConvertirALocal(corte.FechaCierreUtc.Value):dd/MM/yyyy HH:mm}");

        sb.AppendLine(sep);
        sb.AppendLine("[INGRESOS EN EFECTIVO]");
        sb.AppendLine(AlinearDosColumnas("Ventas efectivo:", $"{tot.VentasEfectivo:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("Entradas caja:", $"{tot.EntradasEfectivoCaja:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("TOTAL EFECTIVO:", $"{tot.IngresosEfectivo:C2}", cols));

        sb.AppendLine(sep);
        sb.AppendLine("[TARJETA Y TRANSFERENCIA]");
        sb.AppendLine(AlinearDosColumnas("Tarjeta MP Point:", $"{tot.VentasTarjetaMp:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("Transferencias:", $"{tot.VentasTransferencia:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("TOTAL TARJ/TRANSF:", $"{tot.TarjetaYTransferencia:C2}", cols));

        sb.AppendLine(sep);
        sb.AppendLine("[RETIROS Y SALIDAS EFEC.]");
        sb.AppendLine(AlinearDosColumnas("Retiros caja:", $"-{tot.RetirosCaja:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("Salidas/Gastos:", $"-{tot.GastosOperativos:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("Devol./Compras:", $"-{tot.DevolucionesYComprasEfectivo:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("TOTAL SALIDAS:", $"-{tot.TotalRetirosYSalidasEfectivo:C2}", cols));

        sb.AppendLine(sep);
        sb.AppendLine("[BALANCE DE CAJON]");
        sb.AppendLine(AlinearDosColumnas("Dinero restante esp.:", $"{tot.DineroRestanteEsperado:C2}", cols));
        if (corte.EfectivoContado.HasValue)
            sb.AppendLine(AlinearDosColumnas("Efectivo contado:", $"{corte.EfectivoContado.Value:C2}", cols));
        if (corte.Diferencia.HasValue)
            sb.AppendLine(AlinearDosColumnas("Diferencia:", $"{corte.Diferencia.Value:C2}", cols));
        sb.AppendLine(AlinearDosColumnas("Aperturas cajon:", $"{corte.TotalAperturasCajon} (Man: {corte.AperturasManualesSinVenta})", cols));

        if (corte.DesglosePorCategoria.Count > 0)
        {
            sb.AppendLine(sep);
            sb.AppendLine("[DESGLOSE FLUJO]");
            foreach (var item in corte.DesglosePorCategoria.Take(12))
            {
                sb.AppendLine(AlinearDosColumnas(
                    Truncar(item.CategoriaNombre, Math.Max(8, cols - 13)),
                    $"{item.MontoTotalAbsoluto:C2}",
                    cols));
            }
        }

        if (!string.IsNullOrWhiteSpace(corte.ObservacionesCierre))
        {
            sb.AppendLine(sep);
            sb.AppendLine($"Obs: {Truncar(corte.ObservacionesCierre.Trim(), Math.Max(1, cols - 5))}");
        }

        if (!string.IsNullOrWhiteSpace(pieTicket))
        {
            sb.AppendLine(sep);
            AppendWrappedCentered(sb, pieTicket, cols);
        }

        sb.AppendLine();
        sb.AppendLine();
        return sb.ToString();
    }

    public byte[] ConstruirPayloadEscPos(string texto, byte[]? pulsoCajon = null, byte[]? logoRaster = null)
    {
        using var ms = new MemoryStream();
        ms.Write(EscInit);

        if (logoRaster is { Length: > 0 })
        {
            ms.Write(AlignCenter);
            ms.Write(logoRaster);
            ms.Write("\n"u8);
            ms.Write(AlignLeft);
        }

        var body = Encoding.Latin1.GetBytes(NormalizarTextoTermico(texto));
        ms.Write(body);
        ms.Write("\n\n\n"u8);
        ms.Write(CutPaper);

        if (pulsoCajon is { Length: > 0 })
            ms.Write(pulsoCajon);

        return ms.ToArray();
    }

    private static DateTime ConvertirALocal(DateTime fechaUtc) =>
        fechaUtc.Kind == DateTimeKind.Local
            ? fechaUtc
            : DateTime.SpecifyKind(fechaUtc, DateTimeKind.Utc).ToLocalTime();

    private static void AppendWrappedCentered(StringBuilder sb, string? text, int cols)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        var rawLines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (var rawLine in rawLines)
        {
            var trimmed = rawLine.Trim();
            if (trimmed.Length == 0)
                continue;

            var words = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var current = new StringBuilder();

            foreach (var word in words)
            {
                if (word.Length > cols)
                {
                    if (current.Length > 0)
                    {
                        sb.AppendLine(Centrar(current.ToString(), cols));
                        current.Clear();
                    }

                    for (var i = 0; i < word.Length; i += cols)
                    {
                        var chunk = word.Substring(i, Math.Min(cols, word.Length - i));
                        sb.AppendLine(Centrar(chunk, cols));
                    }

                    continue;
                }

                if (current.Length == 0)
                {
                    current.Append(word);
                }
                else if (current.Length + 1 + word.Length <= cols)
                {
                    current.Append(' ').Append(word);
                }
                else
                {
                    sb.AppendLine(Centrar(current.ToString(), cols));
                    current.Clear();
                    current.Append(word);
                }
            }

            if (current.Length > 0)
                sb.AppendLine(Centrar(current.ToString(), cols));
        }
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
             .Replace('Á', 'A').Replace('É', 'E').Replace('Í', 'I').Replace('Ó', 'O').Replace('Ú', 'U').Replace('Ñ', 'N')
             .Replace('¡', '!').Replace('¿', '?');
}
