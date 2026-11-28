using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Inventory.Services;

public sealed class KardexService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public KardexService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<IReadOnlyList<KardexMovimientoDto>>> ConsultarAsync(
        int sucursalId,
        string? codigoProducto = null,
        DateTime? desdeUtc = null,
        DateTime? hastaUtc = null,
        int limite = 200,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.KardexInventario
            .AsNoTracking()
            .Include(k => k.CodigoProductoNavigation)
            .Include(k => k.Usuario)
            .Where(k => k.SucursalId == sucursalId);

        if (!string.IsNullOrWhiteSpace(codigoProducto))
            query = query.Where(k => k.CodigoProducto == codigoProducto.Trim());

        if (desdeUtc.HasValue)
            query = query.Where(k => k.FechaHoraUtc >= desdeUtc.Value);

        if (hastaUtc.HasValue)
            query = query.Where(k => k.FechaHoraUtc <= hastaUtc.Value);

        var rows = await query
            .OrderByDescending(k => k.FechaHoraUtc)
            .Take(Math.Clamp(limite, 1, 1000))
            .Select(k => new KardexMovimientoDto(
                k.KardexId,
                k.SucursalId,
                k.CodigoProducto,
                k.CodigoProductoNavigation.Nombre,
                k.UsuarioId,
                k.Usuario.NombreMostrar,
                k.TipoMovimiento,
                k.Cantidad,
                k.StockActualPrevio,
                k.StockActualPosterior,
                k.StockReservadoPrevio,
                k.StockReservadoPosterior,
                k.ReferenciaTipo,
                k.ReferenciaId,
                k.Motivo,
                k.FechaHoraUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<KardexMovimientoDto>>(rows);
    }
}
