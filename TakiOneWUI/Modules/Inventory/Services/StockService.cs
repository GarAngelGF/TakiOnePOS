using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Events;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Inventory.Services;

/// <summary>
/// Motor transaccional de stock por sucursal (actual, reservado y kardex inmutable).
/// Omite automáticamente validaciones y descuentos para servicios / intangibles.
/// </summary>
public sealed class StockService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly IEventBus _eventBus;

    public StockService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        IEventBus eventBus)
    {
        _dbFactory = dbFactory;
        _eventBus = eventBus;
    }

    public async Task<Result<bool>> VerificarDisponibilidadAsync(
        int sucursalId,
        string codigoProducto,
        decimal cantidadRequerida,
        CancellationToken cancellationToken = default)
    {
        if (cantidadRequerida <= 0m)
            return Result.Fail<bool>(ErrorCodes.ValidationError, "La cantidad solicitada debe ser mayor a cero.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var producto = await db.Productos
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.CodigoProducto == codigoProducto && p.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (producto is null)
            return Result.Fail<bool>(ErrorCodes.NotFound, $"Producto '{codigoProducto}' no encontrado o inactivo.");

        // Los servicios o productos sin control de stock siempre están disponibles
        if (producto.EsServicio || !producto.ControlaStock)
            return Result.Ok(true);

        var inv = await db.InventarioSucursal
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.SucursalId == sucursalId && i.CodigoProducto == codigoProducto, cancellationToken)
            .ConfigureAwait(false);

        var disponible = inv is null ? 0m : (inv.StockActual - inv.StockReservado);
        return Result.Ok(disponible >= cantidadRequerida);
    }

    public async Task<Result> AjustarStockManualAsync(
        AjustarStockRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.Cantidad <= 0m)
            return Result.Fail(ErrorCodes.ValidationError, "La cantidad del ajuste debe ser mayor a cero.");

        if (string.IsNullOrWhiteSpace(request.Motivo))
            return Result.Fail(ErrorCodes.ValidationError, "El motivo del ajuste manual es obligatorio.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        var tipo = request.EsIncremento ? "AJUSTE_POSITIVO" : "AJUSTE_NEGATIVO";
        var result = await AplicarMovimientoEnContextoAsync(
            db,
            request.SucursalId,
            request.CodigoProducto,
            request.UsuarioId,
            tipo,
            request.Cantidad,
            "AJUSTE_MANUAL",
            referenciaId: null,
            request.Motivo.Trim(),
            cancellationToken).ConfigureAwait(false);

        if (result.IsFailure)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

        if (result.Value is not null)
            await _eventBus.PublishAsync(result.Value, cancellationToken).ConfigureAwait(false);

        return Result.Ok();
    }

    /// <summary>
    /// Aplica un movimiento atómico de inventario y kardex dentro de un DbContext/transacción existente.
    /// Devuelve un StockBajoEvent opcional cuando el stock disponible cae al mínimo o a cero.
    /// </summary>
    public static async Task<Result<StockBajoEvent?>> AplicarMovimientoEnContextoAsync(
        TakiOneDbContext db,
        int sucursalId,
        string codigoProducto,
        int usuarioId,
        string tipoMovimiento,
        decimal cantidad,
        string referenciaTipo,
        long? referenciaId,
        string? motivo,
        CancellationToken cancellationToken = default)
    {
        if (cantidad <= 0m)
            return Result.Fail<StockBajoEvent?>(ErrorCodes.ValidationError, "La cantidad del movimiento de stock debe ser positiva.");

        var producto = await db.Productos
            .FirstOrDefaultAsync(p => p.CodigoProducto == codigoProducto, cancellationToken)
            .ConfigureAwait(false);

        if (producto is null)
            return Result.Fail<StockBajoEvent?>(ErrorCodes.NotFound, $"Producto '{codigoProducto}' no encontrado.");

        // Servicios e intangibles omiten control de inventario
        if (producto.EsServicio || !producto.ControlaStock)
            return Result.Ok<StockBajoEvent?>(null);

        var inv = await db.InventarioSucursal
            .FirstOrDefaultAsync(i => i.SucursalId == sucursalId && i.CodigoProducto == codigoProducto, cancellationToken)
            .ConfigureAwait(false);

        var ahora = DateTime.UtcNow;
        if (inv is null)
        {
            inv = new InventarioSucursal
            {
                SucursalId = sucursalId,
                CodigoProducto = codigoProducto,
                StockActual = 0m,
                StockReservado = 0m,
                StockMinimo = 0m,
                FechaActualizacionUtc = ahora
            };
            db.InventarioSucursal.Add(inv);
        }

        var actualPrevio = inv.StockActual;
        var reservadoPrevio = inv.StockReservado;
        var actualPosterior = actualPrevio;
        var reservadoPosterior = reservadoPrevio;

        switch (tipoMovimiento)
        {
            case "VENTA":
            case "AJUSTE_NEGATIVO":
            case "DEVOLUCION_PROVEEDOR":
                if ((actualPrevio - reservadoPrevio) < cantidad)
                {
                    return Result.Fail<StockBajoEvent?>(
                        ErrorCodes.InsufficientStock,
                        $"Stock disponible insuficiente para '{producto.Nombre}' (disponible: {actualPrevio - reservadoPrevio:N3}, requerido: {cantidad:N3}).");
                }
                actualPosterior -= cantidad;
                break;

            case "COMPRA":
            case "DEVOLUCION_CLIENTE":
            case "AJUSTE_POSITIVO":
            case "STOCK_INICIAL":
                actualPosterior += cantidad;
                break;

            case "RESERVA_PEDIDO":
                if ((actualPrevio - reservadoPrevio) < cantidad)
                {
                    return Result.Fail<StockBajoEvent?>(
                        ErrorCodes.InsufficientStock,
                        $"Stock disponible insuficiente para reservar '{producto.Nombre}' (disponible: {actualPrevio - reservadoPrevio:N3}, requerido: {cantidad:N3}).");
                }
                reservadoPosterior += cantidad;
                break;

            case "ENTREGA_PEDIDO":
                if (reservadoPrevio < cantidad || actualPrevio < cantidad)
                {
                    return Result.Fail<StockBajoEvent?>(
                        ErrorCodes.InsufficientStock,
                        $"Stock reservado insuficiente para entregar '{producto.Nombre}'.");
                }
                actualPosterior -= cantidad;
                reservadoPosterior -= cantidad;
                break;

            case "LIBERACION_RESERVA":
                if (reservadoPrevio < cantidad)
                {
                    return Result.Fail<StockBajoEvent?>(
                        ErrorCodes.ValidationError,
                        $"No es posible liberar más stock reservado del existente para '{producto.Nombre}'.");
                }
                reservadoPosterior -= cantidad;
                break;

            default:
                return Result.Fail<StockBajoEvent?>(ErrorCodes.ValidationError, $"Tipo de movimiento de kardex no reconocido: '{tipoMovimiento}'.");
        }

        if (actualPosterior < 0m || reservadoPosterior < 0m || reservadoPosterior > actualPosterior)
        {
            return Result.Fail<StockBajoEvent?>(ErrorCodes.ValidationError, "El movimiento violaría la integridad de saldos de inventario.");
        }

        inv.StockActual = actualPosterior;
        inv.StockReservado = reservadoPosterior;
        inv.FechaActualizacionUtc = ahora;

        db.KardexInventario.Add(new KardexInventario
        {
            SucursalId = sucursalId,
            CodigoProducto = codigoProducto,
            UsuarioId = usuarioId,
            TipoMovimiento = tipoMovimiento,
            Cantidad = cantidad,
            StockActualPrevio = actualPrevio,
            StockActualPosterior = actualPosterior,
            StockReservadoPrevio = reservadoPrevio,
            StockReservadoPosterior = reservadoPosterior,
            ReferenciaTipo = referenciaTipo,
            ReferenciaId = referenciaId,
            Motivo = motivo,
            FechaHoraUtc = ahora
        });

        var disponiblePosterior = actualPosterior - reservadoPosterior;
        StockBajoEvent? alerta = null;
        if (disponiblePosterior <= inv.StockMinimo)
        {
            alerta = new StockBajoEvent(
                sucursalId,
                codigoProducto,
                producto.Nombre,
                disponiblePosterior,
                inv.StockMinimo,
                disponiblePosterior <= 0m ? "AGOTADO" : "STOCK_BAJO",
                ahora);
        }

        return Result.Ok(alerta);
    }
}
