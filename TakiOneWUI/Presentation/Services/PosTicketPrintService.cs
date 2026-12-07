using TakiOneWUI.Infrastructure.Hardware.Printing;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.Services;

public sealed record TicketPrintOutcome(bool TicketImpreso, string? AvisoImpresion);

/// <summary>
/// Servicio coordinador de impresión de tickets de venta y comprobantes de pedidos:
/// aplica textos predeterminados del negocio, logo ESC/POS opcional (con degradación segura)
/// y respeta ImprimirTicketAutomatico + apertura de cajón en efectivo.
/// </summary>
public sealed class PosTicketPrintService
{
    private readonly ISessionContext _session;
    private readonly CajaConfigService _cajaConfigService;
    private readonly IPrinterService _printerService;
    private readonly TicketBuilder _ticketBuilder;
    private readonly ILocalImageStorageService _imageStorage;

    public PosTicketPrintService(
        ISessionContext session,
        CajaConfigService cajaConfigService,
        IPrinterService printerService,
        TicketBuilder ticketBuilder,
        ILocalImageStorageService imageStorage)
    {
        _session = session;
        _cajaConfigService = cajaConfigService;
        _printerService = printerService;
        _ticketBuilder = ticketBuilder;
        _imageStorage = imageStorage;
    }

    public async Task<TicketPrintOutcome> ImprimirTicketVentaAsync(
        VentaMostradorDto venta,
        IReadOnlyList<(string Nombre, decimal Cantidad, decimal PrecioUnit, decimal Subtotal)> items,
        decimal pagado,
        decimal cambio,
        bool esPagoEfectivo,
        string metodoPagoEtiqueta,
        bool esImpresionAutomatica = true,
        bool abrirCajonSiEfectivo = true,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var contextoRes = await CargarContextoImpresionAsync(cancellationToken).ConfigureAwait(false);
            if (contextoRes.IsFailure || contextoRes.Value is null)
            {
                return esImpresionAutomatica
                    ? new TicketPrintOutcome(false, null)
                    : new TicketPrintOutcome(false, contextoRes.ErrorMessage ?? "No se pudo cargar la configuración de impresora.");
            }

            var (caja, negocio, sucursal, logoRaster) = contextoRes.Value;
            if (!TieneImpresoraConfigurada(caja))
            {
                return esImpresionAutomatica
                    ? new TicketPrintOutcome(false, null)
                    : new TicketPrintOutcome(false, "No hay una impresora configurada en Configuraciones.");
            }

            var settings = new PrinterSettings(
                caja.ImpresoraModo,
                caja.ImpresoraNombre,
                caja.ImpresoraPuertoOIp,
                caja.AnchoPapelMm,
                DrawerTrigger.DefaultPulseHex,
                logoRaster);

            if (esImpresionAutomatica && !caja.ImprimirTicketAutomatico)
            {
                if (abrirCajonSiEfectivo && esPagoEfectivo)
                    _ = await _printerService.AbrirCajonAsync(settings, cancellationToken).ConfigureAwait(false);

                return new TicketPrintOutcome(false, null);
            }

            var pieEfectivo = !string.IsNullOrWhiteSpace(negocio?.TicketPieTexto)
                ? negocio.TicketPieTexto
                : sucursal?.MensajeTicketPie;

            var texto = _ticketBuilder.ConstruirTicketVenta(
                negocio?.NombreComercial ?? _session.NombreNegocio ?? "TakiOne POS",
                sucursal?.Nombre ?? _session.NombreSucursal ?? "Sucursal",
                venta.FolioVenta,
                venta.FechaHoraUtc,
                items,
                venta.SubtotalBruto,
                venta.DescuentoRapidoGlobal + venta.DescuentoPromociones,
                venta.TotalVenta,
                pagado,
                cambio,
                pieEfectivo,
                caja.AnchoPapelMm,
                negocio?.TicketEncabezadoTexto,
                esPagoEfectivo,
                metodoPagoEtiqueta);

            var printRes = await _printerService
                .ImprimirTextoAsync(texto, settings, abrirCajon: abrirCajonSiEfectivo && esPagoEfectivo, cancellationToken)
                .ConfigureAwait(false);

            return printRes.IsSuccess
                ? new TicketPrintOutcome(true, null)
                : new TicketPrintOutcome(false, $"Operación guardada, pero no se pudo imprimir el ticket: {printRes.ErrorMessage}");
        }
        catch (Exception ex)
        {
            return new TicketPrintOutcome(false, $"Operación guardada, pero falló la impresora: {ex.Message}");
        }
    }

    public async Task<TicketPrintOutcome> ImprimirComprobantePedidoAsync(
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
        bool esImpresionAutomatica = true,
        bool abrirCajonSiEfectivo = true,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var contextoRes = await CargarContextoImpresionAsync(cancellationToken).ConfigureAwait(false);
            if (contextoRes.IsFailure || contextoRes.Value is null)
            {
                return esImpresionAutomatica
                    ? new TicketPrintOutcome(false, null)
                    : new TicketPrintOutcome(false, contextoRes.ErrorMessage ?? "No se pudo cargar la configuración de impresora.");
            }

            var (caja, negocio, sucursal, logoRaster) = contextoRes.Value;
            if (!TieneImpresoraConfigurada(caja))
            {
                return esImpresionAutomatica
                    ? new TicketPrintOutcome(false, null)
                    : new TicketPrintOutcome(false, "No hay una impresora configurada en Configuraciones.");
            }

            var settings = new PrinterSettings(
                caja.ImpresoraModo,
                caja.ImpresoraNombre,
                caja.ImpresoraPuertoOIp,
                caja.AnchoPapelMm,
                DrawerTrigger.DefaultPulseHex,
                logoRaster);

            if (esImpresionAutomatica && !caja.ImprimirTicketAutomatico)
            {
                if (abrirCajonSiEfectivo && esPagoEfectivo)
                    _ = await _printerService.AbrirCajonAsync(settings, cancellationToken).ConfigureAwait(false);

                return new TicketPrintOutcome(false, null);
            }

            var pieEfectivo = !string.IsNullOrWhiteSpace(negocio?.TicketPieTexto)
                ? negocio.TicketPieTexto
                : sucursal?.MensajeTicketPie;

            var texto = _ticketBuilder.ConstruirComprobantePedido(
                negocio?.NombreComercial ?? _session.NombreNegocio ?? "TakiOne POS",
                sucursal?.Nombre ?? _session.NombreSucursal ?? "Sucursal",
                folioPedido,
                tipoOperacion,
                clienteNombre,
                clienteTelefono,
                fechaUtc,
                totalPedido,
                totalAbonado,
                saldoPendiente,
                montoCobradoAhora,
                metodoPagoEtiqueta,
                esPagoEfectivo,
                efectivoRecibido,
                cambio,
                pieEfectivo,
                caja.AnchoPapelMm,
                negocio?.TicketEncabezadoTexto);

            var printRes = await _printerService
                .ImprimirTextoAsync(texto, settings, abrirCajon: abrirCajonSiEfectivo && esPagoEfectivo, cancellationToken)
                .ConfigureAwait(false);

            return printRes.IsSuccess
                ? new TicketPrintOutcome(true, null)
                : new TicketPrintOutcome(false, $"Operación guardada, pero no se pudo imprimir el comprobante: {printRes.ErrorMessage}");
        }
        catch (Exception ex)
        {
            return new TicketPrintOutcome(false, $"Operación guardada, pero falló la impresora: {ex.Message}");
        }
    }

    public async Task<Result> ImprimirCorteCajaTermicoAsync(
        ReporteCorteCajaDto corte,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var contextoRes = await CargarContextoImpresionAsync(cancellationToken).ConfigureAwait(false);
            if (contextoRes.IsFailure || contextoRes.Value is null)
                return Result.Fail(contextoRes.ErrorCode ?? ErrorCodes.PrinterUnavailable, contextoRes.ErrorMessage ?? "No se pudo cargar la configuración de impresora.");

            var (caja, negocio, sucursal, logoRaster) = contextoRes.Value;
            if (!TieneImpresoraConfigurada(caja))
                return Result.Fail(ErrorCodes.PrinterUnavailable, "No hay una impresora térmica configurada en Configuraciones.");

            var settings = new PrinterSettings(
                caja.ImpresoraModo,
                caja.ImpresoraNombre,
                caja.ImpresoraPuertoOIp,
                caja.AnchoPapelMm,
                DrawerTrigger.DefaultPulseHex,
                logoRaster);

            var pieTicket = !string.IsNullOrWhiteSpace(negocio?.TicketPieTexto)
                ? negocio.TicketPieTexto
                : sucursal?.MensajeTicketPie;

            var texto = _ticketBuilder.ConstruirTicketCorteCaja(
                negocio?.NombreComercial ?? _session.NombreNegocio ?? "TakiOne POS",
                sucursal?.Nombre ?? _session.NombreSucursal ?? "Sucursal",
                corte,
                caja.AnchoPapelMm,
                negocio?.TicketEncabezadoTexto,
                pieTicket);

            // Impresión informativa de corte: nunca abrir el cajón de forma automática al consultar/reimprimir
            return await _printerService
                .ImprimirTextoAsync(texto, settings, abrirCajon: false, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return Result.Fail(ErrorCodes.PrinterUnavailable, $"Error al imprimir el corte en la impresora térmica: {ex.Message}");
        }
    }

    private static bool TieneImpresoraConfigurada(CajaConfigDto caja) =>
        string.Equals(caja.ImpresoraModo, "SPOOLER", StringComparison.OrdinalIgnoreCase)
            ? !string.IsNullOrWhiteSpace(caja.ImpresoraNombre)
            : !string.IsNullOrWhiteSpace(caja.ImpresoraPuertoOIp);

    private sealed record PrintContextData(
        CajaConfigDto Caja,
        NegocioConfigDto? Negocio,
        SucursalDto? Sucursal,
        byte[]? LogoRaster);

    private async Task<Result<PrintContextData>> CargarContextoImpresionAsync(CancellationToken cancellationToken)
    {
        if (!_session.SucursalId.HasValue)
            return Result.Fail<PrintContextData>(ErrorCodes.ValidationError, "Sin sucursal activa para imprimir.");

        var cajaRes = await _cajaConfigService
            .ObtenerCajaLocalAsync(_session.SucursalId.Value, cancellationToken)
            .ConfigureAwait(false);

        if (cajaRes.IsFailure || cajaRes.Value is null)
            return Result.Fail<PrintContextData>(ErrorCodes.PrinterUnavailable, cajaRes.ErrorMessage ?? "Caja local no configurada.");

        var caja = cajaRes.Value;

        NegocioConfigDto? negocio = null;
        SucursalDto? sucursal = null;
        if (_session.NegocioId.HasValue)
        {
            var negRes = await _cajaConfigService
                .ObtenerNegocioAsync(_session.NegocioId.Value, cancellationToken)
                .ConfigureAwait(false);
            if (negRes.IsSuccess)
                negocio = negRes.Value;

            var sucRes = await _cajaConfigService
                .ListarSucursalesAsync(_session.NegocioId.Value, cancellationToken)
                .ConfigureAwait(false);
            if (sucRes.IsSuccess && sucRes.Value is not null)
                sucursal = sucRes.Value.FirstOrDefault(s => s.SucursalId == _session.SucursalId.Value);
        }

        byte[]? logoRaster = null;
        if (negocio is { IncluirLogoEnTicket: true } && !string.IsNullOrWhiteSpace(negocio.LogoImagenRuta))
        {
            var absPath = _imageStorage.ResolverRutaAbsolutaExistente(negocio.LogoImagenRuta);
            if (!string.IsNullOrWhiteSpace(absPath))
            {
                logoRaster = await EscPosRasterEncoder
                    .TryLoadEscPosRasterFromFileAsync(absPath, caja.AnchoPapelMm, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return Result.Ok(new PrintContextData(caja, negocio, sucursal, logoRaster));
    }
}
