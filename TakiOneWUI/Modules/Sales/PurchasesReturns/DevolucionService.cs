using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.CashSessions;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.PurchasesReturns;

/// <summary>
/// Gestión unificada de devoluciones de clientes (ventas/pedidos) y devoluciones a proveedores,
/// afectando inventario, kardex y flujo de efectivo según aplique.
/// </summary>
public sealed class DevolucionService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public DevolucionService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<DevolucionDto>> RegistrarDevolucionAsync(
        RegistrarDevolucionRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
            return Result.Fail<DevolucionDto>(ErrorCodes.ValidationError, "Debes incluir al menos un producto a devolver.");

        if (string.IsNullOrWhiteSpace(request.Motivo) || request.Motivo.Trim().Length < 3)
            return Result.Fail<DevolucionDto>(ErrorCodes.ValidationError, "El motivo de la devolución es obligatorio.");

        var tipo = request.TipoDevolucion?.Trim().ToUpperInvariant() ?? string.Empty;
        var origenValido =
            (tipo == "CLIENTE_VENTA" && request.VentaId.HasValue && !request.PedidoClienteId.HasValue && !request.CompraId.HasValue) ||
            (tipo == "CLIENTE_PEDIDO" && request.PedidoClienteId.HasValue && !request.VentaId.HasValue && !request.CompraId.HasValue) ||
            (tipo == "PROVEEDOR" && request.CompraId.HasValue && !request.VentaId.HasValue && !request.PedidoClienteId.HasValue);

        if (!origenValido)
            return Result.Fail<DevolucionDto>(ErrorCodes.ValidationError, "El tipo de devolución no coincide con el documento de origen proporcionado.");

        if (request.AfectaCajaEfectivo && !request.SesionCajaId.HasValue)
            return Result.Fail<DevolucionDto>(ErrorCodes.CashSessionClosed, "Se requiere una sesión de caja abierta cuando la devolución afecta efectivo.");

        decimal montoReembolsado = 0m;
        foreach (var item in request.Items)
        {
            if (item.Cantidad <= 0m || item.MontoUnitario < 0m)
                return Result.Fail<DevolucionDto>(ErrorCodes.ValidationError, $"Valores inválidos en devolución de '{item.CodigoProducto}'.");

            montoReembolsado += Math.Round(item.Cantidad * item.MontoUnitario, 2, MidpointRounding.AwayFromZero);
        }

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        SesionesCaja? sesion = null;
        if (request.AfectaCajaEfectivo && request.SesionCajaId.HasValue)
        {
            sesion = await db.SesionesCaja
                .FirstOrDefaultAsync(s => s.SesionCajaId == request.SesionCajaId.Value && s.Estado == EstadosConstants.SesionCaja.Abierta, cancellationToken)
                .ConfigureAwait(false);

            if (sesion is null)
                return Result.Fail<DevolucionDto>(ErrorCodes.CashSessionClosed, "Sesión de caja no encontrada o cerrada.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var ahora = DateTime.UtcNow;
            var dev = new Devoluciones
            {
                SyncId = Guid.NewGuid(),
                SucursalId = request.SucursalId,
                SesionCajaId = request.AfectaCajaEfectivo ? request.SesionCajaId : null,
                UsuarioId = request.UsuarioId,
                TipoDevolucion = tipo,
                VentaId = request.VentaId,
                PedidoClienteId = request.PedidoClienteId,
                CompraId = request.CompraId,
                MontoReembolsado = montoReembolsado,
                AfectaCajaEfectivo = request.AfectaCajaEfectivo,
                Motivo = request.Motivo.Trim(),
                FechaDevolucionUtc = ahora
            };
            db.Devoluciones.Add(dev);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            foreach (var item in request.Items)
            {
                var codigo = item.CodigoProducto.Trim();
                db.DetalleDevoluciones.Add(new DetalleDevoluciones
                {
                    DevolucionId = dev.DevolucionId,
                    CodigoProducto = codigo,
                    Cantidad = item.Cantidad,
                    MontoUnitario = item.MontoUnitario,
                    ReingresaInventario = item.ReingresaInventario
                });

                if (item.ReingresaInventario || tipo == "PROVEEDOR")
                {
                    var movTipo = tipo == "PROVEEDOR" ? "DEVOLUCION_PROVEEDOR" : "DEVOLUCION_CLIENTE";
                    var stock = await StockService.AplicarMovimientoEnContextoAsync(
                        db,
                        request.SucursalId,
                        codigo,
                        request.UsuarioId,
                        movTipo,
                        item.Cantidad,
                        "DEVOLUCION",
                        dev.DevolucionId,
                        request.Motivo.Trim(),
                        cancellationToken).ConfigureAwait(false);

                    if (stock.IsFailure)
                    {
                        await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return Result.Fail<DevolucionDto>(stock.ErrorCode!, stock.ErrorMessage!);
                    }
                }
            }

            if (tipo == "CLIENTE_VENTA" && request.VentaId.HasValue)
            {
                var venta = await db.Ventas.FirstOrDefaultAsync(v => v.VentaId == request.VentaId.Value, cancellationToken).ConfigureAwait(false);
                if (venta is not null)
                {
                    var totalVenta = venta.TotalVenta ?? (venta.SubtotalBruto - venta.DescuentoRapidoGlobal - venta.DescuentoPromociones);
                    venta.Estado = montoReembolsado >= totalVenta
                        ? EstadosConstants.Venta.DevueltaTotal
                        : EstadosConstants.Venta.DevueltaParcial;
                }
            }

            if (request.AfectaCajaEfectivo && sesion is not null && montoReembolsado > 0m)
            {
                var naturaleza = tipo == "PROVEEDOR"
                    ? NaturalezasFlujoConstants.IngresoExtra
                    : NaturalezasFlujoConstants.DevolucionEfectivo;

                var asiento = await FlujoEfectivoService.RegistrarAsientoEnContextoAsync(
                    db,
                    sesion,
                    request.UsuarioId,
                    naturaleza,
                    montoReembolsado,
                    $"Devolución ({tipo}) #{dev.DevolucionId}",
                    referenciaTipo: "DEVOLUCION",
                    referenciaId: dev.DevolucionId,
                    cancellationToken: cancellationToken).ConfigureAwait(false);

                if (asiento.IsFailure)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return Result.Fail<DevolucionDto>(asiento.ErrorCode!, asiento.ErrorMessage!);
                }

                AperturaCajonService.AgregarRegistroEnContexto(
                    db,
                    sesion.SesionCajaId,
                    request.UsuarioId,
                    "DEVOLUCION",
                    "DEVOLUCION",
                    dev.DevolucionId,
                    request.Motivo.Trim());
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            return Result.Ok(new DevolucionDto(
                dev.DevolucionId,
                dev.SucursalId,
                dev.SesionCajaId,
                dev.TipoDevolucion,
                dev.VentaId,
                dev.PedidoClienteId,
                dev.CompraId,
                dev.MontoReembolsado,
                dev.AfectaCajaEfectivo,
                dev.Motivo,
                dev.FechaDevolucionUtc));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<DevolucionDto>(ErrorCodes.UnexpectedError, $"Error al registrar la devolución: {ex.Message}");
        }
    }

    public async Task<Result<IReadOnlyList<DevolucionDto>>> ListarAsync(
        int sucursalId,
        DateTime? desdeUtc = null,
        DateTime? hastaUtc = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.Devoluciones
            .AsNoTracking()
            .Where(d => d.SucursalId == sucursalId);

        if (desdeUtc.HasValue)
            query = query.Where(d => d.FechaDevolucionUtc >= desdeUtc.Value);

        if (hastaUtc.HasValue)
            query = query.Where(d => d.FechaDevolucionUtc <= hastaUtc.Value);

        var rows = await query
            .OrderByDescending(d => d.FechaDevolucionUtc)
            .Select(d => new DevolucionDto(
                d.DevolucionId,
                d.SucursalId,
                d.SesionCajaId,
                d.TipoDevolucion,
                d.VentaId,
                d.PedidoClienteId,
                d.CompraId,
                d.MontoReembolsado,
                d.AfectaCajaEfectivo,
                d.Motivo,
                d.FechaDevolucionUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<DevolucionDto>>(rows);
    }
}
