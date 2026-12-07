using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.DTOs;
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

        var devoPuras = Math.Max(0m, resumen.TotalDevolucionesEf - totalComprasCaja);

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
            devoPuras,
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

        var devoPuras = Math.Max(0m, pendiente.TotalDevolucionesEf - pendiente.TotalComprasCaja);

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
            devoPuras,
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
                c.FechaConteoRealUtc,
                c.TotalIngresosExtra,
                c.TotalDevolucionesEf))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<ResumenCorteHistorialDto>>(rows);
    }

    public static TotalesConsolidadosCorteDto CalcularTotalesConsolidados(ReporteCorteCajaDto reporte) =>
        CorteCajaService.CalcularTotalesConsolidados(
            reporte.TotalVentasEfectivo,
            reporte.TotalIngresosExtra,
            reporte.TotalVentasTarjetaMp,
            reporte.TotalVentasTransf,
            reporte.TotalRetirosSangrias,
            reporte.TotalGastosOperativos,
            reporte.TotalDevolucionesEfectivo + reporte.TotalComprasCaja,
            reporte.EfectivoEsperado);

    public static ReporteCorteCajaDto ConsolidarCortes(
        IReadOnlyList<ResumenCorteHistorialDto> cortesCerrados,
        PendienteCorteCajaDto? pendienteActual = null,
        string nombreCaja = "Resumen General",
        DateTime? desdeUtcFallback = null,
        DateTime? hastaUtcFallback = null,
        IReadOnlyList<DesgloseCategoriaCajaDto>? desgloseConsolidado = null)
    {
        var incluyePendiente = pendienteActual is not null &&
            (pendienteActual.OperacionesPendientes > 0 ||
             pendienteActual.TotalVentasEfectivo > 0m ||
             pendienteActual.TotalVentasTarjetaMp > 0m ||
             pendienteActual.TotalVentasTransf > 0m ||
             pendienteActual.TotalIngresosExtra > 0m ||
             pendienteActual.TotalGastosOperativos > 0m ||
             pendienteActual.TotalRetirosCaja > 0m ||
             pendienteActual.TotalDevolucionesEf > 0m ||
             pendienteActual.TotalAperturasCajon > 0);

        var totalVentasEf = cortesCerrados.Sum(c => c.TotalVentasEfectivo) + (incluyePendiente ? pendienteActual!.TotalVentasEfectivo : 0m);
        var totalVentasMp = cortesCerrados.Sum(c => c.TotalVentasTarjetaMp) + (incluyePendiente ? pendienteActual!.TotalVentasTarjetaMp : 0m);
        var totalVentasTr = cortesCerrados.Sum(c => c.TotalVentasTransf) + (incluyePendiente ? pendienteActual!.TotalVentasTransf : 0m);
        var totalIngExtra = cortesCerrados.Sum(c => c.TotalIngresosExtra) + (incluyePendiente ? pendienteActual!.TotalIngresosExtra : 0m);
        var totalGastos = cortesCerrados.Sum(c => c.TotalGastosOperativos) + (incluyePendiente ? pendienteActual!.TotalGastosOperativos : 0m);
        var totalRetiros = cortesCerrados.Sum(c => c.TotalRetirosCaja) + (incluyePendiente ? pendienteActual!.TotalRetirosCaja : 0m);
        var totalComprasPend = incluyePendiente ? pendienteActual!.TotalComprasCaja : 0m;
        var totalDevPuras = cortesCerrados.Sum(c => c.TotalDevolucionesEf)
            + (incluyePendiente ? Math.Max(0m, pendienteActual!.TotalDevolucionesEf - totalComprasPend) : 0m);

        var totalEsperado = cortesCerrados.Sum(c => c.EfectivoEsperado) + (incluyePendiente ? pendienteActual!.EfectivoEsperado : 0m);
        decimal? totalContado = cortesCerrados.Count > 0
            ? Math.Round(cortesCerrados.Sum(c => c.EfectivoContado), 2, MidpointRounding.AwayFromZero)
            : null;
        decimal? totalDif = cortesCerrados.Count > 0
            ? Math.Round(cortesCerrados.Sum(c => c.DiferenciaCierre), 2, MidpointRounding.AwayFromZero)
            : null;

        var totalAperturas = cortesCerrados.Sum(c => c.TotalAperturasCajon) + (incluyePendiente ? pendienteActual!.TotalAperturasCajon : 0);
        var totalManuales = cortesCerrados.Sum(c => c.AperturasManualesSinVenta) + (incluyePendiente ? pendienteActual!.AperturasManualesSinVenta : 0);
        var cantidadCortes = cortesCerrados.Count + (incluyePendiente ? 1 : 0);

        var fechasInicio = cortesCerrados.Select(c => c.FechaInicioPeriodoUtc).ToList();
        if (incluyePendiente)
            fechasInicio.Add(pendienteActual!.FechaInicioPeriodoUtc);

        var fechasCierre = cortesCerrados.Select(c => c.FechaCierreUtc).ToList();
        var inicioPeriodo = fechasInicio.Count > 0 ? fechasInicio.Min() : (desdeUtcFallback ?? DateTime.UtcNow);
        DateTime? finPeriodo = incluyePendiente
            ? null
            : (fechasCierre.Count > 0 ? fechasCierre.Max() : hastaUtcFallback);

        var cajaNombre = cortesCerrados.Count > 0 && cortesCerrados.Select(c => c.CajaId).Distinct().Count() == 1 && (!incluyePendiente || pendienteActual!.CajaId == cortesCerrados[0].CajaId)
            ? cortesCerrados[0].NombreCaja
            : (incluyePendiente && cortesCerrados.Count == 0 ? pendienteActual!.NombreCaja : nombreCaja);

        var resumenResponsable = (cortesCerrados.Count, incluyePendiente) switch
        {
            (0, false) => "Sin cortes en el periodo",
            (0, true) => "Periodo pendiente en curso",
            (> 0, true) => $"{cortesCerrados.Count} corte(s) + periodo en curso",
            _ => $"{cortesCerrados.Count} corte(s) consolidado(s)"
        };

        return new ReporteCorteCajaDto(
            CorteCajaId: null,
            CajaId: cortesCerrados.FirstOrDefault()?.CajaId ?? pendienteActual?.CajaId ?? 0,
            NombreCaja: cajaNombre,
            UsuarioCierreNombre: resumenResponsable,
            FechaInicioPeriodoUtc: inicioPeriodo,
            FechaCierreUtc: finPeriodo,
            EsPendiente: cortesCerrados.Count == 0 && incluyePendiente,
            TotalVentasEfectivo: Math.Round(totalVentasEf, 2, MidpointRounding.AwayFromZero),
            TotalVentasTarjetaMp: Math.Round(totalVentasMp, 2, MidpointRounding.AwayFromZero),
            TotalVentasTransf: Math.Round(totalVentasTr, 2, MidpointRounding.AwayFromZero),
            TotalIngresosExtra: Math.Round(totalIngExtra, 2, MidpointRounding.AwayFromZero),
            TotalGastosOperativos: Math.Round(totalGastos, 2, MidpointRounding.AwayFromZero),
            TotalRetirosSangrias: Math.Round(totalRetiros, 2, MidpointRounding.AwayFromZero),
            TotalDevolucionesEfectivo: Math.Round(totalDevPuras, 2, MidpointRounding.AwayFromZero),
            TotalComprasCaja: Math.Round(totalComprasPend, 2, MidpointRounding.AwayFromZero),
            EfectivoEsperado: Math.Round(totalEsperado, 2, MidpointRounding.AwayFromZero),
            EfectivoContado: totalContado,
            Diferencia: totalDif,
            ObservacionesCierre: $"Consolidado de {cantidadCortes} periodo(s) / corte(s).",
            TotalAperturasCajon: totalAperturas,
            AperturasManualesSinVenta: totalManuales,
            DesglosePorCategoria: desgloseConsolidado ?? Array.Empty<DesgloseCategoriaCajaDto>(),
            CantidadCortesConsolidados: cantidadCortes);
    }

    public async Task<Result<ReporteCorteCajaDto>> GenerarResumenAcumuladoAsync(
        int sucursalId,
        DateTime? desdeUtc = null,
        DateTime? hastaUtc = null,
        bool incluirPendienteCajaActual = false,
        int? cajaIdFiltro = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.VwCortesCajaResumen
            .AsNoTracking()
            .Where(c => c.SucursalId == sucursalId);

        if (cajaIdFiltro.HasValue && cajaIdFiltro.Value > 0)
            query = query.Where(c => c.CajaId == cajaIdFiltro.Value);

        if (desdeUtc.HasValue)
            query = query.Where(c => c.FechaCierreUtc >= desdeUtc.Value);

        if (hastaUtc.HasValue)
            query = query.Where(c => c.FechaCierreUtc <= hastaUtc.Value);

        var cortes = await query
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
                c.FechaConteoRealUtc,
                c.TotalIngresosExtra,
                c.TotalDevolucionesEf))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        PendienteCorteCajaDto? pendienteActual = null;
        if (incluirPendienteCajaActual && cajaIdFiltro.HasValue && cajaIdFiltro.Value > 0)
        {
            var pendRow = await db.VwPendienteCorteCaja
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.CajaId == cajaIdFiltro.Value, cancellationToken)
                .ConfigureAwait(false);

            if (pendRow is not null)
            {
                pendienteActual = new PendienteCorteCajaDto(
                    pendRow.CajaId,
                    pendRow.SucursalId,
                    pendRow.NombreCaja,
                    pendRow.FechaInicioPeriodoUtc,
                    pendRow.TotalVentasEfectivo,
                    pendRow.TotalVentasTarjetaMp,
                    pendRow.TotalVentasTransf,
                    pendRow.TotalIngresosExtra,
                    pendRow.TotalGastosOperativos,
                    pendRow.TotalRetirosCaja,
                    pendRow.TotalDevolucionesEf,
                    pendRow.TotalComprasCaja,
                    pendRow.EfectivoEsperado,
                    pendRow.TotalAperturasCajon,
                    pendRow.AperturasManualesSinVenta,
                    pendRow.OperacionesPendientes);
            }
        }

        var corteIds = cortes.Select(c => c.CorteCajaId).ToList();
        var movsQuery = db.MovimientosCaja
            .AsNoTracking()
            .Include(m => m.NaturalezaCodigoNavigation)
            .Include(m => m.CategoriaMovimiento)
            .Where(m =>
                (corteIds.Count > 0 && m.CorteCajaId.HasValue && corteIds.Contains(m.CorteCajaId.Value)) ||
                (incluirPendienteCajaActual && cajaIdFiltro.HasValue && m.CajaId == cajaIdFiltro.Value && m.CorteCajaId == null));

        var movs = (corteIds.Count > 0 || (incluirPendienteCajaActual && cajaIdFiltro.HasValue))
            ? await movsQuery.ToListAsync(cancellationToken).ConfigureAwait(false)
            : new List<MovimientosCaja>();

        var resultado = ConsolidarCortes(
            cortes,
            pendienteActual,
            nombreCaja: "Resumen General",
            desdeUtcFallback: desdeUtc,
            hastaUtcFallback: hastaUtc,
            desgloseConsolidado: ConstruirDesglose(movs));

        return Result.Ok(resultado);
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
