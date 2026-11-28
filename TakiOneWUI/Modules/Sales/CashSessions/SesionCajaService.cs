using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.CashSessions;

/// <summary>
/// Control de turnos y cortes de caja (apertura, cálculo de saldo esperado y cierre con diferencia).
/// </summary>
public sealed class SesionCajaService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly ISessionContext _sessionContext;

    public SesionCajaService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        ISessionContext sessionContext)
    {
        _dbFactory = dbFactory;
        _sessionContext = sessionContext;
    }

    public static decimal CalcularDiferenciaCierre(decimal efectivoEsperado, decimal efectivoContado) =>
        Math.Round(efectivoContado - efectivoEsperado, 2, MidpointRounding.AwayFromZero);

    public async Task<Result<SesionCajaDto?>> ObtenerSesionAbiertaAsync(
        int cajaId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var resumen = await db.VwSesionesCajaResumen
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.CajaId == cajaId && s.Estado == EstadosConstants.SesionCaja.Abierta, cancellationToken)
            .ConfigureAwait(false);

        if (resumen is null)
            return Result.Ok<SesionCajaDto?>(null);

        var saldoActual = await FlujoEfectivoService
            .ObtenerSaldoActualEnContextoAsync(db, resumen.SesionCajaId, resumen.FondoInicial, cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<SesionCajaDto?>(new SesionCajaDto(
            resumen.SesionCajaId,
            resumen.CajaId,
            resumen.SucursalId,
            resumen.NombreCaja,
            resumen.UsuarioAperturaId,
            resumen.UsuarioCierreId,
            resumen.FechaAperturaUtc,
            resumen.FechaCierreUtc,
            resumen.FondoInicial,
            saldoActual,
            resumen.EfectivoEsperadoCierre,
            resumen.EfectivoContadoCierre,
            resumen.DiferenciaCierre,
            resumen.Estado,
            null,
            resumen.TotalAperturasCajon,
            resumen.AperturasManualesSinVenta));
    }

    public async Task<Result<SesionCajaDto>> AbrirSesionAsync(
        AbrirSesionCajaRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.FondoInicial < 0m)
            return Result.Fail<SesionCajaDto>(ErrorCodes.ValidationError, "El fondo inicial de caja no puede ser negativo.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var caja = await db.Cajas
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CajaId == request.CajaId && c.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (caja is null)
            return Result.Fail<SesionCajaDto>(ErrorCodes.NotFound, "Caja no encontrada o inactiva.");

        var yaAbierta = await db.SesionesCaja
            .AnyAsync(s => s.CajaId == request.CajaId && s.Estado == EstadosConstants.SesionCaja.Abierta, cancellationToken)
            .ConfigureAwait(false);

        if (yaAbierta)
            return Result.Fail<SesionCajaDto>(ErrorCodes.CashSessionAlreadyOpen, "Esta caja ya tiene un turno abierto. Cierra el turno actual antes de abrir uno nuevo.");

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var ahora = DateTime.UtcNow;
            var sesion = new SesionesCaja
            {
                SyncId = Guid.NewGuid(),
                CajaId = request.CajaId,
                UsuarioAperturaId = request.UsuarioAperturaId,
                FechaAperturaUtc = ahora,
                FondoInicial = request.FondoInicial,
                Estado = EstadosConstants.SesionCaja.Abierta
            };
            db.SesionesCaja.Add(sesion);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            // Solo insertar en MovimientosCaja si FondoInicial > 0 (CK_MovCaja_MontoNoCero prohíbe MontoNeto = 0)
            if (request.FondoInicial > 0m)
            {
                db.MovimientosCaja.Add(new MovimientosCaja
                {
                    SyncId = Guid.NewGuid(),
                    SesionCajaId = sesion.SesionCajaId,
                    UsuarioId = request.UsuarioAperturaId,
                    NaturalezaCodigo = NaturalezasFlujoConstants.Apertura,
                    Concepto = "Fondo inicial de apertura de turno",
                    SaldoPrevio = 0m,
                    MontoNeto = request.FondoInicial,
                    SaldoPosterior = request.FondoInicial,
                    ReferenciaTipo = "MANUAL",
                    FechaHoraUtc = ahora
                });
            }

            AperturaCajonService.AgregarRegistroEnContexto(
                db,
                sesion.SesionCajaId,
                request.UsuarioAperturaId,
                "APERTURA_TURNO",
                observacion: "Apertura inicial de turno de caja");

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            _sessionContext.SetSesionCaja(sesion.SesionCajaId);

            return Result.Ok(new SesionCajaDto(
                sesion.SesionCajaId,
                sesion.CajaId,
                caja.SucursalId,
                caja.NombreCaja,
                sesion.UsuarioAperturaId,
                null,
                sesion.FechaAperturaUtc,
                null,
                sesion.FondoInicial,
                sesion.FondoInicial,
                null,
                null,
                null,
                sesion.Estado,
                null,
                1,
                0));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<SesionCajaDto>(ErrorCodes.UnexpectedError, $"Error al abrir sesión de caja: {ex.Message}");
        }
    }

    public async Task<Result<SesionCajaDto>> CerrarSesionAsync(
        CerrarSesionCajaRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.EfectivoContadoCierre < 0m)
            return Result.Fail<SesionCajaDto>(ErrorCodes.ValidationError, "El efectivo contado al cierre no puede ser negativo.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var sesion = await db.SesionesCaja
            .Include(s => s.Caja)
            .FirstOrDefaultAsync(s => s.SesionCajaId == request.SesionCajaId, cancellationToken)
            .ConfigureAwait(false);

        if (sesion is null)
            return Result.Fail<SesionCajaDto>(ErrorCodes.NotFound, "Sesión de caja no encontrada.");

        if (!string.Equals(sesion.Estado, EstadosConstants.SesionCaja.Abierta, StringComparison.OrdinalIgnoreCase))
            return Result.Fail<SesionCajaDto>(ErrorCodes.CashSessionClosed, "La sesión de caja ya se encuentra cerrada.");

        var efectivoEsperado = await FlujoEfectivoService
            .ObtenerSaldoActualEnContextoAsync(db, sesion.SesionCajaId, sesion.FondoInicial, cancellationToken)
            .ConfigureAwait(false);

        var ahora = DateTime.UtcNow;
        sesion.UsuarioCierreId = request.UsuarioCierreId;
        sesion.FechaCierreUtc = ahora < sesion.FechaAperturaUtc ? sesion.FechaAperturaUtc : ahora;
        sesion.EfectivoEsperadoCierre = efectivoEsperado;
        sesion.EfectivoContadoCierre = request.EfectivoContadoCierre;
        sesion.Estado = EstadosConstants.SesionCaja.Cerrada;
        sesion.ObservacionesCierre = string.IsNullOrWhiteSpace(request.ObservacionesCierre) ? null : request.ObservacionesCierre.Trim();

        AperturaCajonService.AgregarRegistroEnContexto(
            db,
            sesion.SesionCajaId,
            request.UsuarioCierreId,
            "CORTE_CAJA",
            observacion: "Cierre y conteo de efectivo de turno");

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (_sessionContext.SesionCajaId == sesion.SesionCajaId)
            _sessionContext.SetSesionCaja(null);

        var totalAperturas = await db.AperturasCajon.CountAsync(a => a.SesionCajaId == sesion.SesionCajaId, cancellationToken).ConfigureAwait(false);
        var manuales = await db.AperturasCajon.CountAsync(a => a.SesionCajaId == sesion.SesionCajaId && a.MotivoApertura == "MANUAL_SIN_VENTA", cancellationToken).ConfigureAwait(false);

        return Result.Ok(new SesionCajaDto(
            sesion.SesionCajaId,
            sesion.CajaId,
            sesion.Caja.SucursalId,
            sesion.Caja.NombreCaja,
            sesion.UsuarioAperturaId,
            sesion.UsuarioCierreId,
            sesion.FechaAperturaUtc,
            sesion.FechaCierreUtc,
            sesion.FondoInicial,
            efectivoEsperado,
            efectivoEsperado,
            request.EfectivoContadoCierre,
            CalcularDiferenciaCierre(efectivoEsperado, request.EfectivoContadoCierre),
            sesion.Estado,
            sesion.ObservacionesCierre,
            totalAperturas,
            manuales));
    }
}
