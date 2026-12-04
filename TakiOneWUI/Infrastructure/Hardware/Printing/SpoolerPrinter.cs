using System.Runtime.InteropServices;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Infrastructure.Hardware.Printing;

/// <summary>
/// Adaptador de impresión y descubrimiento de impresoras mediante el Spooler nativo de Windows (winspool.drv).
/// </summary>
public sealed partial class SpoolerPrinter : IPrinterService
{
    private const uint PrinterEnumLocal = 0x00000002;
    private const uint PrinterEnumConnections = 0x00000004;

    private readonly TicketBuilder _ticketBuilder;
    private readonly DrawerTrigger _drawerTrigger;

    public SpoolerPrinter(TicketBuilder ticketBuilder, DrawerTrigger drawerTrigger)
    {
        _ticketBuilder = ticketBuilder;
        _drawerTrigger = drawerTrigger;
    }

    public IReadOnlyList<string> ListarImpresorasInstaladas()
    {
        const uint flags = PrinterEnumLocal | PrinterEnumConnections;
        uint cbNeeded = 0;
        uint cReturned = 0;

        // Primera llamada para obtener el tamaño de búfer necesario (Level 4 es rápido y no consulta red bloqueante)
        _ = EnumPrintersW(flags, null, 4, IntPtr.Zero, 0, ref cbNeeded, ref cReturned);
        if (cbNeeded == 0)
            return Array.Empty<string>();

        var buffer = Marshal.AllocHGlobal((int)cbNeeded);
        try
        {
            if (!EnumPrintersW(flags, null, 4, buffer, cbNeeded, ref cbNeeded, ref cReturned) || cReturned == 0)
                return Array.Empty<string>();

            var structSize = Marshal.SizeOf<PrinterInfo4W>();
            var nombres = new List<string>((int)cReturned);

            for (var i = 0; i < cReturned; i++)
            {
                var itemPtr = IntPtr.Add(buffer, i * structSize);
                var info = Marshal.PtrToStructure<PrinterInfo4W>(itemPtr);
                if (!string.IsNullOrWhiteSpace(info.pPrinterName))
                    nombres.Add(info.pPrinterName.Trim());
            }

            return nombres
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public Task<Result> ImprimirTextoAsync(
        string contenido,
        PrinterSettings settings,
        bool abrirCajon = false,
        CancellationToken cancellationToken = default)
    {
        var pulse = abrirCajon ? _drawerTrigger.ObtenerPulsoEstandar() : null;
        var payload = _ticketBuilder.ConstruirPayloadEscPos(contenido, pulse, settings.LogoRaster);
        return ImprimirRawAsync(payload, settings, cancellationToken);
    }

    public Task<Result> ImprimirRawAsync(
        byte[] payload,
        PrinterSettings settings,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.ImpresoraNombre))
            return Task.FromResult(Result.Fail(ErrorCodes.PrinterUnavailable, "No hay una impresora seleccionada en Configuración de Caja y Hardware."));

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
        var pulse = _drawerTrigger.ObtenerPulsoEstandar();
        return ImprimirRawAsync(pulse, settings, cancellationToken);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PrinterInfo4W
    {
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pPrinterName;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pServerName;

        public uint Attributes;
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

    [DllImport("winspool.drv", EntryPoint = "EnumPrintersW", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool EnumPrintersW(
        uint flags,
        string? name,
        uint level,
        IntPtr pPrinterEnum,
        uint cbBuf,
        ref uint pcbNeeded,
        ref uint pcReturned);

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
