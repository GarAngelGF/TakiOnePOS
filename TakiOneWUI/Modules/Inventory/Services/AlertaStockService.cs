using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Inventory.Services;

/// <summary>
/// Consulta la vista keyless [inv].[vw_AlertasStockBajo] para notificaciones Toast y panel de alertas.
/// </summary>
public sealed class AlertaStockService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public AlertaStockService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<IReadOnlyList<AlertaStockDto>>> ObtenerAlertasActivasAsync(
        int sucursalId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var alertas = await db.VwAlertasStockBajo
            .AsNoTracking()
            .Where(a => a.SucursalId == sucursalId)
            .OrderBy(a => a.StockDisponible)
            .ThenBy(a => a.ProductoNombre)
            .Select(a => new AlertaStockDto(
                a.SucursalId,
                a.CodigoProducto,
                a.ProductoNombre,
                a.DepartamentoNombre,
                a.StockActual,
                a.StockReservado,
                a.StockDisponible ?? (a.StockActual - a.StockReservado),
                a.StockMinimo,
                a.NivelAlerta))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<AlertaStockDto>>(alertas);
    }
}
