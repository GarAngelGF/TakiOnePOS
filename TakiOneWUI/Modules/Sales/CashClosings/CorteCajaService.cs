using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.CashClosings;

/// <summary>
/// Servicio de Cierre / Corte de Caja sin sesiones obligatorias:
/// consulta pos.vw_PendienteCorteCaja en tiempo real y ejecuta el cierre en transacción ACID,
/// vinculando todas las operaciones pendientes (CorteCajaId IS NULL) al nuevo corte.
/// </summary>
public sealed class CorteCajaService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public CorteCajaService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public static decimal CalcularDiferenciaCierre(decimal efectivoEsperado, decimal efectivoContado) =>
        Math.Round(efectivoContado - efectivoEsperado, 2, MidpointRounding.AwayFromZero);

    public async Task<Result<PendienteCorteCajaDto>> ObtenerPendienteCorteAsync(
        int cajaId,
        CancellationToken cancellationToken = default)
    {
        if (cajaId <= 0)
            return Result.Fail<PendienteCorteCajaDto>(ErrorCodes.ValidationError, "Estación de caja inválida.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var row = await db.VwPendienteCorteCaja
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.CajaId == cajaId, cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
            return Result.Fail<PendienteCorteCajaDto>(ErrorCodes.NotFound, "Estación de caja no encontrada.");

        return Result.Ok(new PendienteCorteCajaDto(
            row.CajaId,
            row.SucursalId,
            row.NombreCaja,
            row.FechaInicioPeriodoUtc,
            row.TotalVentasEfectivo,
            row.TotalVentasTarjetaMp,
            row.TotalVentasTransf,
            row.TotalIngresosExtra,
            row.TotalGastosOperativos,
            row.TotalRetirosCaja,
            row.TotalDevolucionesEf,
            row.TotalComprasCaja,
            row.EfectivoEsperado,
            row.TotalAperturasCajon,
            row.AperturasManualesSinVenta,
            row.OperacionesPendientes));
    }

    public async Task<Result<CorteCajaDto>> EjecutarCorteCajaAsync(
        EjecutarCorteCajaRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.CajaId <= 0 || request.UsuarioCierreId <= 0)
            return Result.Fail<CorteCajaDto>(ErrorCodes.ValidationError, "Caja y usuario de cierre son obligatorios.");

        if (request.EfectivoContado < 0m)
            return Result.Fail<CorteCajaDto>(ErrorCodes.ValidationError, "El efectivo contado no puede ser negativo.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var caja = await db.Cajas
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CajaId == request.CajaId && c.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (caja is null)
            return Result.Fail<CorteCajaDto>(ErrorCodes.NotFound, "Estación de caja no encontrada o inactiva.");

        var usuario = await db.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UsuarioId == request.UsuarioCierreId && u.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null)
            return Result.Fail<CorteCajaDto>(ErrorCodes.NotFound, "Usuario de cierre no encontrado o inactivo.");

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var pendiente = await db.VwPendienteCorteCaja
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.CajaId == request.CajaId, cancellationToken)
                .ConfigureAwait(false);

            if (pendiente is null)
            {
                await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return Result.Fail<CorteCajaDto>(ErrorCodes.NotFound, "No se pudo calcular el resumen pendiente de corte para la caja.");
            }

            var ahora = DateTime.UtcNow;
            var fechaCierre = ahora < pendiente.FechaInicioPeriodoUtc ? pendiente.FechaInicioPeriodoUtc : ahora;

            var corte = new CortesCaja
            {
                SyncId = Guid.NewGuid(),
                CajaId = request.CajaId,
                UsuarioCierreId = request.UsuarioCierreId,
                FechaInicioPeriodoUtc = pendiente.FechaInicioPeriodoUtc,
                FechaCierreUtc = fechaCierre,
                TotalVentasEfectivo = pendiente.TotalVentasEfectivo,
                TotalVentasTarjetaMp = pendiente.TotalVentasTarjetaMp,
                TotalVentasTransf = pendiente.TotalVentasTransf,
                TotalIngresosExtra = pendiente.TotalIngresosExtra,
                TotalGastosOperativos = pendiente.TotalGastosOperativos,
                TotalRetirosCaja = pendiente.TotalRetirosCaja,
                TotalDevolucionesEf = pendiente.TotalDevolucionesEf,
                EfectivoEsperado = pendiente.EfectivoEsperado,
                EfectivoContado = Math.Round(request.EfectivoContado, 2, MidpointRounding.AwayFromZero),
                ObservacionesCierre = string.IsNullOrWhiteSpace(request.ObservacionesCierre) ? null : request.ObservacionesCierre.Trim()
            };

            db.CortesCaja.Add(corte);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            // Registrar la apertura de cajón correspondiente al corte y ligarla al nuevo CorteCajaId
            AperturaCajonService.AgregarRegistroEnContexto(
                db,
                request.CajaId,
                request.UsuarioCierreId,
                "CORTE_CAJA",
                observacion: $"Corte de caja #{corte.CorteCajaId}",
                corteCajaId: corte.CorteCajaId);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            // Consolidar atómicamente todas las operaciones pendientes de esta caja (CorteCajaId IS NULL)
            await db.Ventas
                .Where(v => v.CajaId == request.CajaId && v.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await db.AbonosPedidoCliente
                .Where(a => a.CajaId == request.CajaId && a.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await db.MovimientosCaja
                .Where(m => m.CajaId == request.CajaId && m.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await db.AperturasCajon
                .Where(a => a.CajaId == request.CajaId && a.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await db.Compras
                .Where(c => c.CajaId == request.CajaId && c.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await db.Devoluciones
                .Where(d => d.CajaId == request.CajaId && d.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            var diferencia = CalcularDiferenciaCierre(corte.EfectivoEsperado, corte.EfectivoContado);
            return Result.Ok(new CorteCajaDto(
                corte.CorteCajaId,
                corte.CajaId,
                caja.SucursalId,
                caja.NombreCaja,
                corte.UsuarioCierreId,
                usuario.NombreMostrar,
                corte.FechaInicioPeriodoUtc,
                corte.FechaCierreUtc,
                corte.TotalVentasEfectivo,
                corte.TotalVentasTarjetaMp,
                corte.TotalVentasTransf,
                corte.TotalIngresosExtra,
                corte.TotalGastosOperativos,
                corte.TotalRetirosCaja,
                corte.TotalDevolucionesEf,
                corte.EfectivoEsperado,
                corte.EfectivoContado,
                diferencia,
                corte.ObservacionesCierre,
                pendiente.TotalAperturasCajon + 1,
                pendiente.AperturasManualesSinVenta));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<CorteCajaDto>(ErrorCodes.UnexpectedError, $"Error al ejecutar el corte de caja: {ex.Message}");
        }
    }

    public async Task<Result<IReadOnlyList<CorteCajaDto>>> ListarHistorialCortesAsync(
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
            .Select(c => new CorteCajaDto(
                c.CorteCajaId,
                c.CajaId,
                c.SucursalId,
                c.NombreCaja,
                c.UsuarioCierreId,
                c.UsuarioCierreNombre,
                c.FechaInicioPeriodoUtc,
                c.FechaCierreUtc,
                c.TotalVentasEfectivo,
                c.TotalVentasTarjetaMp,
                c.TotalVentasTransf,
                c.TotalIngresosExtra,
                c.TotalGastosOperativos,
                c.TotalRetirosCaja,
                c.TotalDevolucionesEf,
                c.EfectivoEsperado,
                c.EfectivoContado,
                c.DiferenciaCierre ?? (c.EfectivoContado - c.EfectivoEsperado),
                c.ObservacionesCierre,
                c.TotalAperturasCajon,
                c.AperturasManualesSinVenta))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<CorteCajaDto>>(rows);
    }
}
