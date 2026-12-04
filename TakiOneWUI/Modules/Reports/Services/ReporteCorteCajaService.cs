using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Reports.Services;

/// <summary>
/// Reportes de cortes de caja cerrados y del corte pendiente en curso por estación,
/// diferenciando contablemente gastos operativos (afectan utilidad) de retiros/sangrías (solo efectivo).
/// </summary>
public sealed class ReporteCorteCajaService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public ReporteCorteCajaService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<ReporteCorteCajaDto>> GenerarPorCorteAsync(
        long corteCajaId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var resumen = await db.VwCortesCajaResumen
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CorteCajaId == corteCajaId, cancellationToken)
            .ConfigureAwait(false);

        if (resumen is null)
            return Result.Fail<ReporteCorteCajaDto>(ErrorCodes.NotFound, "Corte de caja no encontrado.");

        var movs = await db.MovimientosCaja
            .AsNoTracking()
            .Include(m => m.NaturalezaCodigoNavigation)
            .Include(m => m.CategoriaMovimiento)
            .Where(m => m.CorteCajaId == corteCajaId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var totalComprasCaja = movs
            .Where(m => string.Equals(m.NaturalezaCodigo, NaturalezasFlujoConstants.CompraProveedor, StringComparison.OrdinalIgnoreCase))
            .Sum(m => Math.Abs(m.MontoNeto));

        return Result.Ok(new ReporteCorteCajaDto(
            resumen.CorteCajaId,
            resumen.CajaId,
            resumen.NombreCaja,
            resumen.UsuarioCierreNombre,
            resumen.FechaInicioPeriodoUtc,
            resumen.FechaCierreUtc,
            EsPendiente: false,
            resumen.TotalVentasEfectivo,
            resumen.TotalVentasTarjetaMp,
            resumen.TotalVentasTransf,
            resumen.TotalIngresosExtra,
            resumen.TotalGastosOperativos,
            resumen.TotalRetirosCaja,
            resumen.TotalDevolucionesEf,
            totalComprasCaja,
            resumen.EfectivoEsperado,
            resumen.EfectivoContado,
            resumen.DiferenciaCierre ?? (resumen.EfectivoContado - resumen.EfectivoEsperado),
            resumen.ObservacionesCierre,
            resumen.TotalAperturasCajon,
            resumen.AperturasManualesSinVenta,
            ConstruirDesglose(movs),
            resumen.EsCorteAutomatico,
            resumen.ConteoPendiente,
            resumen.UsuarioConteoNombre,
            resumen.FechaConteoRealUtc));
    }

    public async Task<Result<ReporteCorteCajaDto>> GenerarPendienteCajaAsync(
        int cajaId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var pendiente = await db.VwPendienteCorteCaja
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.CajaId == cajaId, cancellationToken)
            .ConfigureAwait(false);

        if (pendiente is null)
            return Result.Fail<ReporteCorteCajaDto>(ErrorCodes.NotFound, "Estación de caja no encontrada.");

        var movs = await db.MovimientosCaja
            .AsNoTracking()
            .Include(m => m.NaturalezaCodigoNavigation)
            .Include(m => m.CategoriaMovimiento)
            .Where(m => m.CajaId == cajaId && m.CorteCajaId == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok(new ReporteCorteCajaDto(
            CorteCajaId: null,
            pendiente.CajaId,
            pendiente.NombreCaja,
            UsuarioCierreNombre: "(Corte pendiente)",
            pendiente.FechaInicioPeriodoUtc,
            FechaCierreUtc: null,
            EsPendiente: true,
            pendiente.TotalVentasEfectivo,
            pendiente.TotalVentasTarjetaMp,
            pendiente.TotalVentasTransf,
            pendiente.TotalIngresosExtra,
            pendiente.TotalGastosOperativos,
            pendiente.TotalRetirosCaja,
            pendiente.TotalDevolucionesEf,
            pendiente.TotalComprasCaja,
            pendiente.EfectivoEsperado,
            EfectivoContado: null,
            Diferencia: null,
            ObservacionesCierre: null,
            pendiente.TotalAperturasCajon,
            pendiente.AperturasManualesSinVenta,
            ConstruirDesglose(movs)));
    }

    public async Task<Result<IReadOnlyList<ResumenCorteHistorialDto>>> ListarCortesAsync(
        int sucursalId,
        DateTime? desdeUtc = null,
        DateTime? hastaUtc = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.VwCortesCajaResumen
            .AsNoTracking()
            .Where(c => c.SucursalId == sucursalId);

        if (desdeUtc.HasValue)
            query = query.Where(c => c.FechaCierreUtc >= desdeUtc.Value);

        if (hastaUtc.HasValue)
            query = query.Where(c => c.FechaCierreUtc <= hastaUtc.Value);

        var rows = await query
            .OrderByDescending(c => c.FechaCierreUtc)
            .Select(c => new ResumenCorteHistorialDto(
                c.CorteCajaId,
                c.CajaId,
                c.NombreCaja,
                c.UsuarioCierreNombre,
                c.FechaInicioPeriodoUtc,
                c.FechaCierreUtc,
                c.TotalVentasEfectivo,
                c.TotalVentasTarjetaMp,
                c.TotalVentasTransf,
                c.TotalGastosOperativos,
                c.TotalRetirosCaja,
                c.EfectivoEsperado,
                c.EfectivoContado,
                c.DiferenciaCierre ?? (c.EfectivoContado - c.EfectivoEsperado),
                c.TotalAperturasCajon,
                c.AperturasManualesSinVenta,
                c.ObservacionesCierre,
                c.EsCorteAutomatico,
                c.ConteoPendiente,
                c.UsuarioConteoNombre,
                c.FechaConteoRealUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<ResumenCorteHistorialDto>>(rows);
    }

    private static List<DesgloseCategoriaCajaDto> ConstruirDesglose(IReadOnlyList<MovimientosCaja> movs)
    {
        return movs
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
    }
}
