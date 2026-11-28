using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Reports.Services;

public sealed class ReporteGastosService
{
    private static readonly string[] NaturalezasManuales =
    [
        NaturalezasFlujoConstants.GastoOperativo,
        NaturalezasFlujoConstants.RetiroCaja,
        NaturalezasFlujoConstants.IngresoExtra
    ];

    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public ReporteGastosService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<ReporteGastosDto>> GenerarAsync(
        int sucursalId,
        DateTime desdeUtc,
        DateTime hastaUtc,
        CancellationToken cancellationToken = default)
    {
        if (hastaUtc < desdeUtc)
            return Result.Fail<ReporteGastosDto>(ErrorCodes.ValidationError, "Rango de fechas inválido.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var rows = await db.MovimientosCaja
            .AsNoTracking()
            .Include(m => m.SesionCaja)
                .ThenInclude(s => s.Caja)
            .Include(m => m.NaturalezaCodigoNavigation)
            .Include(m => m.CategoriaMovimiento)
            .Include(m => m.Usuario)
            .Where(m => m.SesionCaja.Caja.SucursalId == sucursalId
                && m.FechaHoraUtc >= desdeUtc
                && m.FechaHoraUtc <= hastaUtc
                && NaturalezasManuales.Contains(m.NaturalezaCodigo))
            .OrderByDescending(m => m.FechaHoraUtc)
            .Select(m => new LineaReporteGastoDto(
                m.MovimientoCajaId,
                m.FechaHoraUtc,
                m.NaturalezaCodigo,
                m.NaturalezaCodigoNavigation.Nombre,
                m.NaturalezaCodigoNavigation.AfectaUtilidadOperativa,
                m.CategoriaMovimiento != null ? m.CategoriaMovimiento.Nombre : "(Sin categoría)",
                m.CategoriaMovimiento == null || m.CategoriaMovimiento.Activo,
                m.Concepto,
                Math.Abs(m.MontoNeto),
                m.Usuario.NombreMostrar))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok(new ReporteGastosDto(
            sucursalId,
            desdeUtc,
            hastaUtc,
            rows.Where(r => r.NaturalezaCodigo == NaturalezasFlujoConstants.GastoOperativo).Sum(r => r.MontoAbsoluto),
            rows.Where(r => r.NaturalezaCodigo == NaturalezasFlujoConstants.RetiroCaja).Sum(r => r.MontoAbsoluto),
            rows.Where(r => r.NaturalezaCodigo == NaturalezasFlujoConstants.IngresoExtra).Sum(r => r.MontoAbsoluto),
            rows));
    }
}
