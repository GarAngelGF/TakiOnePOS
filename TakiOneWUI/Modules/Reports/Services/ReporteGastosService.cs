using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Reports.Services;

public sealed class ReporteGastosService
{
    private static readonly string[] NaturalezasManuales = new[]
    {
        NaturalezasFlujoConstants.GastoOperativo,
        NaturalezasFlujoConstants.RetiroCaja,
        NaturalezasFlujoConstants.IngresoExtra
    };

    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public ReporteGastosService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public Task<Result<ReporteGastosDto>> GenerarAsync(
        int sucursalId,
        DateTime desdeUtc,
        DateTime hastaUtc,
        CancellationToken cancellationToken = default) =>
        GenerarAuditoriaAsync(sucursalId, desdeUtc, hastaUtc, naturalezaFiltro: null, incluirAutomaticos: false, estadoCorte: "TODOS", cancellationToken);

    public async Task<Result<ReporteGastosDto>> GenerarAuditoriaAsync(
        int sucursalId,
        DateTime desdeUtc,
        DateTime hastaUtc,
        string? naturalezaFiltro = null,
        bool incluirAutomaticos = false,
        string estadoCorte = "TODOS",
        CancellationToken cancellationToken = default)
    {
        if (hastaUtc < desdeUtc)
            return Result.Fail<ReporteGastosDto>(ErrorCodes.ValidationError, "Rango de fechas inválido.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.MovimientosCaja
            .AsNoTracking()
            .Include(m => m.Caja)
            .Include(m => m.NaturalezaCodigoNavigation)
            .Include(m => m.CategoriaMovimiento)
            .Include(m => m.Usuario)
            .Include(m => m.AutorizadoPorUsuario)
            .Where(m => m.Caja.SucursalId == sucursalId
                && m.FechaHoraUtc >= desdeUtc
                && m.FechaHoraUtc <= hastaUtc);

        var natFiltroNorm = naturalezaFiltro?.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(natFiltroNorm) && natFiltroNorm != "TODOS")
        {
            query = query.Where(m => m.NaturalezaCodigo == natFiltroNorm);
        }
        else if (!incluirAutomaticos)
        {
            query = query.Where(m => NaturalezasManuales.Contains(m.NaturalezaCodigo));
        }

        var estadoNorm = estadoCorte?.Trim().ToUpperInvariant() ?? "TODOS";
        if (estadoNorm == "PENDIENTES")
            query = query.Where(m => m.CorteCajaId == null);
        else if (estadoNorm == "CERRADOS")
            query = query.Where(m => m.CorteCajaId != null);

        var rows = await query
            .OrderByDescending(m => m.FechaHoraUtc)
            .Select(m => new LineaReporteGastoDto(
                m.MovimientoCajaId,
                m.FechaHoraUtc,
                m.NaturalezaCodigo,
                m.NaturalezaCodigoNavigation.Nombre,
                m.NaturalezaCodigoNavigation.AfectaUtilidadOperativa,
                m.CategoriaMovimiento != null ? m.CategoriaMovimiento.Nombre : "(Automático / Sin categoría)",
                m.CategoriaMovimiento == null || m.CategoriaMovimiento.Activo,
                m.Concepto,
                Math.Abs(m.MontoNeto),
                m.Usuario.NombreMostrar,
                m.NaturalezaCodigoNavigation.EsAutomatico,
                m.MontoNeto,
                m.SaldoPrevio,
                m.SaldoPosterior,
                m.AutorizadoPorUsuario != null ? m.AutorizadoPorUsuario.NombreMostrar : null,
                m.CorteCajaId,
                m.Caja.NombreCaja))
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
