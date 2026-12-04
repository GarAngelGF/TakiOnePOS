using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.PurchasesReturns;

/// <summary>
/// Recepción de compras a proveedores con afectación automática al inventario, kardex, costo y flujo de caja.
/// </summary>
public sealed class CompraService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public CompraService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<CompraDto>> RegistrarCompraAsync(
        RegistrarCompraRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
            return Result.Fail<CompraDto>(ErrorCodes.ValidationError, "La compra debe incluir al menos un producto.");

        if (request.PagadaDesdeCaja && !request.CajaId.HasValue)
            return Result.Fail<CompraDto>(ErrorCodes.ValidationError, "Se requiere una estación de caja activa para pagar la compra desde caja.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var proveedor = await db.Proveedores
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProveedorId == request.ProveedorId && p.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (proveedor is null)
            return Result.Fail<CompraDto>(ErrorCodes.NotFound, "Proveedor no encontrado o inactivo.");

        Cajas? caja = null;
        if (request.PagadaDesdeCaja && request.CajaId.HasValue)
        {
            caja = await db.Cajas
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.CajaId == request.CajaId.Value && c.Activo, cancellationToken)
                .ConfigureAwait(false);

            if (caja is null)
                return Result.Fail<CompraDto>(ErrorCodes.NotFound, "Estación de caja no encontrada o inactiva.");
        }

        decimal totalCompra = 0m;
        foreach (var item in request.Items)
        {
            if (item.Cantidad <= 0m || item.CostoUnitario < 0m)
                return Result.Fail<CompraDto>(ErrorCodes.ValidationError, $"Cantidad o costo inválido para '{item.CodigoProducto}'.");

            totalCompra += Math.Round(item.Cantidad * item.CostoUnitario, 2, MidpointRounding.AwayFromZero);
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var ahora = DateTime.UtcNow;
            var compra = new Compras
            {
                SyncId = Guid.NewGuid(),
                SucursalId = request.SucursalId,
                ProveedorId = request.ProveedorId,
                OrdenCompraId = request.OrdenCompraId,
                CajaId = request.PagadaDesdeCaja ? request.CajaId : null,
                CorteCajaId = null,
                UsuarioId = request.UsuarioId,
                FolioDocumento = string.IsNullOrWhiteSpace(request.FolioDocumento) ? null : request.FolioDocumento.Trim(),
                TotalCompra = totalCompra,
                PagadaDesdeCaja = request.PagadaDesdeCaja,
                Estado = EstadosConstants.Compra.Registrada,
                FechaCompraUtc = ahora,
                Notas = string.IsNullOrWhiteSpace(request.Notas) ? null : request.Notas.Trim()
            };
            db.Compras.Add(compra);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            foreach (var item in request.Items)
            {
                var codigo = item.CodigoProducto.Trim();
                db.DetalleCompras.Add(new DetalleCompras
                {
                    CompraId = compra.CompraId,
                    CodigoProducto = codigo,
                    Cantidad = item.Cantidad,
                    CostoUnitario = item.CostoUnitario
                });

                var prod = await db.Productos.FirstOrDefaultAsync(p => p.CodigoProducto == codigo, cancellationToken).ConfigureAwait(false);
                if (prod is not null)
                {
                    prod.CostoCompra = item.CostoUnitario;
                    prod.FechaActualizacionUtc = ahora;
                }

                var stock = await StockService.AplicarMovimientoEnContextoAsync(
                    db,
                    request.SucursalId,
                    codigo,
                    request.UsuarioId,
                    "COMPRA",
                    item.Cantidad,
                    "COMPRA",
                    compra.CompraId,
                    $"Compra #{compra.CompraId} ({proveedor.NombreComercial})",
                    cancellationToken).ConfigureAwait(false);

                if (stock.IsFailure)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return Result.Fail<CompraDto>(stock.ErrorCode!, stock.ErrorMessage!);
                }
            }

            if (request.OrdenCompraId.HasValue)
            {
                var orden = await db.OrdenesCompra
                    .FirstOrDefaultAsync(o => o.OrdenCompraId == request.OrdenCompraId.Value, cancellationToken)
                    .ConfigureAwait(false);

                if (orden is not null && orden.Estado != EstadosConstants.OrdenCompra.Cancelada)
                    orden.Estado = EstadosConstants.OrdenCompra.Recibida;
            }

            if (request.PagadaDesdeCaja && caja is not null && totalCompra > 0m)
            {
                var asiento = await FlujoEfectivoService.RegistrarAsientoEnContextoAsync(
                    db,
                    caja.CajaId,
                    request.UsuarioId,
                    NaturalezasFlujoConstants.CompraProveedor,
                    totalCompra,
                    $"Compra a {proveedor.NombreComercial} #{compra.CompraId}",
                    referenciaTipo: "COMPRA",
                    referenciaId: compra.CompraId,
                    cancellationToken: cancellationToken).ConfigureAwait(false);

                if (asiento.IsFailure)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return Result.Fail<CompraDto>(asiento.ErrorCode!, asiento.ErrorMessage!);
                }

                AperturaCajonService.AgregarRegistroEnContexto(
                    db,
                    caja.CajaId,
                    request.UsuarioId,
                    "COMPRA_PROVEEDOR",
                    "COMPRA",
                    compra.CompraId,
                    $"Pago compra a {proveedor.NombreComercial}");
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            return Result.Ok(new CompraDto(
                compra.CompraId,
                compra.SucursalId,
                compra.ProveedorId,
                proveedor.NombreComercial,
                compra.OrdenCompraId,
                compra.CajaId,
                compra.FolioDocumento,
                compra.TotalCompra,
                compra.PagadaDesdeCaja,
                compra.Estado,
                compra.FechaCompraUtc,
                compra.Notas));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<CompraDto>(ErrorCodes.UnexpectedError, $"Error al registrar la compra: {ex.Message}");
        }
    }

    public async Task<Result<IReadOnlyList<CompraDto>>> ListarAsync(
        int sucursalId,
        DateTime? desdeUtc = null,
        DateTime? hastaUtc = null,
        int? proveedorId = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.Compras
            .AsNoTracking()
            .Include(c => c.Proveedor)
            .Include(c => c.DetalleCompras)
                .ThenInclude(d => d.CodigoProductoNavigation)
            .Where(c => c.SucursalId == sucursalId);

        if (proveedorId.HasValue)
            query = query.Where(c => c.ProveedorId == proveedorId.Value);

        if (desdeUtc.HasValue)
            query = query.Where(c => c.FechaCompraUtc >= desdeUtc.Value);

        if (hastaUtc.HasValue)
            query = query.Where(c => c.FechaCompraUtc <= hastaUtc.Value);

        var rows = await query
            .OrderByDescending(c => c.FechaCompraUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var list = rows.Select(c =>
        {
            var detalles = c.DetalleCompras
                .Select(d => new DetalleCompraDto(
                    d.CodigoProducto,
                    d.CodigoProductoNavigation.Nombre,
                    d.Cantidad,
                    d.CostoUnitario,
                    d.Subtotal ?? Math.Round(d.Cantidad * d.CostoUnitario, 2, MidpointRounding.AwayFromZero)))
                .ToList();

            return new CompraDto(
                c.CompraId,
                c.SucursalId,
                c.ProveedorId,
                c.Proveedor.NombreComercial,
                c.OrdenCompraId,
                c.CajaId,
                c.FolioDocumento,
                c.TotalCompra,
                c.PagadaDesdeCaja,
                c.Estado,
                c.FechaCompraUtc,
                c.Notas,
                detalles);
        }).ToList();

        return Result.Ok<IReadOnlyList<CompraDto>>(list);
    }
}
