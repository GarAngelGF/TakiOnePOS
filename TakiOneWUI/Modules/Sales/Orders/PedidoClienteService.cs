using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Modules.Promotions.Services;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.Sales;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Events;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.Orders;

/// <summary>
/// Módulo de Pedidos de Clientes (Anticipos y Saldo Contra Entrega):
/// creación directa desde el carrito del POS, reserva de stock, abonos parciales/liquidación,
/// entrega de mercancía, cancelación con liberación de stock e historial filtrado por periodo.
/// </summary>
public sealed class PedidoClienteService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly EvaluadorPromocionesService _evaluadorPromociones;
    private readonly IPaymentTerminalService _paymentTerminalService;
    private readonly IEventBus _eventBus;

    public PedidoClienteService(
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
    /// Determina si un pedido debe reservar, entregar o liberar existencias en inventario.
    /// </summary>
    public static bool DebeAplicarMovimientoInventario(bool descontarInventario) => descontarInventario;

    /// <summary>
    /// Valida las reglas de abono de pedidos en 3FN (impide sobrepagos y abonos a pedidos cancelados,
    /// replicando en dominio las reglas del trigger TR_AbonosPedidoCliente_ValidarLimite).
    /// </summary>
    public static Result<(decimal NuevoSaldoPendiente, string TipoAbono, string NuevoEstadoPedido)> ValidarYCalcularAbono(
        decimal totalPedido,
        decimal totalAbonadoActual,
        decimal montoAbono,
        string estadoActual,
        bool esPrimerAbono = false)
    {
        if (string.Equals(estadoActual, EstadosConstants.PedidoCliente.Cancelado, StringComparison.OrdinalIgnoreCase))
            return Result.Fail<(decimal, string, string)>(ErrorCodes.InvalidOrderState, "No se pueden registrar abonos en un pedido cancelado.");

        if (string.Equals(estadoActual, EstadosConstants.PedidoCliente.Entregado, StringComparison.OrdinalIgnoreCase))
            return Result.Fail<(decimal, string, string)>(ErrorCodes.InvalidOrderState, "El pedido ya fue liquidado y entregado.");

        if (montoAbono <= 0m)
            return Result.Fail<(decimal, string, string)>(ErrorCodes.ValidationError, "El monto del abono debe ser mayor a cero.");

        var saldoActual = Math.Round(totalPedido - totalAbonadoActual, 2, MidpointRounding.AwayFromZero);
        if (montoAbono > saldoActual)
        {
            return Result.Fail<(decimal, string, string)>(
                ErrorCodes.OverpaymentNotAllowed,
                $"El abono ({montoAbono:C2}) excede el saldo pendiente ({saldoActual:C2}).");
        }

        var nuevoSaldo = Math.Round(saldoActual - montoAbono, 2, MidpointRounding.AwayFromZero);
        var tipoAbono = nuevoSaldo == 0m
            ? (esPrimerAbono ? "ANTICIPO" : "LIQUIDACION")
            : (esPrimerAbono ? "ANTICIPO" : "ABONO_PARCIAL");

        var nuevoEstado = nuevoSaldo == 0m
            ? EstadosConstants.PedidoCliente.LiquidadoPorEntregar
            : EstadosConstants.PedidoCliente.Pendiente;

        return Result.Ok((nuevoSaldo, tipoAbono, nuevoEstado));
    }

    public static (DateTime DesdeUtc, DateTime HastaUtc) CalcularRangoPeriodo(
        PeriodoHistorialPedidos periodo,
        DateTime? fechaReferenciaUtc = null,
        DateTime? desdePersonalizado = null,
        DateTime? hastaPersonalizado = null)
    {
        var refUtc = fechaReferenciaUtc ?? DateTime.UtcNow;
        var finDia = refUtc.Date.AddDays(1).AddSeconds(-1);

        return periodo switch
        {
            PeriodoHistorialPedidos.Dia => (refUtc.Date, finDia),
            PeriodoHistorialPedidos.Ayer => (refUtc.Date.AddDays(-1), refUtc.Date.AddSeconds(-1)),
            PeriodoHistorialPedidos.Semana => (refUtc.Date.AddDays(-6), finDia),
            PeriodoHistorialPedidos.Mes => (refUtc.Date.AddMonths(-1), finDia),
            PeriodoHistorialPedidos.Ultimos3Meses => (refUtc.Date.AddMonths(-3), finDia),
            PeriodoHistorialPedidos.Personalizado => (
                (desdePersonalizado ?? refUtc.Date.AddMonths(-1)).Date,
                (hastaPersonalizado ?? refUtc.Date).Date.AddDays(1).AddSeconds(-1)),
            _ => (refUtc.Date.AddMonths(-1), finDia)
        };
    }

    public async Task<Result<PedidoClienteDto>> CrearPedidoConAnticipoAsync(
        CrearPedidoClienteRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ClienteNombreCompleto) || request.ClienteNombreCompleto.Trim().Length < 2)
            return Result.Fail<PedidoClienteDto>(ErrorCodes.ValidationError, "El nombre del cliente es obligatorio (mín. 2 caracteres).");

        if (string.IsNullOrWhiteSpace(request.ClienteTelefono) || request.ClienteTelefono.Trim().Length < 7)
            return Result.Fail<PedidoClienteDto>(ErrorCodes.ValidationError, "El teléfono de contacto del cliente debe tener al menos 7 caracteres.");

        if (request.Items.Count == 0)
            return Result.Fail<PedidoClienteDto>(ErrorCodes.ValidationError, "El pedido debe incluir al menos un producto.");

        if (request.MontoAnticipo <= 0m)
            return Result.Fail<PedidoClienteDto>(ErrorCodes.ValidationError, "El monto del anticipo debe ser mayor a cero.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var cajaActiva = await db.Cajas
            .AsNoTracking()
            .AnyAsync(c => c.CajaId == request.CajaId && c.SucursalId == request.SucursalId && c.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (!cajaActiva)
            return Result.Fail<PedidoClienteDto>(ErrorCodes.NotFound, "Estación de caja no encontrada o inactiva.");

        var codigos = request.Items.Select(i => i.CodigoProducto.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var productos = await db.Productos
            .AsNoTracking()
            .Where(p => p.NegocioId == request.NegocioId && p.Activo && codigos.Contains(p.CodigoProducto))
            .ToDictionaryAsync(p => p.CodigoProducto, StringComparer.OrdinalIgnoreCase, cancellationToken)
            .ConfigureAwait(false);

        var detalle = new List<(Productos Prod, decimal Cantidad, decimal PrecioUnit, decimal DescItem)>();
        var itemsEval = new List<ItemCarritoEvaluacionDto>();
        decimal subtotalBruto = 0m;

        foreach (var item in request.Items)
        {
            if (item.Cantidad <= 0m)
                return Result.Fail<PedidoClienteDto>(ErrorCodes.ValidationError, $"Cantidad inválida para '{item.CodigoProducto}'.");

            if (!productos.TryGetValue(item.CodigoProducto.Trim(), out var prod))
                return Result.Fail<PedidoClienteDto>(ErrorCodes.NotFound, $"Producto '{item.CodigoProducto}' no encontrado.");

            var precioUnit = item.PrecioUnitarioOverride ?? prod.PrecioVenta;
            var neto = Math.Round((item.Cantidad * precioUnit) - item.DescuentoRapidoItem, 2, MidpointRounding.AwayFromZero);
            if (neto < 0m)
                return Result.Fail<PedidoClienteDto>(ErrorCodes.ValidationError, $"Descuento inválido en '{prod.Nombre}'.");

            subtotalBruto += neto;
            detalle.Add((prod, item.Cantidad, precioUnit, item.DescuentoRapidoItem));
            itemsEval.Add(new ItemCarritoEvaluacionDto(prod.CodigoProducto, item.Cantidad, precioUnit));
        }

        ResultadoPromocionDto promos = new(0m, Array.Empty<PromocionAplicadaDto>(), Array.Empty<RegaloAplicadoDto>());
        if (request.EvaluarPromocionesAutomaticas)
        {
            promos = await _evaluadorPromociones
                .EvaluarCarritoAsync(request.NegocioId, itemsEval, cancellationToken)
                .ConfigureAwait(false);
        }

        var descPromo = Math.Min(promos.TotalDescuentoPromociones, Math.Max(0m, subtotalBruto - request.DescuentoRapidoGlobal));
        var totalPedido = Math.Round(subtotalBruto - request.DescuentoRapidoGlobal - descPromo, 2, MidpointRounding.AwayFromZero);

        if (totalPedido <= 0m)
            return Result.Fail<PedidoClienteDto>(ErrorCodes.ValidationError, "El total del pedido debe ser mayor a cero.");

        var abonoCheck = ValidarYCalcularAbono(totalPedido, 0m, request.MontoAnticipo, EstadosConstants.PedidoCliente.Pendiente, esPrimerAbono: true);
        if (abonoCheck.IsFailure)
            return Result.Fail<PedidoClienteDto>(abonoCheck.ErrorCode!, abonoCheck.ErrorMessage!);

        var metodo = request.MetodoPagoAnticipo?.Trim().ToUpperInvariant() ?? string.Empty;
        decimal cambio = 0m;
        decimal? montoRecibido = null;
        var referenciaExterna = request.ReferenciaExternaPago;

        if (metodo == MetodosPagoConstants.Efectivo)
        {
            var ef = VentaMostradorService.ValidarPagoEfectivo(request.MontoAnticipo, request.MontoRecibidoEfectivo);
            if (ef.IsFailure)
                return Result.Fail<PedidoClienteDto>(ef.ErrorCode!, ef.ErrorMessage!);

            cambio = ef.Value;
            montoRecibido = request.MontoRecibidoEfectivo;
        }
        else if (metodo == MetodosPagoConstants.TarjetaMercadoPago)
        {
            if (string.IsNullOrWhiteSpace(referenciaExterna))
            {
                var mp = await _paymentTerminalService.EnviarCobroAsync(
                    new PaymentIntentRequest(
                        request.CajaId,
                        request.UsuarioId,
                        "ABONO_PEDIDO",
                        request.MontoAnticipo,
                        $"Anticipo pedido {request.ClienteNombreCompleto}"),
                    cancellationToken).ConfigureAwait(false);

                if (mp.IsFailure)
                    return Result.Fail<PedidoClienteDto>(mp.ErrorCode!, mp.ErrorMessage!);

                referenciaExterna = mp.Value!.MpPaymentId?.ToString() ?? mp.Value.MpPaymentIntentId;
            }
        }
        else if (metodo != MetodosPagoConstants.Transferencia)
        {
            return Result.Fail<PedidoClienteDto>(ErrorCodes.ValidationError, "Método de pago de anticipo inválido.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var alertasStock = new List<StockBajoEvent>();

        try
        {
            var ahora = DateTime.UtcNow;
            var telefono = request.ClienteTelefono.Trim();
            var nombreCliente = request.ClienteNombreCompleto.Trim();

            var cliente = await db.Clientes
                .FirstOrDefaultAsync(c => c.NegocioId == request.NegocioId && c.TelefonoContacto == telefono, cancellationToken)
                .ConfigureAwait(false);

            if (cliente is null)
            {
                cliente = new Clientes
                {
                    SyncId = Guid.NewGuid(),
                    NegocioId = request.NegocioId,
                    NombreCompleto = nombreCliente,
                    TelefonoContacto = telefono,
                    Notas = string.IsNullOrWhiteSpace(request.ClienteNotas) ? null : request.ClienteNotas.Trim(),
                    FechaCreacionUtc = ahora
                };
                db.Clientes.Add(cliente);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            var folio = $"PED-{request.SucursalId}-{ahora:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}";
            var pedido = new PedidosClientes
            {
                SyncId = Guid.NewGuid(),
                SucursalId = request.SucursalId,
                ClienteId = cliente.ClienteId,
                UsuarioRegistroId = request.UsuarioId,
                FolioPedido = folio,
                SubtotalBruto = subtotalBruto,
                DescuentoRapidoGlobal = request.DescuentoRapidoGlobal,
                DescuentoPromociones = descPromo,
                FechaCreacionUtc = ahora,
                FechaEstimadaEntrega = request.FechaEstimadaEntrega,
                DescontarInventario = request.DescontarInventario,
                Estado = abonoCheck.Value.NuevoEstadoPedido,
                Observaciones = string.IsNullOrWhiteSpace(request.Observaciones) ? null : request.Observaciones.Trim()
            };
            db.PedidosClientes.Add(pedido);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            foreach (var det in detalle)
            {
                db.DetallePedidosClientes.Add(new DetallePedidosClientes
                {
                    PedidoClienteId = pedido.PedidoClienteId,
                    CodigoProducto = det.Prod.CodigoProducto,
                    Cantidad = det.Cantidad,
                    CostoUnitarioHistorico = det.Prod.CostoCompra,
                    PrecioUnitarioCobrado = det.PrecioUnit,
                    DescuentoRapidoItem = det.DescItem,
                    DescuentoPromoItem = 0m
                });

                if (DebeAplicarMovimientoInventario(request.DescontarInventario))
                {
                    var reserva = await StockService.AplicarMovimientoEnContextoAsync(
                        db,
                        request.SucursalId,
                        det.Prod.CodigoProducto,
                        request.UsuarioId,
                        "RESERVA_PEDIDO",
                        det.Cantidad,
                        "PEDIDO",
                        pedido.PedidoClienteId,
                        $"Reserva por pedido {folio}",
                        cancellationToken).ConfigureAwait(false);

                    if (reserva.IsFailure)
                    {
                        await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return Result.Fail<PedidoClienteDto>(reserva.ErrorCode!, reserva.ErrorMessage!);
                    }

                    if (reserva.Value is not null)
                        alertasStock.Add(reserva.Value);
                }
            }

            foreach (var promo in promos.PromocionesAplicadas)
            {
                db.HistorialAplicaciones.Add(new HistorialAplicaciones
                {
                    PromocionId = promo.PromocionId,
                    PedidoClienteId = pedido.PedidoClienteId,
                    NombrePromocionSnapshot = promo.NombrePromocion,
                    TipoPromocionSnapshot = promo.TipoPromocion,
                    MontoDescontado = promo.MontoDescontado,
                    FechaAplicacionUtc = ahora
                });
            }

            var abono = new AbonosPedidoCliente
            {
                PedidoClienteId = pedido.PedidoClienteId,
                CajaId = request.CajaId,
                CorteCajaId = null,
                UsuarioId = request.UsuarioId,
                MetodoPagoCodigo = metodo,
                TipoAbono = abonoCheck.Value.TipoAbono,
                MontoAbonado = request.MontoAnticipo,
                MontoRecibido = montoRecibido,
                CambioEntregado = cambio,
                ReferenciaExterna = referenciaExterna,
                FechaAbonoUtc = ahora
            };
            db.AbonosPedidoCliente.Add(abono);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            if (metodo == MetodosPagoConstants.Efectivo)
            {
                var asiento = await FlujoEfectivoService.RegistrarAsientoEnContextoAsync(
                    db,
                    request.CajaId,
                    request.UsuarioId,
                    NaturalezasFlujoConstants.AnticipoPedido,
                    request.MontoAnticipo,
                    $"Anticipo pedido {folio}",
                    referenciaTipo: "ABONO_PEDIDO",
                    referenciaId: abono.AbonoPedidoId,
                    cancellationToken: cancellationToken).ConfigureAwait(false);

                if (asiento.IsFailure)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return Result.Fail<PedidoClienteDto>(asiento.ErrorCode!, asiento.ErrorMessage!);
                }

                AperturaCajonService.AgregarRegistroEnContexto(
                    db,
                    request.CajaId,
                    request.UsuarioId,
                    "ANTICIPO_PEDIDO",
                    "ABONO_PEDIDO",
                    abono.AbonoPedidoId,
                    $"Anticipo en efectivo pedido {folio}");
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            await _eventBus.PublishAsync(
                new PedidoClienteActualizadoEvent(pedido.PedidoClienteId, pedido.SucursalId, folio, pedido.Estado, abonoCheck.Value.NuevoSaldoPendiente, ahora),
                cancellationToken).ConfigureAwait(false);

            foreach (var alerta in alertasStock)
                await _eventBus.PublishAsync(alerta, cancellationToken).ConfigureAwait(false);

            return Result.Ok(new PedidoClienteDto(
                pedido.PedidoClienteId,
                pedido.SucursalId,
                folio,
                cliente.NombreCompleto,
                cliente.TelefonoContacto,
                totalPedido,
                request.MontoAnticipo,
                abonoCheck.Value.NuevoSaldoPendiente,
                ahora,
                pedido.FechaEstimadaEntrega,
                null,
                pedido.Estado,
                pedido.DescontarInventario));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<PedidoClienteDto>(ErrorCodes.UnexpectedError, $"Error al registrar el pedido: {ex.Message}");
        }
    }

    public async Task<Result<AbonoPedidoDto>> RegistrarAbonoOLiquidacionAsync(
        RegistrarAbonoPedidoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var pedido = await db.PedidosClientes
            .Include(p => p.AbonosPedidoCliente)
            .FirstOrDefaultAsync(p => p.PedidoClienteId == request.PedidoClienteId, cancellationToken)
            .ConfigureAwait(false);

        if (pedido is null)
            return Result.Fail<AbonoPedidoDto>(ErrorCodes.NotFound, "Pedido de cliente no encontrado.");

        var cajaActiva = await db.Cajas
            .AsNoTracking()
            .AnyAsync(c => c.CajaId == request.CajaId && c.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (!cajaActiva)
            return Result.Fail<AbonoPedidoDto>(ErrorCodes.NotFound, "Estación de caja no encontrada o inactiva.");

        var totalPedido = pedido.TotalPedido ?? (pedido.SubtotalBruto - pedido.DescuentoRapidoGlobal - pedido.DescuentoPromociones);
        var abonadoActual = pedido.AbonosPedidoCliente.Sum(a => a.MontoAbonado);

        var check = ValidarYCalcularAbono(totalPedido, abonadoActual, request.MontoAbonado, pedido.Estado);
        if (check.IsFailure)
            return Result.Fail<AbonoPedidoDto>(check.ErrorCode!, check.ErrorMessage!);

        var metodo = request.MetodoPagoCodigo?.Trim().ToUpperInvariant() ?? string.Empty;
        decimal cambio = 0m;
        decimal? montoRecibido = null;
        var referenciaExterna = request.ReferenciaExterna;

        if (metodo == MetodosPagoConstants.Efectivo)
        {
            var ef = VentaMostradorService.ValidarPagoEfectivo(request.MontoAbonado, request.MontoRecibido);
            if (ef.IsFailure)
                return Result.Fail<AbonoPedidoDto>(ef.ErrorCode!, ef.ErrorMessage!);

            cambio = ef.Value;
            montoRecibido = request.MontoRecibido;
        }
        else if (metodo == MetodosPagoConstants.TarjetaMercadoPago && string.IsNullOrWhiteSpace(referenciaExterna))
        {
            var mp = await _paymentTerminalService.EnviarCobroAsync(
                new PaymentIntentRequest(
                    request.CajaId,
                    request.UsuarioId,
                    "ABONO_PEDIDO",
                    request.MontoAbonado,
                    $"Abono pedido {pedido.FolioPedido}"),
                cancellationToken).ConfigureAwait(false);

            if (mp.IsFailure)
                return Result.Fail<AbonoPedidoDto>(mp.ErrorCode!, mp.ErrorMessage!);

            referenciaExterna = mp.Value!.MpPaymentId?.ToString() ?? mp.Value.MpPaymentIntentId;
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var ahora = DateTime.UtcNow;
            var abono = new AbonosPedidoCliente
            {
                PedidoClienteId = pedido.PedidoClienteId,
                CajaId = request.CajaId,
                CorteCajaId = null,
                UsuarioId = request.UsuarioId,
                MetodoPagoCodigo = metodo,
                TipoAbono = check.Value.TipoAbono,
                MontoAbonado = request.MontoAbonado,
                MontoRecibido = montoRecibido,
                CambioEntregado = cambio,
                ReferenciaExterna = referenciaExterna,
                FechaAbonoUtc = ahora
            };
            db.AbonosPedidoCliente.Add(abono);
            pedido.Estado = check.Value.NuevoEstadoPedido;
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            if (metodo == MetodosPagoConstants.Efectivo)
            {
                var asiento = await FlujoEfectivoService.RegistrarAsientoEnContextoAsync(
                    db,
                    request.CajaId,
                    request.UsuarioId,
                    NaturalezasFlujoConstants.LiquidacionPedido,
                    request.MontoAbonado,
                    $"{check.Value.TipoAbono} pedido {pedido.FolioPedido}",
                    referenciaTipo: "ABONO_PEDIDO",
                    referenciaId: abono.AbonoPedidoId,
                    cancellationToken: cancellationToken).ConfigureAwait(false);

                if (asiento.IsFailure)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return Result.Fail<AbonoPedidoDto>(asiento.ErrorCode!, asiento.ErrorMessage!);
                }

                AperturaCajonService.AgregarRegistroEnContexto(
                    db,
                    request.CajaId,
                    request.UsuarioId,
                    "LIQUIDACION_PEDIDO",
                    "ABONO_PEDIDO",
                    abono.AbonoPedidoId,
                    $"Cobro saldo pedido {pedido.FolioPedido}");
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            await _eventBus.PublishAsync(
                new PedidoClienteActualizadoEvent(pedido.PedidoClienteId, pedido.SucursalId, pedido.FolioPedido, pedido.Estado, check.Value.NuevoSaldoPendiente, ahora),
                cancellationToken).ConfigureAwait(false);

            return Result.Ok(new AbonoPedidoDto(
                abono.AbonoPedidoId,
                abono.PedidoClienteId,
                abono.CajaId,
                abono.UsuarioId,
                abono.MetodoPagoCodigo,
                abono.TipoAbono,
                abono.MontoAbonado,
                abono.MontoRecibido,
                abono.CambioEntregado,
                abono.ReferenciaExterna,
                abono.FechaAbonoUtc,
                check.Value.NuevoSaldoPendiente,
                pedido.Estado));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<AbonoPedidoDto>(ErrorCodes.UnexpectedError, $"Error al registrar el abono: {ex.Message}");
        }
    }

    public async Task<Result<PedidoClienteDto>> EntregarPedidoAsync(
        EntregarPedidoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var pedido = await db.PedidosClientes
            .Include(p => p.Cliente)
            .Include(p => p.DetallePedidosClientes)
            .Include(p => p.AbonosPedidoCliente)
            .FirstOrDefaultAsync(p => p.PedidoClienteId == request.PedidoClienteId, cancellationToken)
            .ConfigureAwait(false);

        if (pedido is null)
            return Result.Fail<PedidoClienteDto>(ErrorCodes.NotFound, "Pedido no encontrado.");

        if (pedido.Estado is EstadosConstants.PedidoCliente.Entregado or EstadosConstants.PedidoCliente.Cancelado)
            return Result.Fail<PedidoClienteDto>(ErrorCodes.InvalidOrderState, $"El pedido ya está en estado {pedido.Estado}.");

        var totalPedido = pedido.TotalPedido ?? (pedido.SubtotalBruto - pedido.DescuentoRapidoGlobal - pedido.DescuentoPromociones);
        var abonado = pedido.AbonosPedidoCliente.Sum(a => a.MontoAbonado);
        var saldoPendiente = Math.Round(totalPedido - abonado, 2, MidpointRounding.AwayFromZero);

        // Si aún existe saldo pendiente al momento de la entrega, liquidarlo primero
        if (saldoPendiente > 0m)
        {
            if (string.IsNullOrWhiteSpace(request.MetodoPagoSaldoRestante))
            {
                return Result.Fail<PedidoClienteDto>(
                    ErrorCodes.InsufficientCash,
                    $"El pedido tiene un saldo pendiente de {saldoPendiente:C2}. Especifica el método de pago para liquidarlo al entregar.");
            }

            var liq = await RegistrarAbonoOLiquidacionAsync(
                new RegistrarAbonoPedidoRequestDto(
                    request.PedidoClienteId,
                    request.CajaId,
                    request.UsuarioEntregaId,
                    request.MetodoPagoSaldoRestante,
                    saldoPendiente,
                    request.MontoRecibidoEfectivo,
                    request.ReferenciaExterna),
                cancellationToken).ConfigureAwait(false);

            if (liq.IsFailure)
                return Result.Fail<PedidoClienteDto>(liq.ErrorCode!, liq.ErrorMessage!);

            abonado += saldoPendiente;
            saldoPendiente = 0m;
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var ahora = DateTime.UtcNow;
            if (DebeAplicarMovimientoInventario(pedido.DescontarInventario))
            {
                foreach (var det in pedido.DetallePedidosClientes)
                {
                    var entregaStock = await StockService.AplicarMovimientoEnContextoAsync(
                        db,
                        pedido.SucursalId,
                        det.CodigoProducto,
                        request.UsuarioEntregaId,
                        "ENTREGA_PEDIDO",
                        det.Cantidad,
                        "PEDIDO",
                        pedido.PedidoClienteId,
                        $"Entrega de mercancía pedido {pedido.FolioPedido}",
                        cancellationToken).ConfigureAwait(false);

                    if (entregaStock.IsFailure)
                    {
                        await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return Result.Fail<PedidoClienteDto>(entregaStock.ErrorCode!, entregaStock.ErrorMessage!);
                    }
                }
            }

            pedido.Estado = EstadosConstants.PedidoCliente.Entregado;
            pedido.UsuarioEntregaId = request.UsuarioEntregaId;
            pedido.FechaEntregaRealUtc = ahora;

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            await _eventBus.PublishAsync(
                new PedidoClienteActualizadoEvent(pedido.PedidoClienteId, pedido.SucursalId, pedido.FolioPedido, pedido.Estado, 0m, ahora),
                cancellationToken).ConfigureAwait(false);

            return Result.Ok(new PedidoClienteDto(
                pedido.PedidoClienteId,
                pedido.SucursalId,
                pedido.FolioPedido,
                pedido.Cliente.NombreCompleto,
                pedido.Cliente.TelefonoContacto,
                totalPedido,
                abonado,
                0m,
                pedido.FechaCreacionUtc,
                pedido.FechaEstimadaEntrega,
                ahora,
                pedido.Estado,
                pedido.DescontarInventario));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<PedidoClienteDto>(ErrorCodes.UnexpectedError, $"Error al entregar el pedido: {ex.Message}");
        }
    }

    public async Task<Result> CancelarPedidoAsync(
        CancelarPedidoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var pedido = await db.PedidosClientes
            .Include(p => p.DetallePedidosClientes)
            .Include(p => p.AbonosPedidoCliente)
            .FirstOrDefaultAsync(p => p.PedidoClienteId == request.PedidoClienteId, cancellationToken)
            .ConfigureAwait(false);

        if (pedido is null)
            return Result.Fail(ErrorCodes.NotFound, "Pedido no encontrado.");

        if (pedido.Estado is EstadosConstants.PedidoCliente.Entregado or EstadosConstants.PedidoCliente.Cancelado)
            return Result.Fail(ErrorCodes.InvalidOrderState, $"No se puede cancelar un pedido en estado {pedido.Estado}.");

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (DebeAplicarMovimientoInventario(pedido.DescontarInventario))
            {
                foreach (var det in pedido.DetallePedidosClientes)
                {
                    await StockService.AplicarMovimientoEnContextoAsync(
                        db,
                        pedido.SucursalId,
                        det.CodigoProducto,
                        request.UsuarioId,
                        "LIBERACION_RESERVA",
                        det.Cantidad,
                        "PEDIDO",
                        pedido.PedidoClienteId,
                        $"Liberación de reserva por cancelación de pedido {pedido.FolioPedido}",
                        cancellationToken).ConfigureAwait(false);
                }
            }

            if (request.ReembolsarAbonosEnEfectivo && request.CajaId.HasValue)
            {
                var totalAbonado = pedido.AbonosPedidoCliente.Sum(a => a.MontoAbonado);
                if (totalAbonado > 0m)
                {
                    var cajaValida = await db.Cajas
                        .AsNoTracking()
                        .AnyAsync(c => c.CajaId == request.CajaId.Value && c.Activo, cancellationToken)
                        .ConfigureAwait(false);

                    if (!cajaValida)
                    {
                        await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return Result.Fail(ErrorCodes.NotFound, "Estación de caja no encontrada para reembolsar el anticipo.");
                    }

                    var asiento = await FlujoEfectivoService.RegistrarAsientoEnContextoAsync(
                        db,
                        request.CajaId.Value,
                        request.UsuarioId,
                        NaturalezasFlujoConstants.DevolucionEfectivo,
                        totalAbonado,
                        $"Reembolso cancelación pedido {pedido.FolioPedido}",
                        referenciaTipo: "DEVOLUCION",
                        referenciaId: pedido.PedidoClienteId,
                        cancellationToken: cancellationToken).ConfigureAwait(false);

                    if (asiento.IsFailure)
                    {
                        await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return Result.Fail(asiento.ErrorCode!, asiento.ErrorMessage!);
                    }
                }
            }

            pedido.Estado = EstadosConstants.PedidoCliente.Cancelado;
            if (!string.IsNullOrWhiteSpace(request.Motivo))
                pedido.Observaciones = string.IsNullOrWhiteSpace(pedido.Observaciones)
                    ? request.Motivo.Trim()
                    : $"{pedido.Observaciones} | Cancelado: {request.Motivo.Trim()}";

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            await _eventBus.PublishAsync(
                new PedidoClienteActualizadoEvent(pedido.PedidoClienteId, pedido.SucursalId, pedido.FolioPedido, pedido.Estado, 0m, DateTime.UtcNow),
                cancellationToken).ConfigureAwait(false);

            return Result.Ok();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail(ErrorCodes.UnexpectedError, $"Error al cancelar el pedido: {ex.Message}");
        }
    }

    public async Task<Result<IReadOnlyList<PedidoClienteDto>>> ListarPendientesAsync(
        int sucursalId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var rows = await db.VwPedidosClientesResumen
            .AsNoTracking()
            .Where(v => v.SucursalId == sucursalId
                && (v.Estado == EstadosConstants.PedidoCliente.Pendiente || v.Estado == EstadosConstants.PedidoCliente.LiquidadoPorEntregar))
            .OrderByDescending(v => v.FechaCreacionUtc)
            .Select(v => new PedidoClienteDto(
                v.PedidoClienteId,
                v.SucursalId,
                v.FolioPedido,
                v.ClienteNombre,
                v.ClienteTelefono,
                v.TotalPedido ?? 0m,
                v.TotalAbonado,
                v.SaldoPendiente ?? 0m,
                v.FechaCreacionUtc,
                v.FechaEstimadaEntrega,
                v.FechaEntregaRealUtc,
                v.Estado,
                v.DescontarInventario))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<PedidoClienteDto>>(rows);
    }

    public async Task<Result<IReadOnlyList<PedidoClienteDto>>> ObtenerHistorialAsync(
        int sucursalId,
        PeriodoHistorialPedidos periodo,
        DateTime? desdePersonalizado = null,
        DateTime? hastaPersonalizado = null,
        CancellationToken cancellationToken = default)
    {
        var (desdeUtc, hastaUtc) = CalcularRangoPeriodo(periodo, DateTime.UtcNow, desdePersonalizado, hastaPersonalizado);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var rows = await db.VwPedidosClientesResumen
            .AsNoTracking()
            .Where(v => v.SucursalId == sucursalId && v.FechaCreacionUtc >= desdeUtc && v.FechaCreacionUtc <= hastaUtc)
            .OrderByDescending(v => v.FechaCreacionUtc)
            .Select(v => new PedidoClienteDto(
                v.PedidoClienteId,
                v.SucursalId,
                v.FolioPedido,
                v.ClienteNombre,
                v.ClienteTelefono,
                v.TotalPedido ?? 0m,
                v.TotalAbonado,
                v.SaldoPendiente ?? 0m,
                v.FechaCreacionUtc,
                v.FechaEstimadaEntrega,
                v.FechaEntregaRealUtc,
                v.Estado,
                v.DescontarInventario))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<PedidoClienteDto>>(rows);
    }
}
