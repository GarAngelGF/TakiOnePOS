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

    private static readonly string[] PalabrasClaveNoEfectivo =
    {
        "TARJETA",
        "TRANSFERENCIA",
        "SPEI",
        "MERCADO PAGO",
        "MP POINT",
        "CHEQUE",
        "CREDITO",
        "CRÉDITO",
        "TERMINAL"
    };

    private static readonly HashSet<string> NaturalezasManualesEfectivo = new(StringComparer.OrdinalIgnoreCase)
    {
        NaturalezasFlujoConstants.GastoOperativo,
        NaturalezasFlujoConstants.RetiroCaja,
        NaturalezasFlujoConstants.IngresoExtra
    };

    public static bool EsTerminoNoEfectivoOIngresoAjeno(string? texto, string? naturalezaCodigo = null)
    {
        var t = texto?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(t))
            return false;

        if (string.Equals(naturalezaCodigo?.Trim(), NaturalezasFlujoConstants.IngresoExtra, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(t, "Ingreso Extraordinario", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return PalabrasClaveNoEfectivo.Any(k => t.Contains(k, StringComparison.OrdinalIgnoreCase));
    }

    public static Result ValidarMovimientoSoloEfectivo(
        string? metodoPagoCodigo,
        string? naturalezaCodigo,
        string? categoriaNombre,
        string? concepto)
    {
        var metodo = string.IsNullOrWhiteSpace(metodoPagoCodigo)
            ? MetodosPagoConstants.Efectivo
            : metodoPagoCodigo.Trim().ToUpperInvariant();

        if (!string.Equals(metodo, MetodosPagoConstants.Efectivo, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Fail(
                ErrorCodes.ValidationError,
                "Flujo de Efectivo solo permite operaciones con dinero físico en efectivo de caja (no tarjeta ni transferencia).");
        }

        var nat = naturalezaCodigo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!NaturalezasManualesEfectivo.Contains(nat))
        {
            return Result.Fail(
                ErrorCodes.ValidationError,
                "Naturaleza inválida para movimientos de efectivo físico de caja.");
        }

        if (EsTerminoNoEfectivoOIngresoAjeno(categoriaNombre, nat) ||
            EsTerminoNoEfectivoOIngresoAjeno(concepto, null))
        {
            return Result.Fail(
                ErrorCodes.ValidationError,
                "Este módulo controla únicamente efectivo físico dentro de la caja; no admite tarjeta, transferencia ni ingresos ajenos al cajón.");
        }

        return Result.Ok();
    }

    public static IReadOnlyList<CategoriaMovimientoDto> FiltrarCategoriasSoloEfectivoFisico(
        IEnumerable<CategoriaMovimientoDto> categorias) =>
        categorias
            .Where(c =>
                NaturalezasManualesEfectivo.Contains(c.NaturalezaCodigo) &&
                !EsTerminoNoEfectivoOIngresoAjeno(c.Nombre, c.NaturalezaCodigo))
            .ToList();

    public static (decimal EfectivoActual, decimal TotalEntradasEfectivo, decimal TotalSalidasEfectivo) CalcularResumenEfectivoFisico(
        IEnumerable<(string NaturalezaCodigo, decimal MontoNeto, string? MetodoPagoCodigo)> asientos)
    {
        decimal entradas = 0m;
        decimal salidas = 0m;

        foreach (var item in asientos)
        {
            var metodo = string.IsNullOrWhiteSpace(item.MetodoPagoCodigo)
                ? MetodosPagoConstants.Efectivo
                : item.MetodoPagoCodigo.Trim();

            if (!string.Equals(metodo, MetodosPagoConstants.Efectivo, StringComparison.OrdinalIgnoreCase))
                continue;

            if (item.MontoNeto >= 0m)
                entradas += item.MontoNeto;
            else
                salidas += Math.Abs(item.MontoNeto);
        }

        var actual = Math.Max(0m, Math.Round(entradas - salidas, 2, MidpointRounding.AwayFromZero));
        return (
            actual,
            Math.Round(entradas, 2, MidpointRounding.AwayFromZero),
            Math.Round(salidas, 2, MidpointRounding.AwayFromZero));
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
        var soloEfectivoVal = ValidarMovimientoSoloEfectivo(request.MetodoPagoCodigo, naturalezaCodigo, categoria.Nombre, conceptoTrim);
        if (soloEfectivoVal.IsFailure)
            return Result.Fail<MovimientoCajaDto>(soloEfectivoVal.ErrorCode!, soloEfectivoVal.ErrorMessage!);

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

    public async Task<Result<ResumenEfectivoCajaDto>> ObtenerResumenEfectivoCajaAsync(
        int cajaId,
        CancellationToken cancellationToken = default)
    {
        if (cajaId <= 0)
            return Result.Fail<ResumenEfectivoCajaDto>(ErrorCodes.ValidationError, "Estación de caja inválida.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var row = await db.VwPendienteCorteCaja
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.CajaId == cajaId, cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
            return Result.Fail<ResumenEfectivoCajaDto>(ErrorCodes.NotFound, "Estación de caja no encontrada.");

        var entradasEf = Math.Round(row.TotalVentasEfectivo + row.TotalIngresosExtra, 2, MidpointRounding.AwayFromZero);
        var salidasEf = Math.Round(row.TotalRetirosCaja + row.TotalGastosOperativos + row.TotalDevolucionesEf, 2, MidpointRounding.AwayFromZero);
        var efectivoActual = Math.Round(Math.Max(0m, row.EfectivoEsperado), 2, MidpointRounding.AwayFromZero);

        return Result.Ok(new ResumenEfectivoCajaDto(
            row.CajaId,
            row.NombreCaja,
            efectivoActual,
            entradasEf,
            salidasEf,
            row.OperacionesPendientes));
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
