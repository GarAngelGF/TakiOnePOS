using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Suppliers.Services;

public sealed class OrdenCompraService
{
    private static readonly HashSet<string> EstadosValidos = new(StringComparer.OrdinalIgnoreCase)
    {
        EstadosConstants.OrdenCompra.Pendiente,
        EstadosConstants.OrdenCompra.Enviada,
        EstadosConstants.OrdenCompra.Parcial,
        EstadosConstants.OrdenCompra.Recibida,
        EstadosConstants.OrdenCompra.Cancelada
    };

    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public OrdenCompraService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<OrdenCompraDto>> CrearOrdenAsync(
        CrearOrdenCompraRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
            return Result.Fail<OrdenCompraDto>(ErrorCodes.ValidationError, "La orden de compra debe contener al menos un producto.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var proveedor = await db.Proveedores
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProveedorId == request.ProveedorId && p.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (proveedor is null)
            return Result.Fail<OrdenCompraDto>(ErrorCodes.NotFound, "Proveedor no encontrado o inactivo.");

        var codigos = request.Items.Select(i => i.CodigoProducto.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var productos = await db.Productos
            .AsNoTracking()
            .Where(p => codigos.Contains(p.CodigoProducto))
            .ToDictionaryAsync(p => p.CodigoProducto, p => p.Nombre, StringComparer.OrdinalIgnoreCase, cancellationToken)
            .ConfigureAwait(false);

        foreach (var item in request.Items)
        {
            if (item.CantidadSolicitada <= 0m || item.CostoUnitarioEstimado < 0m)
                return Result.Fail<OrdenCompraDto>(ErrorCodes.ValidationError, $"Cantidad o costo inválido para '{item.CodigoProducto}'.");

            if (!productos.ContainsKey(item.CodigoProducto.Trim()))
                return Result.Fail<OrdenCompraDto>(ErrorCodes.NotFound, $"Producto '{item.CodigoProducto}' no encontrado.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var ahora = DateTime.UtcNow;
            var folio = $"OC-{request.SucursalId}-{ahora:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}";

            var orden = new OrdenesCompra
            {
                SyncId = Guid.NewGuid(),
                SucursalId = request.SucursalId,
                ProveedorId = request.ProveedorId,
                UsuarioId = request.UsuarioId,
                FolioOrden = folio,
                FechaEmisionUtc = ahora,
                FechaEstimadaEntrega = request.FechaEstimadaEntrega,
                Estado = EstadosConstants.OrdenCompra.Pendiente,
                Observaciones = string.IsNullOrWhiteSpace(request.Observaciones) ? null : request.Observaciones.Trim()
            };
            db.OrdenesCompra.Add(orden);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            var detallesDto = new List<DetalleOrdenCompraDto>();
            foreach (var grupo in request.Items.GroupBy(i => i.CodigoProducto.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                var cantidadTotal = grupo.Sum(x => x.CantidadSolicitada);
                var costoUnit = grupo.Last().CostoUnitarioEstimado;
                var subtotal = Math.Round(cantidadTotal * costoUnit, 2, MidpointRounding.AwayFromZero);

                db.DetalleOrdenesCompra.Add(new DetalleOrdenesCompra
                {
                    OrdenCompraId = orden.OrdenCompraId,
                    CodigoProducto = grupo.Key,
                    CantidadSolicitada = cantidadTotal,
                    CostoUnitarioEstimado = costoUnit
                });

                detallesDto.Add(new DetalleOrdenCompraDto(grupo.Key, productos[grupo.Key], cantidadTotal, costoUnit, subtotal));
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            return Result.Ok(new OrdenCompraDto(
                orden.OrdenCompraId,
                orden.SucursalId,
                orden.ProveedorId,
                proveedor.NombreComercial,
                orden.UsuarioId,
                folio,
                orden.FechaEmisionUtc,
                orden.FechaEstimadaEntrega,
                orden.Estado,
                orden.Observaciones,
                detallesDto.Sum(d => d.SubtotalEstimado),
                detallesDto));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<OrdenCompraDto>(ErrorCodes.UnexpectedError, $"Error al crear la orden de compra: {ex.Message}");
        }
    }

    public async Task<Result<IReadOnlyList<OrdenCompraDto>>> ListarAsync(
        int sucursalId,
        int? proveedorId = null,
        string? estado = null,
        DateTime? desdeUtc = null,
        DateTime? hastaUtc = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.OrdenesCompra
            .AsNoTracking()
            .Include(o => o.Proveedor)
            .Include(o => o.DetalleOrdenesCompra)
                .ThenInclude(d => d.CodigoProductoNavigation)
            .Where(o => o.SucursalId == sucursalId);

        if (proveedorId.HasValue)
            query = query.Where(o => o.ProveedorId == proveedorId.Value);

        if (!string.IsNullOrWhiteSpace(estado))
            query = query.Where(o => o.Estado == estado.Trim().ToUpperInvariant());

        if (desdeUtc.HasValue)
            query = query.Where(o => o.FechaEmisionUtc >= desdeUtc.Value);

        if (hastaUtc.HasValue)
            query = query.Where(o => o.FechaEmisionUtc <= hastaUtc.Value);

        var rows = await query
            .OrderByDescending(o => o.FechaEmisionUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var dtos = rows.Select(o =>
        {
            var dets = o.DetalleOrdenesCompra.Select(d => new DetalleOrdenCompraDto(
                d.CodigoProducto,
                d.CodigoProductoNavigation.Nombre,
                d.CantidadSolicitada,
                d.CostoUnitarioEstimado,
                d.SubtotalEstimado ?? Math.Round(d.CantidadSolicitada * d.CostoUnitarioEstimado, 2, MidpointRounding.AwayFromZero))).ToList();

            return new OrdenCompraDto(
                o.OrdenCompraId,
                o.SucursalId,
                o.ProveedorId,
                o.Proveedor.NombreComercial,
                o.UsuarioId,
                o.FolioOrden,
                o.FechaEmisionUtc,
                o.FechaEstimadaEntrega,
                o.Estado,
                o.Observaciones,
                dets.Sum(x => x.SubtotalEstimado),
                dets);
        }).ToList();

        return Result.Ok<IReadOnlyList<OrdenCompraDto>>(dtos);
    }

    public async Task<Result> ActualizarEstadoAsync(
        long ordenCompraId,
        string nuevoEstado,
        CancellationToken cancellationToken = default)
    {
        var estado = nuevoEstado?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!EstadosValidos.Contains(estado))
            return Result.Fail(ErrorCodes.ValidationError, $"Estado de orden de compra inválido: '{nuevoEstado}'.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var orden = await db.OrdenesCompra.FirstOrDefaultAsync(o => o.OrdenCompraId == ordenCompraId, cancellationToken).ConfigureAwait(false);
        if (orden is null)
            return Result.Fail(ErrorCodes.NotFound, "Orden de compra no encontrada.");

        orden.Estado = estado;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok();
    }
}
