using System.Runtime.InteropServices;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Infrastructure.Hardware.Printing;

/// <summary>
/// Adaptador de impresión mediante el Spooler nativo de Windows (winspool.drv RAW).
/// </summary>
public sealed partial class SpoolerPrinter : IPrinterService
{
    private readonly TicketBuilder _ticketBuilder;
    private readonly DrawerTrigger _drawerTrigger;

    public SpoolerPrinter(TicketBuilder ticketBuilder, DrawerTrigger drawerTrigger)
    {
        _ticketBuilder = ticketBuilder;
        _drawerTrigger = drawerTrigger;
    }

    public Task<Result> ImprimirTextoAsync(
        string contenido,
        PrinterSettings settings,
        bool abrirCajon = false,
        CancellationToken cancellationToken = default)
    {
        var pulse = abrirCajon ? _drawerTrigger.ParsePulseCommand(settings.ComandoAbrirCajonHex) : null;
        var payload = _ticketBuilder.ConstruirPayloadEscPos(contenido, pulse);
        return ImprimirRawAsync(payload, settings, cancellationToken);
    }

    public Task<Result> ImprimirRawAsync(
        byte[] payload,
        PrinterSettings settings,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.ImpresoraNombre))
            return Task.FromResult(Result.Fail(ErrorCodes.PrinterUnavailable, "No hay una impresora configurada en el Spooler de Windows."));

        try
        {
            if (!OpenPrinter(settings.ImpresoraNombre, out var hPrinter, IntPtr.Zero))
                return Task.FromResult(Result.Fail(ErrorCodes.PrinterUnavailable, $"No se pudo abrir la impresora '{settings.ImpresoraNombre}'."));

            try
            {
                var docInfo = new DocInfoA
                {
                    pDocName = "TakiOne POS Ticket",
                    pDataType = "RAW"
                };

                if (!StartDocPrinter(hPrinter, 1, ref docInfo))
                    return Task.FromResult(Result.Fail(ErrorCodes.PrinterUnavailable, "No se pudo iniciar el trabajo de impresión RAW."));

                try
                {
                    StartPagePrinter(hPrinter);
                    var pUnmanagedBytes = Marshal.AllocCoTaskMem(payload.Length);
                    try
                    {
                        Marshal.Copy(payload, 0, pUnmanagedBytes, payload.Length);
                        WritePrinter(hPrinter, pUnmanagedBytes, payload.Length, out _);
                    }
                    finally
                    {
                        Marshal.FreeCoTaskMem(pUnmanagedBytes);
                    }

                    EndPagePrinter(hPrinter);
                }
                finally
                {
                    EndDocPrinter(hPrinter);
                }
            }
            finally
            {
                ClosePrinter(hPrinter);
            }

            return Task.FromResult(Result.Ok());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Fail(ErrorCodes.PrinterUnavailable, $"Error en SpoolerPrinter: {ex.Message}"));
        }
    }

    public Task<Result> AbrirCajonAsync(
        PrinterSettings settings,
        CancellationToken cancellationToken = default)
    {
        var pulse = _drawerTrigger.ParsePulseCommand(settings.ComandoAbrirCajonHex);
        return ImprimirRawAsync(pulse, settings, cancellationToken);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct DocInfoA
    {
        [MarshalAs(UnmanagedType.LPStr)]
        public string pDocName;

        [MarshalAs(UnmanagedType.LPStr)]
        public string? pOutputFile;

        [MarshalAs(UnmanagedType.LPStr)]
        public string pDataType;
    }

    [DllImport("winspool.drv", EntryPoint = "OpenPrinterA", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern bool OpenPrinter(string szPrinter, out IntPtr hPrinter, IntPtr pd);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", EntryPoint = "StartDocPrinterA", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern bool StartDocPrinter(IntPtr hPrinter, int level, [In] ref DocInfoA di);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndDocPrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool StartPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool WritePrinter(IntPtr hPrinter, IntPtr pBytes, int dwCount, out int dwWritten);
}
