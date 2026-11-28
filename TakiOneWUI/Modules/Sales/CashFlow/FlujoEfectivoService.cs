using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Auth.Security;
using TakiOneWUI.Modules.Sales.CashSessions;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Events;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.CashFlow;

/// <summary>
/// Libro contable inmutable (Ledger) de flujo de efectivo con validación estricta de signo,
/// saldos previos/posteriores, permisos de administrador y avance de gastos recurrentes.
/// </summary>
public sealed class FlujoEfectivoService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly AdminPinVerifier _adminPinVerifier;
    private readonly IEventBus _eventBus;

    public FlujoEfectivoService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        AdminPinVerifier adminPinVerifier,
        IEventBus eventBus)
    {
        _dbFactory = dbFactory;
        _adminPinVerifier = adminPinVerifier;
        _eventBus = eventBus;
    }

    public static Result<(decimal MontoNeto, decimal SaldoPosterior)> CalcularAsientoContable(
        decimal saldoPrevio,
        decimal montoAbsoluto,
        short signoNaturaleza)
    {
        if (saldoPrevio < 0m)
            return Result.Fail<(decimal, decimal)>(ErrorCodes.ValidationError, "El saldo previo de caja no puede ser negativo.");

        if (montoAbsoluto <= 0m)
            return Result.Fail<(decimal, decimal)>(ErrorCodes.ValidationError, "El monto del movimiento debe ser mayor a cero.");

        if (signoNaturaleza is not (1 or -1))
            return Result.Fail<(decimal, decimal)>(ErrorCodes.ValidationError, "Signo de naturaleza contable inválido.");

        var montoNeto = Math.Round(montoAbsoluto * signoNaturaleza, 2, MidpointRounding.AwayFromZero);
        var saldoPosterior = Math.Round(saldoPrevio + montoNeto, 2, MidpointRounding.AwayFromZero);

        if (saldoPosterior < 0m)
        {
            return Result.Fail<(decimal, decimal)>(
                ErrorCodes.InsufficientCash,
                $"Efectivo insuficiente en caja (disponible: {saldoPrevio:C2}, requerido: {montoAbsoluto:C2}).");
        }

        return Result.Ok((montoNeto, saldoPosterior));
    }

    public async Task<Result<MovimientoCajaDto>> RegistrarMovimientoManualAsync(
        RegistrarMovimientoCajaManualRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.MontoAbsoluto <= 0m)
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.ValidationError, "El monto debe ser mayor a cero.");

        if (string.IsNullOrWhiteSpace(request.Concepto) || request.Concepto.Trim().Length < 3)
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.ValidationError, "El concepto debe tener al menos 3 caracteres.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var sesion = await db.SesionesCaja
            .Include(s => s.Caja)
                .ThenInclude(c => c.Sucursal)
            .FirstOrDefaultAsync(s => s.SesionCajaId == request.SesionCajaId, cancellationToken)
            .ConfigureAwait(false);

        if (sesion is null)
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.NotFound, "Sesión de caja no encontrada.");

        if (!string.Equals(sesion.Estado, EstadosConstants.SesionCaja.Abierta, StringComparison.OrdinalIgnoreCase))
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.CashSessionClosed, "No se pueden registrar movimientos en una sesión de caja cerrada.");

        var naturalezaCodigo = request.NaturalezaCodigo?.Trim().ToUpperInvariant() ?? string.Empty;
        var categoria = await db.CategoriasMovimientoCaja
            .Include(c => c.NaturalezaCodigoNavigation)
            .FirstOrDefaultAsync(c => c.CategoriaMovimientoId == request.CategoriaMovimientoId && c.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (categoria is null)
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.NotFound, "Categoría de movimiento no encontrada o inactiva.");

        if (!string.Equals(categoria.NaturalezaCodigo, naturalezaCodigo, StringComparison.OrdinalIgnoreCase))
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.ValidationError, "La categoría seleccionada no corresponde a la naturaleza contable indicada.");

        int? autorizadoPor = null;
        if (categoria.RequiereAutorizacionAdmin)
        {
            var auth = await _adminPinVerifier
                .VerificarAutorizacionAdminAsync(sesion.Caja.Sucursal.NegocioId, request.PinAutorizacionAdmin, cancellationToken)
                .ConfigureAwait(false);

            if (auth.IsFailure)
                return Result.Fail<MovimientoCajaDto>(auth.ErrorCode!, auth.ErrorMessage!);

            autorizadoPor = auth.Value;
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var asiento = await RegistrarAsientoEnContextoAsync(
                db,
                sesion,
                request.UsuarioId,
                naturalezaCodigo,
                request.MontoAbsoluto,
                request.Concepto.Trim(),
                categoriaMovimientoId: categoria.CategoriaMovimientoId,
                gastoRecurrenteId: request.GastoRecurrenteId,
                autorizadoPorUsuarioId: autorizadoPor,
                referenciaTipo: request.GastoRecurrenteId.HasValue ? "GASTO_RECURRENTE" : "MANUAL",
                referenciaId: request.GastoRecurrenteId,
                cancellationToken).ConfigureAwait(false);

            if (asiento.IsFailure)
            {
                await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return Result.Fail<MovimientoCajaDto>(asiento.ErrorCode!, asiento.ErrorMessage!);
            }

            if (request.GastoRecurrenteId.HasValue)
            {
                var gastoRec = await db.GastosRecurrentes
                    .FirstOrDefaultAsync(g => g.GastoRecurrenteId == request.GastoRecurrenteId.Value, cancellationToken)
                    .ConfigureAwait(false);

                if (gastoRec is not null)
                {
                    gastoRec.ProximaFechaPago = GastosRecurrentesService.CalcularSiguienteFechaPago(
                        gastoRec.ProximaFechaPago,
                        gastoRec.Frecuencia,
                        gastoRec.DiaVencimiento);
                }
            }

            if (request.AbrirCajon)
            {
                var motivoApertura = naturalezaCodigo switch
                {
                    NaturalezasFlujoConstants.GastoOperativo => "GASTO_OPERATIVO",
                    NaturalezasFlujoConstants.RetiroCaja => "RETIRO_CAJA",
                    _ => "INGRESO_EXTRA"
                };

                AperturaCajonService.AgregarRegistroEnContexto(
                    db,
                    sesion.SesionCajaId,
                    request.UsuarioId,
                    motivoApertura,
                    "MOVIMIENTO_CAJA",
                    asiento.Value!.MovimientoCajaId,
                    request.Concepto.Trim());
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            var mov = asiento.Value!;
            await _eventBus.PublishAsync(
                new MovimientoCajaRegistradoEvent(
                    mov.MovimientoCajaId,
                    mov.SesionCajaId,
                    mov.NaturalezaCodigo,
                    mov.MontoNeto,
                    mov.SaldoPosterior,
                    mov.FechaHoraUtc),
                cancellationToken).ConfigureAwait(false);

            var usuarioNombre = await db.Usuarios
                .AsNoTracking()
                .Where(u => u.UsuarioId == request.UsuarioId)
                .Select(u => u.NombreMostrar)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false) ?? string.Empty;

            return Result.Ok(new MovimientoCajaDto(
                mov.MovimientoCajaId,
                mov.SesionCajaId,
                mov.UsuarioId,
                usuarioNombre,
                mov.AutorizadoPorUsuarioId,
                mov.NaturalezaCodigo,
                categoria.NaturalezaCodigoNavigation.Nombre,
                categoria.NaturalezaCodigoNavigation.AfectaUtilidadOperativa,
                mov.CategoriaMovimientoId,
                categoria.Nombre,
                mov.GastoRecurrenteId,
                mov.Concepto,
                mov.SaldoPrevio,
                mov.MontoNeto,
                mov.SaldoPosterior,
                mov.ReferenciaTipo,
                mov.ReferenciaId,
                mov.FechaHoraUtc));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.UnexpectedError, $"Error al registrar movimiento de caja: {ex.Message}");
        }
    }

    public async Task<Result<IReadOnlyList<MovimientoCajaDto>>> ListarPorSesionAsync(
        long sesionCajaId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var rows = await db.MovimientosCaja
            .AsNoTracking()
            .Include(m => m.Usuario)
            .Include(m => m.NaturalezaCodigoNavigation)
            .Include(m => m.CategoriaMovimiento)
            .Where(m => m.SesionCajaId == sesionCajaId)
            .OrderByDescending(m => m.FechaHoraUtc)
            .Select(m => new MovimientoCajaDto(
                m.MovimientoCajaId,
                m.SesionCajaId,
                m.UsuarioId,
                m.Usuario.NombreMostrar,
                m.AutorizadoPorUsuarioId,
                m.NaturalezaCodigo,
                m.NaturalezaCodigoNavigation.Nombre,
                m.NaturalezaCodigoNavigation.AfectaUtilidadOperativa,
                m.CategoriaMovimientoId,
                m.CategoriaMovimiento != null ? m.CategoriaMovimiento.Nombre : null,
                m.GastoRecurrenteId,
                m.Concepto,
                m.SaldoPrevio,
                m.MontoNeto,
                m.SaldoPosterior,
                m.ReferenciaTipo,
                m.ReferenciaId,
                m.FechaHoraUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<MovimientoCajaDto>>(rows);
    }

    public static async Task<decimal> ObtenerSaldoActualEnContextoAsync(
        TakiOneDbContext db,
        long sesionCajaId,
        decimal fondoInicial,
        CancellationToken cancellationToken = default)
    {
        var ultimoSaldo = await db.MovimientosCaja
            .AsNoTracking()
            .Where(m => m.SesionCajaId == sesionCajaId)
            .OrderByDescending(m => m.MovimientoCajaId)
            .Select(m => (decimal?)m.SaldoPosterior)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return ultimoSaldo ?? fondoInicial;
    }

    /// <summary>
    /// Inserta un asiento en [pos].[MovimientosCaja] dentro de una transacción abierta (ventas, abonos, compras, devoluciones, etc.).
    /// </summary>
    public static async Task<Result<MovimientosCaja>> RegistrarAsientoEnContextoAsync(
        TakiOneDbContext db,
        SesionesCaja sesion,
        int usuarioId,
        string naturalezaCodigo,
        decimal montoAbsoluto,
        string concepto,
        int? categoriaMovimientoId = null,
        int? gastoRecurrenteId = null,
        int? autorizadoPorUsuarioId = null,
        string? referenciaTipo = null,
        long? referenciaId = null,
        CancellationToken cancellationToken = default)
    {
        var naturaleza = await db.NaturalezasMovimientoCaja
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.NaturalezaCodigo == naturalezaCodigo, cancellationToken)
            .ConfigureAwait(false);

        if (naturaleza is null)
            return Result.Fail<MovimientosCaja>(ErrorCodes.NotFound, $"Naturaleza contable '{naturalezaCodigo}' no encontrada.");

        var saldoPrevio = await ObtenerSaldoActualEnContextoAsync(db, sesion.SesionCajaId, sesion.FondoInicial, cancellationToken)
            .ConfigureAwait(false);

        var calc = CalcularAsientoContable(saldoPrevio, montoAbsoluto, naturaleza.Signo);
        if (calc.IsFailure)
            return Result.Fail<MovimientosCaja>(calc.ErrorCode!, calc.ErrorMessage!);

        var entity = new MovimientosCaja
        {
            SyncId = Guid.NewGuid(),
            SesionCajaId = sesion.SesionCajaId,
            UsuarioId = usuarioId,
            AutorizadoPorUsuarioId = autorizadoPorUsuarioId,
            NaturalezaCodigo = naturalezaCodigo,
            CategoriaMovimientoId = categoriaMovimientoId,
            GastoRecurrenteId = gastoRecurrenteId,
            Concepto = concepto.Length < 3 ? $"{concepto} (POS)" : concepto,
            SaldoPrevio = saldoPrevio,
            MontoNeto = calc.Value.MontoNeto,
            SaldoPosterior = calc.Value.SaldoPosterior,
            ReferenciaTipo = referenciaTipo,
            ReferenciaId = referenciaId,
            FechaHoraUtc = DateTime.UtcNow
        };

        db.MovimientosCaja.Add(entity);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok(entity);
    }
}
