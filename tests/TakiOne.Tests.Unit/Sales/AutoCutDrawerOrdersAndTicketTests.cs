using TakiOneWUI.Infrastructure.Hardware.Printing;
using TakiOneWUI.Infrastructure.Platform.Storage;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Modules.Reports.Services;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.Orders;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;
using Xunit;

namespace TakiOne.Tests.Unit.Sales;

public sealed class AutoCutDrawerOrdersAndTicketTests
{
    [Fact]
    public void CorteCajaService_DetectsOnlyEarlierLocalDaysInChronologicalOrder()
    {
        var utcTz = TimeZoneInfo.Utc;
        var hoy = new DateOnly(2026, 12, 4);
        var fechas = new[]
        {
            new DateTime(2026, 12, 4, 8, 15, 0, DateTimeKind.Utc),  // Hoy -> NO cerrar
            new DateTime(2026, 12, 3, 22, 10, 0, DateTimeKind.Utc), // Ayer -> Cerrar
            new DateTime(2026, 12, 1, 14, 0, 0, DateTimeKind.Utc),  // 3 días atrás -> Cerrar primero
            new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc)   // Duplicado de ayer
        };

        var dias = CorteCajaService.ObtenerDiasAnterioresConPendientes(fechas, hoy, utcTz);

        Assert.Equal(2, dias.Count);
        Assert.Equal(new DateOnly(2026, 12, 1), dias[0]);
        Assert.Equal(new DateOnly(2026, 12, 3), dias[1]);
    }

    [Fact]
    public void CorteCajaService_ValidarRegistroConteoAutomatico_AllowsOnlyPendingAutomaticCutsOnce()
    {
        var ok = CorteCajaService.ValidarRegistroConteoAutomatico(
            esCorteAutomatico: true,
            conteoPendiente: true,
            efectivoContado: 1250.50m);
        Assert.True(ok.IsSuccess);

        var okCero = CorteCajaService.ValidarRegistroConteoAutomatico(
            esCorteAutomatico: true,
            conteoPendiente: true,
            efectivoContado: 0.00m);
        Assert.True(okCero.IsSuccess);

        var manual = CorteCajaService.ValidarRegistroConteoAutomatico(
            esCorteAutomatico: false,
            conteoPendiente: true,
            efectivoContado: 500m);
        Assert.True(manual.IsFailure);
        Assert.Equal(ErrorCodes.Forbidden, manual.ErrorCode);

        var yaContado = CorteCajaService.ValidarRegistroConteoAutomatico(
            esCorteAutomatico: true,
            conteoPendiente: false,
            efectivoContado: 500m);
        Assert.True(yaContado.IsFailure);
        Assert.Equal(ErrorCodes.Conflict, yaContado.ErrorCode);

        var negativo = CorteCajaService.ValidarRegistroConteoAutomatico(
            esCorteAutomatico: true,
            conteoPendiente: true,
            efectivoContado: -10m);
        Assert.True(negativo.IsFailure);
        Assert.Equal(ErrorCodes.ValidationError, negativo.ErrorCode);
    }

    [Fact]
    public void AperturaCajonService_BlocksManualWithoutSaleWhenPolicyDisabled_AllowsSaleDrawer()
    {
        var blocked = AperturaCajonService.ValidarAperturaManualPermitida("MANUAL_SIN_VENTA", permitirAperturaCajonSinVenta: false);
        Assert.True(blocked.IsFailure);
        Assert.Equal(ErrorCodes.Forbidden, blocked.ErrorCode);

        var allowedWhenEnabled = AperturaCajonService.ValidarAperturaManualPermitida("MANUAL_SIN_VENTA", permitirAperturaCajonSinVenta: true);
        Assert.True(allowedWhenEnabled.IsSuccess);

        var saleAllowedAlways = AperturaCajonService.ValidarAperturaManualPermitida("VENTA_EFECTIVO", permitirAperturaCajonSinVenta: false);
        Assert.True(saleAllowedAlways.IsSuccess);

        Assert.Equal("Apertura manual (sin venta)", ReporteAperturasCajonService.TraducirMotivo("MANUAL_SIN_VENTA"));
    }

    [Fact]
    public void CajaConfigService_ValidarPermisoAdministradorPrincipal_BlocksSecondaryAdminsAndInactiveUsers()
    {
        Assert.True(CajaConfigService.ValidarPermisoAdministradorPrincipal(true, true).IsSuccess);

        var secondary = CajaConfigService.ValidarPermisoAdministradorPrincipal(true, false);
        Assert.True(secondary.IsFailure);
        Assert.Equal(ErrorCodes.Forbidden, secondary.ErrorCode);

        var inactive = CajaConfigService.ValidarPermisoAdministradorPrincipal(false, true);
        Assert.True(inactive.IsFailure);
        Assert.Equal(ErrorCodes.Forbidden, inactive.ErrorCode);

        var session = new SessionContext();
        Assert.True(session.PermitirAperturaCajonSinVenta);
        session.SetNegocioPoliticas(false);
        Assert.False(session.PermitirAperturaCajonSinVenta);
    }

    [Fact]
    public void PedidoClienteService_SupportsOrdersWithoutInventoryDeductionAndNullableDeliveryDate()
    {
        Assert.False(PedidoClienteService.DebeAplicarMovimientoInventario(false));
        Assert.True(PedidoClienteService.DebeAplicarMovimientoInventario(true));

        var req = new CrearPedidoClienteRequestDto(
            NegocioId: 1,
            SucursalId: 1,
            CajaId: 1,
            UsuarioId: 1,
            ClienteNombreCompleto: "María López",
            ClienteTelefono: "5512345678",
            FechaEstimadaEntrega: null,
            Items: new[] { new ItemVentaRequestDto("PROD-01", 2m, 150m, 0m) },
            MontoAnticipo: 100m,
            MetodoPagoAnticipo: MetodosPagoConstants.Efectivo,
            MontoRecibidoEfectivo: 100m,
            DescontarInventario: false);

        Assert.Null(req.FechaEstimadaEntrega);
        Assert.False(req.DescontarInventario);

        var abono = PedidoClienteService.ValidarYCalcularAbono(300m, 0m, 100m, EstadosConstants.PedidoCliente.Pendiente, esPrimerAbono: true);
        Assert.True(abono.IsSuccess);
        Assert.Equal(200m, abono.Value.NuevoSaldoPendiente);
        Assert.Equal("ANTICIPO", abono.Value.TipoAbono);
    }

    [Fact]
    public void TicketBuilder_PrintsHeaderFooterTotalCashReceivedAndZeroChangeForCashPayments()
    {
        var builder = new TicketBuilder();
        var items = new (string Nombre, decimal Cantidad, decimal PrecioUnit, decimal Subtotal)[]
        {
            ("Martillo Pro", 1m, 200m, 200m)
        };

        var ticket = builder.ConstruirTicketVenta(
            nombreNegocio: "Ferretería TakiOne",
            nombreSucursal: "Matriz",
            folio: "V-1-999",
            fechaUtc: DateTime.UtcNow,
            items: items,
            subtotal: 200m,
            descuentos: 0m,
            total: 200m,
            pagado: 200m,
            cambio: 0m,
            pieTicket: "Gracias por su preferencia",
            anchoPapelMm: 58,
            textoEncabezado: "RFC XAXX010101000 Av. Central 123",
            esPagoEfectivo: true,
            metodoPagoEtiqueta: "Efectivo");

        Assert.Contains("RFC XAXX010101000", ticket);
        Assert.Contains("Gracias por su preferencia", ticket);
        Assert.Contains("TOTAL:", ticket);
        Assert.Contains("Efectivo recibido:", ticket);
        Assert.Contains("Cambio:", ticket);

        var comprobante = builder.ConstruirComprobantePedido(
            nombreNegocio: "Ferretería TakiOne",
            nombreSucursal: "Matriz",
            folioPedido: "PED-1-500",
            tipoOperacion: "ANTICIPO DE PEDIDO",
            clienteNombre: "Juan Pérez",
            clienteTelefono: "5598765432",
            fechaUtc: DateTime.UtcNow,
            totalPedido: 500m,
            totalAbonado: 200m,
            saldoPendiente: 300m,
            montoCobradoAhora: 200m,
            metodoPagoEtiqueta: "Efectivo",
            esPagoEfectivo: true,
            efectivoRecibido: 250m,
            cambio: 50m,
            pieTicket: "Conserve su comprobante",
            anchoPapelMm: 80,
            textoEncabezado: "Horario 9am a 7pm");

        Assert.Contains("Horario 9am a 7pm", comprobante);
        Assert.Contains("ANTICIPO DE PEDIDO", comprobante);
        Assert.Contains("TOTAL COBRADO:", comprobante);
        Assert.Contains("Efectivo recibido:", comprobante);
        Assert.Contains("Cambio:", comprobante);
        Assert.Contains("Conserve su comprobante", comprobante);
    }

    [Fact]
    public async Task EscPosRasterEncoder_EncodesGsV0MonochromeRasterAndDegradesSafelyOnInvalidFiles()
    {
        var ct = TestContext.Current.CancellationToken;

        // Imagen 8x1 BGRA8: primeros 4 píxeles negros opacos, últimos 4 transparentes (deben ser blancos)
        var pixels = new byte[8 * 1 * 4];
        for (var x = 0; x < 4; x++)
        {
            pixels[(x * 4) + 0] = 0;   // B
            pixels[(x * 4) + 1] = 0;   // G
            pixels[(x * 4) + 2] = 0;   // R
            pixels[(x * 4) + 3] = 255; // A opaco -> negro (bit 1)
        }
        for (var x = 4; x < 8; x++)
        {
            pixels[(x * 4) + 0] = 0;
            pixels[(x * 4) + 1] = 0;
            pixels[(x * 4) + 2] = 0;
            pixels[(x * 4) + 3] = 0;   // A transparente -> blanco (bit 0)
        }

        var raster = EscPosRasterEncoder.EncodeMonochromeRaster(pixels, width: 8, height: 1);
        Assert.NotNull(raster);
        Assert.Equal(9, raster!.Length); // 8 bytes cabecera + 1 byte datos
        Assert.Equal(0x1D, raster[0]);   // GS
        Assert.Equal(0x76, raster[1]);   // v
        Assert.Equal(0x30, raster[2]);   // 0
        Assert.Equal(0x00, raster[3]);   // m = normal
        Assert.Equal(0x01, raster[4]);   // xL = 1 byte por fila
        Assert.Equal(0x00, raster[5]);   // xH
        Assert.Equal(0x01, raster[6]);   // yL = 1 fila
        Assert.Equal(0x00, raster[7]);   // yH
        Assert.Equal(0xF0, raster[8]);   // 11110000

        // Verificar escalado térmico 58mm (384 px) y 80mm (512 px)
        var (w58, _) = EscPosRasterEncoder.CalcularDimensionesEscaladas(1000, 200, 58);
        var (w80, _) = EscPosRasterEncoder.CalcularDimensionesEscaladas(1000, 200, 80);
        Assert.True(w58 <= 384);
        Assert.True(w80 <= 512);

        // Integración con TicketBuilder.ConstruirPayloadEscPos
        var builder = new TicketBuilder();
        var payloadSinLogo = builder.ConstruirPayloadEscPos("Ticket prueba");
        var payloadConLogo = builder.ConstruirPayloadEscPos("Ticket prueba", logoRaster: raster);
        Assert.True(payloadConLogo.Length > payloadSinLogo.Length);

        // Degradación segura si el archivo no existe o está corrupto
        var missing = await EscPosRasterEncoder.TryLoadEscPosRasterFromFileAsync(@"C:\no_existe_logo_takione.png", 80, ct);
        Assert.Null(missing);

        var tempDir = Path.Combine(Path.GetTempPath(), $"takione_logo_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var corruptFile = Path.Combine(tempDir, "corrupt.png");
            await File.WriteAllBytesAsync(corruptFile, new byte[] { 1, 2, 3, 4 }, ct);
            var corruptRaster = await EscPosRasterEncoder.TryLoadEscPosRasterFromFileAsync(corruptFile, 80, ct);
            Assert.Null(corruptRaster);

            // Verificar que LocalImageStorageService acepta la categoría "Business"
            var storage = new LocalImageStorageService(Path.Combine(tempDir, "Images"));
            var saved = await storage.GuardarImagenAsync(corruptFile, LocalImageStorageService.BusinessFolder, cancellationToken: ct);
            Assert.True(saved.IsSuccess);
            Assert.StartsWith("Business/", saved.Value!);
            Assert.NotNull(storage.ResolverRutaAbsolutaExistente(saved.Value));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
