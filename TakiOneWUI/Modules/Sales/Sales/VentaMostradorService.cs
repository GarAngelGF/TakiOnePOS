using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Modules.Promotions.Services;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Events;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.Sales;

/// <summary>
/// Servicio principal de ventas en mostrador: carrito unificado, descuento rápido por ítem o global,
/// promociones automáticas, bloqueo estricto si efectivo recibido &lt; total y cobro con Mercado Pago Point Smart.
/// </summary>
public sealed class VentaMostradorService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly EvaluadorPromocionesService _evaluadorPromociones;
    private readonly IPaymentTerminalService _paymentTerminalService;
    private readonly IEventBus _eventBus;

    public VentaMostradorService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        EvaluadorPromocionesService evaluadorPromociones,
        IPaymentTerminalService paymentTerminalService,
        IEventBus eventBus)
    {
        _dbFactory = dbFactory;
        _evaluadorPromociones = evaluadorPromociones;
        _paymentTerminalService = paymentTerminalService;
        _eventBus = eventBus;
    }

    /// <summary>
    /// Valida estrictamente el pago en efectivo contra el monto a cubrir (coherente con CK_PagVen_EfectivoRecibido).
    /// </summary>
    public static Result<decimal> ValidarPagoEfectivo(decimal montoAplicado, decimal? montoRecibido)
    {
        if (montoAplicado <= 0m)
            return Result.Fail<decimal>(ErrorCodes.ValidationError, "El monto aplicado debe ser mayor a cero.");

        if (!montoRecibido.HasValue)
            return Result.Fail<decimal>(ErrorCodes.ValidationError, "Debes indicar el efectivo entregado por el cliente.");

        if (montoRecibido.Value < montoAplicado)
        {
            return Result.Fail<decimal>(
                ErrorCodes.InsufficientCash,
                $"Efectivo insuficiente: faltan {(montoAplicado - montoRecibido.Value):C2} para cubrir el total.");
        }

        var cambio = Math.Round(montoRecibido.Value - montoAplicado, 2, MidpointRounding.AwayFromZero);
        return Result.Ok(cambio);
    }

    public static decimal CalcularCantidadPorMonto(decimal montoDeseado, decimal precioUnitario)
    {
        if (montoDeseado <= 0m || precioUnitario <= 0m)
            return 0m;
        return Math.Round(montoDeseado / precioUnitario, 3, MidpointRounding.AwayFromZero);
    }

    public async Task<Result<VentaMostradorDto>> RegistrarVentaAsync(
        RegistrarVentaMostradorRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
            return Result.Fail<VentaMostradorDto>(ErrorCodes.ValidationError, "El carrito no contiene productos.");

        if (request.Pagos.Count == 0)
            return Result.Fail<VentaMostradorDto>(ErrorCodes.ValidationError, "Debes registrar al menos un método de pago.");

        if (request.DescuentoRapidoGlobal < 0m)
            return Result.Fail<VentaMostradorDto>(ErrorCodes.ValidationError, "El descuento rápido global no puede ser negativo.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var cajaActiva = await db.Cajas
            .AsNoTracking()
            .AnyAsync(c => c.CajaId == request.CajaId && c.SucursalId == request.SucursalId && c.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (!cajaActiva)
            return Result.Fail<VentaMostradorDto>(ErrorCodes.NotFound, "Estación de caja no encontrada o inactiva.");

        var codigos = request.Items.Select(i => i.CodigoProducto.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // Garantizar bajo demanda el producto base de sistema 'GENERAL' cuando exista un cargo general en el ticket
        if (codigos.Contains(ProductoSistemaConstants.CodigoGeneral, StringComparer.OrdinalIgnoreCase))
        {
            await ProductoService.AsegurarProductoGeneralEnContextoAsync(db, request.NegocioId, cancellationToken).ConfigureAwait(false);
        }

        var productos = await db.Productos
            .AsNoTracking()
            .Where(p => p.NegocioId == request.NegocioId && p.Activo && codigos.Contains(p.CodigoProducto))
            .ToDictionaryAsync(p => p.CodigoProducto, StringComparer.OrdinalIgnoreCase, cancellationToken)
            .ConfigureAwait(false);

        var preciosSucursal = await db.InventarioSucursal
            .AsNoTracking()
            .Where(i => i.SucursalId == request.SucursalId && codigos.Contains(i.CodigoProducto))
            .ToDictionaryAsync(i => i.CodigoProducto, i => i.PrecioVentaSucursal, StringComparer.OrdinalIgnoreCase, cancellationToken)
            .ConfigureAwait(false);

        var detallePreparado = new List<(Productos Prod, decimal Cantidad, decimal PrecioUnit, decimal DescItem, string? DescripcionPersonalizada)>();
        var itemsEvaluacion = new List<ItemCarritoEvaluacionDto>();
        decimal subtotalBruto = 0m;

        foreach (var item in request.Items)
        {
            if (item.Cantidad <= 0m)
                return Result.Fail<VentaMostradorDto>(ErrorCodes.ValidationError, $"Cantidad inválida para '{item.CodigoProducto}'.");

            if (item.DescuentoRapidoItem < 0m)
                return Result.Fail<VentaMostradorDto>(ErrorCodes.ValidationError, $"Descuento inválido para '{item.CodigoProducto}'.");

            if (!productos.TryGetValue(item.CodigoProducto.Trim(), out var prod))
                return Result.Fail<VentaMostradorDto>(ErrorCodes.NotFound, $"Producto '{item.CodigoProducto}' no encontrado o inactivo.");

            var precioUnit = item.PrecioUnitarioOverride
                ?? (preciosSucursal.TryGetValue(prod.CodigoProducto, out var ps) && ps.HasValue ? ps.Value : prod.PrecioVenta);

            var importeLinea = Math.Round((item.Cantidad * precioUnit) - item.DescuentoRapidoItem, 2, MidpointRounding.AwayFromZero);
            if (importeLinea < 0m)
                return Result.Fail<VentaMostradorDto>(ErrorCodes.ValidationError, $"El descuento del producto '{prod.Nombre}' excede su importe.");

            var descPers = string.IsNullOrWhiteSpace(item.DescripcionPersonalizada)
                ? null
                : (item.DescripcionPersonalizada.Trim().Length > 150 ? item.DescripcionPersonalizada.Trim()[..150] : item.DescripcionPersonalizada.Trim());

            subtotalBruto += importeLinea;
            detallePreparado.Add((prod, item.Cantidad, precioUnit, item.DescuentoRapidoItem, descPers));
            itemsEvaluacion.Add(new ItemCarritoEvaluacionDto(prod.CodigoProducto, item.Cantidad, precioUnit));
        }

        ResultadoPromocionDto resultadoPromos = new(0m, Array.Empty<PromocionAplicadaDto>(), Array.Empty<RegaloAplicadoDto>());
        if (request.EvaluarPromocionesAutomaticas)
        {
            resultadoPromos = await _evaluadorPromociones
                .EvaluarCarritoAsync(request.NegocioId, itemsEvaluacion, cancellationToken)
                .ConfigureAwait(false);
        }

        var descuentoPromos = Math.Min(resultadoPromos.TotalDescuentoPromociones, Math.Max(0m, subtotalBruto - request.DescuentoRapidoGlobal));
        var totalVenta = Math.Round(subtotalBruto - request.DescuentoRapidoGlobal - descuentoPromos, 2, MidpointRounding.AwayFromZero);

        if (totalVenta < 0m)
            return Result.Fail<VentaMostradorDto>(ErrorCodes.ValidationError, "Los descuentos exceden el subtotal de la cuenta.");

        // Validar pagos (suma y regla estricta de efectivo entregado >= monto)
        decimal totalPagado = 0m;
        decimal cambioTotal = 0m;
        var pagosValidados = new List<(string Metodo, decimal MontoAplicado, decimal? MontoRecibido, decimal Cambio, string? RefExterna)>();

        foreach (var pago in request.Pagos)
        {
            var metodo = pago.MetodoPagoCodigo?.Trim().ToUpperInvariant() ?? string.Empty;
            if (pago.MontoAplicado <= 0m)
                return Result.Fail<VentaMostradorDto>(ErrorCodes.ValidationError, "Cada pago debe tener un monto mayor a cero.");

            if (metodo == MetodosPagoConstants.Efectivo)
            {
                var efResult = ValidarPagoEfectivo(pago.MontoAplicado, pago.MontoRecibido);
                if (efResult.IsFailure)
                    return Result.Fail<VentaMostradorDto>(efResult.ErrorCode!, efResult.ErrorMessage!);

                cambioTotal += efResult.Value;
                pagosValidados.Add((metodo, pago.MontoAplicado, pago.MontoRecibido, efResult.Value, null));
            }
            else if (metodo is MetodosPagoConstants.TarjetaMercadoPago or MetodosPagoConstants.Transferencia)
            {
                var refExt = pago.ReferenciaExterna;
                if (metodo == MetodosPagoConstants.TarjetaMercadoPago && string.IsNullOrWhiteSpace(refExt))
                {
                    var mpResult = await _paymentTerminalService.EnviarCobroAsync(
                        new PaymentIntentRequest(
                            request.CajaId,
                            request.UsuarioId,
                            "VENTA",
                            pago.MontoAplicado,
                            $"Venta POS Caja #{request.CajaId}"),
                        cancellationToken).ConfigureAwait(false);

                    if (mpResult.IsFailure)
                        return Result.Fail<VentaMostradorDto>(mpResult.ErrorCode!, mpResult.ErrorMessage!);

                    refExt = mpResult.Value!.MpPaymentId?.ToString() ?? mpResult.Value.MpPaymentIntentId;
                }

                pagosValidados.Add((metodo, pago.MontoAplicado, null, 0m, refExt));
            }
            else
            {
                return Result.Fail<VentaMostradorDto>(ErrorCodes.ValidationError, $"Método de pago inválido: '{pago.MetodoPagoCodigo}'.");
            }

            totalPagado += pago.MontoAplicado;
        }

        if (totalPagado < totalVenta)
        {
            return Result.Fail<VentaMostradorDto>(
                ErrorCodes.InsufficientCash,
                $"El monto pagado ({totalPagado:C2}) es menor al total de la venta ({totalVenta:C2}).");
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var alertasStock = new List<StockBajoEvent>();

        try
        {
            var ahora = DateTime.UtcNow;
            var folio = $"V-{request.SucursalId}-{ahora:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}";

            var venta = new Ventas
            {
                SyncId = Guid.NewGuid(),
                SucursalId = request.SucursalId,
                CajaId = request.CajaId,
                CorteCajaId = null,
                UsuarioId = request.UsuarioId,
                FolioVenta = folio,
                SubtotalBruto = subtotalBruto,
                DescuentoRapidoGlobal = request.DescuentoRapidoGlobal,
                DescuentoPromociones = descuentoPromos,
                Estado = EstadosConstants.Venta.Completada,
                FechaHoraUtc = ahora
            };
            db.Ventas.Add(venta);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            foreach (var det in detallePreparado)
            {
                db.DetalleVentas.Add(new DetalleVentas
                {
                    VentaId = venta.VentaId,
                    CodigoProducto = det.Prod.CodigoProducto,
                    DescripcionPersonalizada = det.DescripcionPersonalizada,
                    Cantidad = det.Cantidad,
                    CostoUnitarioHistorico = det.Prod.CostoCompra,
                    PrecioUnitarioCobrado = det.PrecioUnit,
                    DescuentoRapidoItem = det.DescItem,
                    DescuentoPromoItem = 0m,
                    EsProductoRegalo = false
                });

                var movStock = await StockService.AplicarMovimientoEnContextoAsync(
                    db,
                    request.SucursalId,
                    det.Prod.CodigoProducto,
                    request.UsuarioId,
                    "VENTA",
                    det.Cantidad,
                    "VENTA",
                    venta.VentaId,
                    $"Venta mostrador {folio}",
                    cancellationToken).ConfigureAwait(false);

                if (movStock.IsFailure)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return Result.Fail<VentaMostradorDto>(movStock.ErrorCode!, movStock.ErrorMessage!);
                }

                if (movStock.Value is not null)
                    alertasStock.Add(movStock.Value);
            }

            foreach (var promo in resultadoPromos.PromocionesAplicadas)
            {
                db.HistorialAplicaciones.Add(new HistorialAplicaciones
                {
                    PromocionId = promo.PromocionId,
                    VentaId = venta.VentaId,
                    NombrePromocionSnapshot = promo.NombrePromocion,
                    TipoPromocionSnapshot = promo.TipoPromocion,
                    MontoDescontado = promo.MontoDescontado,
                    FechaAplicacionUtc = ahora
                });
            }

            decimal totalEfectivoCaja = 0m;
            foreach (var p in pagosValidados)
            {
                db.PagosVenta.Add(new PagosVenta
                {
                    VentaId = venta.VentaId,
                    MetodoPagoCodigo = p.Metodo,
                    MontoAplicado = p.MontoAplicado,
                    MontoRecibido = p.MontoRecibido,
                    CambioEntregado = p.Cambio,
                    ReferenciaExterna = p.RefExterna,
                    FechaPagoUtc = ahora
                });

                if (p.Metodo == MetodosPagoConstants.Efectivo)
                    totalEfectivoCaja += p.MontoAplicado;
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            if (totalEfectivoCaja > 0m)
            {
                var asiento = await FlujoEfectivoService.RegistrarAsientoEnContextoAsync(
                    db,
                    request.CajaId,
                    request.UsuarioId,
                    NaturalezasFlujoConstants.VentaEfectivo,
                    totalEfectivoCaja,
                    $"Venta mostrador {folio}",
                    referenciaTipo: "VENTA",
                    referenciaId: venta.VentaId,
                    cancellationToken: cancellationToken).ConfigureAwait(false);

                if (asiento.IsFailure)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return Result.Fail<VentaMostradorDto>(asiento.ErrorCode!, asiento.ErrorMessage!);
                }

                AperturaCajonService.AgregarRegistroEnContexto(
                    db,
                    request.CajaId,
                    request.UsuarioId,
                    "VENTA_EFECTIVO",
                    "VENTA",
                    venta.VentaId,
                    $"Cobro en efectivo venta {folio}");
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            var metodoPrincipal = pagosValidados[0].Metodo;
            await _eventBus.PublishAsync(
                new VentaCompletadaEvent(venta.VentaId, venta.SucursalId, venta.CajaId, folio, totalVenta, metodoPrincipal, ahora),
                cancellationToken).ConfigureAwait(false);

            foreach (var alerta in alertasStock)
                await _eventBus.PublishAsync(alerta, cancellationToken).ConfigureAwait(false);

            return Result.Ok(new VentaMostradorDto(
                venta.VentaId,
                folio,
                venta.SucursalId,
                venta.CajaId,
                subtotalBruto,
                request.DescuentoRapidoGlobal,
                descuentoPromos,
                totalVenta,
                totalPagado,
                cambioTotal,
                venta.Estado,
                ahora,
                resultadoPromos.PromocionesAplicadas.Select(p => p.NombrePromocion).ToList()));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<VentaMostradorDto>(ErrorCodes.UnexpectedError, $"Error al registrar la venta: {ex.Message}");
        }
    }

    public async Task<Result> CancelarVentaAsync(
        long ventaId,
        int usuarioId,
        string motivoCancelacion,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(motivoCancelacion) || motivoCancelacion.Trim().Length < 3)
            return Result.Fail(ErrorCodes.ValidationError, "El motivo de cancelación es obligatorio.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var venta = await db.Ventas
            .Include(v => v.DetalleVentas)
            .FirstOrDefaultAsync(v => v.VentaId == ventaId, cancellationToken)
            .ConfigureAwait(false);

        if (venta is null)
            return Result.Fail(ErrorCodes.NotFound, "Venta no encontrada.");

        if (venta.Estado == EstadosConstants.Venta.Cancelada)
            return Result.Fail(ErrorCodes.Conflict, "La venta ya está cancelada.");

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            venta.Estado = EstadosConstants.Venta.Cancelada;
            venta.MotivoCancelacion = motivoCancelacion.Trim();

            foreach (var det in venta.DetalleVentas)
            {
                await StockService.AplicarMovimientoEnContextoAsync(
                    db,
                    venta.SucursalId,
                    det.CodigoProducto,
                    usuarioId,
                    "DEVOLUCION_CLIENTE",
                    det.Cantidad,
                    "VENTA",
                    venta.VentaId,
                    $"Cancelación de venta {venta.FolioVenta}",
                    cancellationToken).ConfigureAwait(false);
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail(ErrorCodes.UnexpectedError, $"Error al cancelar la venta: {ex.Message}");
        }
    }
}
