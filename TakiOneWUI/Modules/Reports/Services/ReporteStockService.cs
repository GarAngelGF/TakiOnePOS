using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Reports.Services;

public sealed class ReporteStockService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public ReporteStockService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<ReporteStockDto>> GenerarAsync(
        int sucursalId,
        bool soloAlertas = false,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.InventarioSucursal
            .AsNoTracking()
            .Include(i => i.CodigoProductoNavigation)
                .ThenInclude(p => p.Departamento)
            .Where(i => i.SucursalId == sucursalId
                && i.CodigoProductoNavigation.Activo
                && !i.CodigoProductoNavigation.EsServicio
                && i.CodigoProductoNavigation.ControlaStock);

        var raw = await query
            .OrderBy(i => i.StockActual - i.StockReservado)
            .ThenBy(i => i.CodigoProductoNavigation.Nombre)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var lineas = raw.Select(i =>
        {
            var disp = i.StockDisponible ?? (i.StockActual - i.StockReservado);
            var nivel = disp <= 0m ? "AGOTADO" : (disp <= i.StockMinimo ? "STOCK_BAJO" : "NORMAL");
            var precio = i.PrecioVentaSucursal ?? i.CodigoProductoNavigation.PrecioVenta;
            var valorCosto = Math.Round(i.StockActual * i.CodigoProductoNavigation.CostoCompra, 2, MidpointRounding.AwayFromZero);

            return new LineaReporteStockDto(
                i.CodigoProducto,
                i.CodigoProductoNavigation.Nombre,
                i.CodigoProductoNavigation.Departamento.Nombre,
                i.StockActual,
                i.StockReservado,
                disp,
                i.StockMinimo,
                i.CodigoProductoNavigation.CostoCompra,
                precio,
                valorCosto,
                nivel);
        }).ToList();

        if (soloAlertas)
            lineas = lineas.Where(l => l.NivelAlerta != "NORMAL").ToList();

        return Result.Ok(new ReporteStockDto(
            sucursalId,
            lineas.Count,
            lineas.Count(l => l.NivelAlerta == "AGOTADO"),
            lineas.Count(l => l.NivelAlerta == "STOCK_BAJO"),
            lineas.Sum(l => l.ValorCostoInventario),
            lineas));
    }
}
