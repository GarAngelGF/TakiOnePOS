using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Reports.Services;

/// <summary>
/// Reporte de cortes de caja diferenciando contablemente gastos operativos (afectan utilidad)
/// de retiros/sangrías (solo afectan efectivo en caja), conservando categorías desactivadas.
/// </summary>
public sealed class ReporteCorteCajaService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public ReporteCorteCajaService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<ReporteCorteCajaDto>> GenerarPorSesionAsync(
        long sesionCajaId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var resumen = await db.VwSesionesCajaResumen
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SesionCajaId == sesionCajaId, cancellationToken)
            .ConfigureAwait(false);

        if (resumen is null)
            return Result.Fail<ReporteCorteCajaDto>(ErrorCodes.NotFound, "Sesión de caja no encontrada.");

        var movs = await db.MovimientosCaja
            .AsNoTracking()
            .Include(m => m.NaturalezaCodigoNavigation)
            .Include(m => m.CategoriaMovimiento)
            .Where(m => m.SesionCajaId == sesionCajaId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        decimal SumAbs(params string[] naturalezas) => movs
            .Where(m => naturalezas.Contains(m.NaturalezaCodigo, StringComparer.OrdinalIgnoreCase))
            .Sum(m => Math.Abs(m.MontoNeto));

        var desglose = movs
            .Where(m => m.CategoriaMovimiento != null)
            .GroupBy(m => new
            {
                m.NaturalezaCodigo,
                NatNombre = m.NaturalezaCodigoNavigation.Nombre,
                m.NaturalezaCodigoNavigation.AfectaUtilidadOperativa,
                CatNombre = m.CategoriaMovimiento!.Nombre,
                CatActiva = m.CategoriaMovimiento.Activo
            })
            .Select(g => new DesgloseCategoriaCajaDto(
                g.Key.NaturalezaCodigo,
                g.Key.NatNombre,
                g.Key.AfectaUtilidadOperativa,
                g.Key.CatNombre,
                g.Key.CatActiva,
                g.Count(),
                g.Sum(x => Math.Abs(x.MontoNeto))))
            .OrderBy(d => d.NaturalezaCodigo)
            .ThenByDescending(d => d.MontoTotalAbsoluto)
            .ToList();

        var saldoEsperado = resumen.EfectivoEsperadoCierre
            ?? movs.OrderByDescending(m => m.MovimientoCajaId).Select(m => (decimal?)m.SaldoPosterior).FirstOrDefault()
            ?? resumen.FondoInicial;

        return Result.Ok(new ReporteCorteCajaDto(
            resumen.SesionCajaId,
            resumen.NombreCaja,
            resumen.FechaAperturaUtc,
            resumen.FechaCierreUtc,
            resumen.Estado,
            resumen.FondoInicial,
            SumAbs(NaturalezasFlujoConstants.VentaEfectivo),
            SumAbs(NaturalezasFlujoConstants.AnticipoPedido, NaturalezasFlujoConstants.LiquidacionPedido),
            SumAbs(NaturalezasFlujoConstants.IngresoExtra),
            SumAbs(NaturalezasFlujoConstants.GastoOperativo),
            SumAbs(NaturalezasFlujoConstants.RetiroCaja),
            SumAbs(NaturalezasFlujoConstants.DevolucionEfectivo),
            SumAbs(NaturalezasFlujoConstants.CompraProveedor),
            saldoEsperado,
            resumen.EfectivoContadoCierre,
            resumen.DiferenciaCierre,
            resumen.TotalAperturasCajon,
            resumen.AperturasManualesSinVenta,
            desglose));
    }
}
