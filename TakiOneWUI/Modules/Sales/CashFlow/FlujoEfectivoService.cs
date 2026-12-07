using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Auth.Security;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Events;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.CashFlow;

/// <summary>
/// Libro contable inmutable (Ledger) de flujo de efectivo por estación de caja y periodo pendiente de corte.
/// Respeta las banderas RequiereConcepto y RequiereAutorizacionAdmin de cada categoría táctil.
/// </summary>
public sealed class FlujoEfectivoService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly AdminPinVerifier _adminPinVerifier;
    private readonly IEventBus _eventBus;
    private readonly IPrinterService? _printerService;

    public FlujoEfectivoService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        AdminPinVerifier adminPinVerifier,
        IEventBus eventBus,
        IPrinterService? printerService = null)
    {
        _dbFactory = dbFactory;
        _adminPinVerifier = adminPinVerifier;
        _eventBus = eventBus;
        _printerService = printerService;
    }

    public static (string MotivoApertura, string Observacion) ConstruirAuditoriaAperturaCajon(
        string naturalezaCodigo,
        string categoriaNombre,
        string? conceptoCapturado)
    {
        var nat = naturalezaCodigo?.Trim().ToUpperInvariant() ?? string.Empty;
        var (motivoApertura, etiqueta) = nat switch
        {
            NaturalezasFlujoConstants.GastoOperativo => ("GASTO_OPERATIVO", "Gasto"),
            NaturalezasFlujoConstants.RetiroCaja => ("RETIRO_CAJA", "Retiro"),
            _ => ("INGRESO_EXTRA", "Ingreso")
        };

        var catClean = string.IsNullOrWhiteSpace(categoriaNombre) ? "General" : categoriaNombre.Trim();
        var conceptoClean = conceptoCapturado?.Trim() ?? string.Empty;
        var detalle = (string.IsNullOrWhiteSpace(conceptoClean) || string.Equals(conceptoClean, catClean, StringComparison.OrdinalIgnoreCase))
            ? catClean
            : $"{catClean} - {conceptoClean}";

        var obs = $"Flujo de efectivo - {etiqueta}: {detalle}";
        if (obs.Length > 200)
            obs = obs[..200];

        return (motivoApertura, obs);
    }

    public static async Task<(bool CajonAbierto, string? AvisoCajon)> IntentarAbrirCajonFisicoAsync(
        IPrinterService? printerService,
        PrinterSettings settings,
        bool abrirCajonSolicitado,
        CancellationToken cancellationToken = default)
    {
        if (!abrirCajonSolicitado)
            return (false, null);

        if (printerService is null)
            return (false, "El movimiento se guardó, pero no hay servicio de impresora disponible para abrir el cajón.");

        try
        {
            var res = await printerService.AbrirCajonAsync(settings, cancellationToken).ConfigureAwait(false);
            if (res.IsSuccess)
                return (true, null);

            return (false, $"Movimiento guardado. Aviso de cajón: {res.ErrorMessage}");
        }
        catch (Exception ex)
        {
            return (false, $"Movimiento guardado. No se pudo abrir el cajón físico: {ex.Message}");
        }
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

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var caja = await db.Cajas
            .Include(c => c.Sucursal)
            .FirstOrDefaultAsync(c => c.CajaId == request.CajaId && c.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (caja is null)
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.NotFound, "Estación de caja no encontrada o inactiva.");

        var naturalezaCodigo = request.NaturalezaCodigo?.Trim().ToUpperInvariant() ?? string.Empty;
        var categoria = await db.CategoriasMovimientoCaja
            .Include(c => c.NaturalezaCodigoNavigation)
            .FirstOrDefaultAsync(c => c.CategoriaMovimientoId == request.CategoriaMovimientoId && c.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (categoria is null)
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.NotFound, "Categoría de movimiento no encontrada o inactiva.");

        if (!string.Equals(categoria.NaturalezaCodigo, naturalezaCodigo, StringComparison.OrdinalIgnoreCase))
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.ValidationError, "La categoría seleccionada no corresponde a la naturaleza contable indicada.");

        var conceptoTrim = request.Concepto?.Trim() ?? string.Empty;
        if (categoria.RequiereConcepto && conceptoTrim.Length < 3)
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.ValidationError, $"La categoría '{categoria.Nombre}' exige capturar un concepto explicativo (mín. 3 caracteres).");

        var conceptoFinal = conceptoTrim.Length >= 3 ? conceptoTrim : categoria.Nombre;

        int? autorizadoPor = null;
        if (categoria.RequiereAutorizacionAdmin)
        {
            var auth = await _adminPinVerifier
                .VerificarAutorizacionAdminAsync(caja.Sucursal.NegocioId, request.PinAutorizacionAdmin, cancellationToken)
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
                caja.CajaId,
                request.UsuarioId,
                naturalezaCodigo,
                request.MontoAbsoluto,
                conceptoFinal,
                categoriaMovimientoId: categoria.CategoriaMovimientoId,
                autorizadoPorUsuarioId: autorizadoPor,
                referenciaTipo: "MANUAL",
                referenciaId: null,
                cancellationToken).ConfigureAwait(false);

            if (asiento.IsFailure)
            {
                await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return Result.Fail<MovimientoCajaDto>(asiento.ErrorCode!, asiento.ErrorMessage!);
            }

            if (request.AbrirCajon)
            {
                var (motivoApertura, observacionApertura) = ConstruirAuditoriaAperturaCajon(
                    naturalezaCodigo,
                    categoria.Nombre,
                    conceptoTrim);

                AperturaCajonService.AgregarRegistroEnContexto(
                    db,
                    caja.CajaId,
                    request.UsuarioId,
                    motivoApertura,
                    "MOVIMIENTO_CAJA",
                    asiento.Value!.MovimientoCajaId,
                    observacionApertura);
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            var printerSettings = new PrinterSettings(
                caja.ImpresoraModo,
                caja.ImpresoraNombre,
                caja.ImpresoraPuertoOIp,
                caja.AnchoPapelMm,
                caja.ComandoAbrirCajonHex);

            var (cajonAbierto, avisoCajon) = await IntentarAbrirCajonFisicoAsync(
                _printerService,
                printerSettings,
                request.AbrirCajon,
                cancellationToken).ConfigureAwait(false);

            var mov = asiento.Value!;
            await _eventBus.PublishAsync(
                new MovimientoCajaRegistradoEvent(
                    mov.MovimientoCajaId,
                    mov.CajaId,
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
                mov.CajaId,
                mov.CorteCajaId,
                mov.UsuarioId,
                usuarioNombre,
                mov.AutorizadoPorUsuarioId,
                mov.NaturalezaCodigo,
                categoria.NaturalezaCodigoNavigation.Nombre,
                categoria.NaturalezaCodigoNavigation.AfectaUtilidadOperativa,
                mov.CategoriaMovimientoId,
                categoria.Nombre,
                mov.Concepto,
                mov.SaldoPrevio,
                mov.MontoNeto,
                mov.SaldoPosterior,
                mov.ReferenciaTipo,
                mov.ReferenciaId,
                mov.FechaHoraUtc,
                CajonAbierto: cajonAbierto,
                AvisoCajon: avisoCajon));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.UnexpectedError, $"Error al registrar movimiento de caja: {ex.Message}");
        }
    }

    public async Task<Result<IReadOnlyList<MovimientoCajaDto>>> ListarPendientesPorCajaAsync(
        int cajaId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var rows = await db.MovimientosCaja
            .AsNoTracking()
            .Include(m => m.Usuario)
            .Include(m => m.NaturalezaCodigoNavigation)
            .Include(m => m.CategoriaMovimiento)
            .Where(m => m.CajaId == cajaId && m.CorteCajaId == null)
            .OrderByDescending(m => m.FechaHoraUtc)
            .Select(m => new MovimientoCajaDto(
                m.MovimientoCajaId,
                m.CajaId,
                m.CorteCajaId,
                m.UsuarioId,
                m.Usuario.NombreMostrar,
                m.AutorizadoPorUsuarioId,
                m.NaturalezaCodigo,
                m.NaturalezaCodigoNavigation.Nombre,
                m.NaturalezaCodigoNavigation.AfectaUtilidadOperativa,
                m.CategoriaMovimientoId,
                m.CategoriaMovimiento != null ? m.CategoriaMovimiento.Nombre : null,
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
        int cajaId,
        CancellationToken cancellationToken = default)
    {
        var ultimoSaldo = await db.MovimientosCaja
            .AsNoTracking()
            .Where(m => m.CajaId == cajaId && m.CorteCajaId == null)
            .OrderByDescending(m => m.MovimientoCajaId)
            .Select(m => (decimal?)m.SaldoPosterior)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return ultimoSaldo ?? 0m;
    }

    /// <summary>
    /// Inserta un asiento en [pos].[MovimientosCaja] dentro de una transacción abierta (ventas, abonos, compras, devoluciones, etc.).
    /// </summary>
    public static async Task<Result<MovimientosCaja>> RegistrarAsientoEnContextoAsync(
        TakiOneDbContext db,
        int cajaId,
        int usuarioId,
        string naturalezaCodigo,
        decimal montoAbsoluto,
        string concepto,
        int? categoriaMovimientoId = null,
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

        var saldoPrevio = await ObtenerSaldoActualEnContextoAsync(db, cajaId, cancellationToken)
            .ConfigureAwait(false);

        var calc = CalcularAsientoContable(saldoPrevio, montoAbsoluto, naturaleza.Signo);
        if (calc.IsFailure)
            return Result.Fail<MovimientosCaja>(calc.ErrorCode!, calc.ErrorMessage!);

        var entity = new MovimientosCaja
        {
            SyncId = Guid.NewGuid(),
            CajaId = cajaId,
            CorteCajaId = null,
            UsuarioId = usuarioId,
            AutorizadoPorUsuarioId = autorizadoPorUsuarioId,
            NaturalezaCodigo = naturalezaCodigo,
            CategoriaMovimientoId = categoriaMovimientoId,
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
