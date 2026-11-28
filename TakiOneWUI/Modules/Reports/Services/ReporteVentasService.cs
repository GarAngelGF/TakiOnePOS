using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Reports.Services;

/// <summary>
/// Consulta [pos].[vw_ReporteVentasSeparado] para presentar en apartados separados
/// las ventas regulares de mostrador frente a los pedidos con anticipo y saldo contra entrega.
/// </summary>
public sealed class ReporteVentasService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public ReporteVentasService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<ReporteVentasSeparadoDto>> GenerarAsync(
        int sucursalId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken cancellationToken = default)
    {
        if (hasta < desde)
            return Result.Fail<ReporteVentasSeparadoDto>(ErrorCodes.ValidationError, "La fecha final no puede ser menor a la inicial.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var rows = await db.VwReporteVentasSeparado
            .AsNoTracking()
            .Where(v => v.SucursalId == sucursalId && v.FechaUtc >= desde && v.FechaUtc <= hasta)
            .OrderByDescending(v => v.FechaUtc)
            .ThenByDescending(v => v.DocumentoId)
            .Select(v => new LineaReporteVentaDto(
                v.ModalidadVenta,
                v.FechaUtc,
                v.DocumentoId,
                v.Folio,
                v.Estado,
                v.IngresoVenta ?? 0m,
                v.CostoTotal,
                v.GananciaBruta ?? 0m))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var mostrador = rows.Where(r => r.ModalidadVenta == "MOSTRADOR").ToList();
        var pedidos = rows.Where(r => r.ModalidadVenta == "PEDIDO_ANTICIPO").ToList();

        var resumenMostrador = new ResumenModalidadVentaDto(
            "MOSTRADOR",
            mostrador.Count,
            mostrador.Sum(x => x.IngresoVenta),
            mostrador.Sum(x => x.CostoTotal),
            mostrador.Sum(x => x.GananciaBruta));

        var resumenPedidos = new ResumenModalidadVentaDto(
            "PEDIDO_ANTICIPO",
            pedidos.Count,
            pedidos.Sum(x => x.IngresoVenta),
            pedidos.Sum(x => x.CostoTotal),
            pedidos.Sum(x => x.GananciaBruta));

        return Result.Ok(new ReporteVentasSeparadoDto(
            sucursalId,
            desde,
            hasta,
            resumenMostrador,
            resumenPedidos,
            resumenMostrador.TotalIngresos + resumenPedidos.TotalIngresos,
            resumenMostrador.GananciaBruta + resumenPedidos.GananciaBruta,
            mostrador,
            pedidos));
    }
}
