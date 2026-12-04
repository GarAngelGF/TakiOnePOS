using System.Net.Sockets;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Infrastructure.Hardware.Printing;

/// <summary>
/// Adaptador de impresión unificado que enruta hacia ESC/POS directo (TCP/Serial/USB)
/// o delega al SpoolerPrinter de Windows según Caja.ImpresoraModo, con aislamiento de fallos.
/// </summary>
public sealed class EscPosPrinter : IPrinterService
{
    private readonly SpoolerPrinter _spoolerPrinter;
    private readonly TicketBuilder _ticketBuilder;
    private readonly DrawerTrigger _drawerTrigger;

    public EscPosPrinter(
        SpoolerPrinter spoolerPrinter,
        TicketBuilder ticketBuilder,
        DrawerTrigger drawerTrigger)
    {
        _spoolerPrinter = spoolerPrinter;
        _ticketBuilder = ticketBuilder;
        _drawerTrigger = drawerTrigger;
    }

    public IReadOnlyList<string> ListarImpresorasInstaladas() =>
        _spoolerPrinter.ListarImpresorasInstaladas();

    public Task<Result> ImprimirTextoAsync(
        string contenido,
        PrinterSettings settings,
        bool abrirCajon = false,
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(settings.ImpresoraModo, "SPOOLER", StringComparison.OrdinalIgnoreCase))
            return _spoolerPrinter.ImprimirTextoAsync(contenido, settings, abrirCajon, cancellationToken);

        var pulse = abrirCajon ? _drawerTrigger.ObtenerPulsoEstandar() : null;
        var payload = _ticketBuilder.ConstruirPayloadEscPos(contenido, pulse, settings.LogoRaster);
        return ImprimirRawAsync(payload, settings, cancellationToken);
    }

    public async Task<Result> ImprimirRawAsync(
        byte[] payload,
        PrinterSettings settings,
        CancellationToken cancellationToken = default)
    {
        var modo = settings.ImpresoraModo?.Trim().ToUpperInvariant() ?? "SPOOLER";
        if (modo == "SPOOLER")
            return await _spoolerPrinter.ImprimirRawAsync(payload, settings, cancellationToken).ConfigureAwait(false);

        if (modo == "ESCPOS_TCP")
            return await EnviarPorTcpAsync(payload, settings.ImpresoraPuertoOIp, cancellationToken).ConfigureAwait(false);

        if (modo is "ESCPOS_SERIAL" or "ESCPOS_USB")
            return await EnviarPorPuertoArchivoAsync(payload, settings.ImpresoraPuertoOIp, cancellationToken).ConfigureAwait(false);

        return Result.Fail(ErrorCodes.PrinterUnavailable, $"Modo de impresora desconocido: '{settings.ImpresoraModo}'.");
    }

    public Task<Result> AbrirCajonAsync(
        PrinterSettings settings,
        CancellationToken cancellationToken = default)
    {
        var pulse = _drawerTrigger.ObtenerPulsoEstandar();
        return ImprimirRawAsync(pulse, settings, cancellationToken);
    }

    private static async Task<Result> EnviarPorTcpAsync(byte[] payload, string? hostPort, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(hostPort))
            return Result.Fail(ErrorCodes.PrinterUnavailable, "Configura la IP:Puerto (ej. 192.168.1.50:9100) de la impresora TCP.");

        var parts = hostPort.Split(':');
        var host = parts[0].Trim();
        var port = parts.Length > 1 && int.TryParse(parts[1], out var p) ? p : 9100;

        try
        {
            using var client = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            await client.ConnectAsync(host, port, timeoutCts.Token).ConfigureAwait(false);
            await using var stream = client.GetStream();
            await stream.WriteAsync(payload, timeoutCts.Token).ConfigureAwait(false);
            await stream.FlushAsync(timeoutCts.Token).ConfigureAwait(false);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ErrorCodes.PrinterUnavailable, $"No se pudo conectar con la impresora TCP {host}:{port}: {ex.Message}");
        }
    }

    private static async Task<Result> EnviarPorPuertoArchivoAsync(byte[] payload, string? puerto, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(puerto))
            return Result.Fail(ErrorCodes.PrinterUnavailable, "Especifica el puerto (ej. COM3 o \\\\.\\USB001) para impresión ESC/POS directa.");

        try
        {
            await using var fs = new FileStream(puerto.Trim(), FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            await fs.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
            await fs.FlushAsync(cancellationToken).ConfigureAwait(false);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ErrorCodes.PrinterUnavailable, $"Error al escribir en puerto '{puerto}': {ex.Message}");
        }
    }
}
