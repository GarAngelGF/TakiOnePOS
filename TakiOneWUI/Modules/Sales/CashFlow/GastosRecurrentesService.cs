using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.CashFlow;

public sealed class GastosRecurrentesService
{
    private static readonly HashSet<string> FrecuenciasValidas = new(StringComparer.OrdinalIgnoreCase)
    {
        "DIARIO", "SEMANAL", "QUINCENAL", "MENSUAL", "BIMESTRAL", "ANUAL"
    };

    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public GastosRecurrentesService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public static DateOnly CalcularSiguienteFechaPago(DateOnly fechaBase, string frecuencia, byte? diaVencimiento)
    {
        return frecuencia.Trim().ToUpperInvariant() switch
        {
            "DIARIO" => fechaBase.AddDays(1),
            "SEMANAL" => fechaBase.AddDays(7),
            "QUINCENAL" => fechaBase.AddDays(15),
            "MENSUAL" => AjustarDiaMes(fechaBase.AddMonths(1), diaVencimiento),
            "BIMESTRAL" => AjustarDiaMes(fechaBase.AddMonths(2), diaVencimiento),
            "ANUAL" => AjustarDiaMes(fechaBase.AddYears(1), diaVencimiento),
            _ => fechaBase.AddMonths(1)
        };
    }

    public async Task<Result<IReadOnlyList<GastoRecurrenteDto>>> ListarAsync(
        int sucursalId,
        bool incluirInactivos = false,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.GastosRecurrentes
            .AsNoTracking()
            .Include(g => g.CategoriaMovimiento)
            .Where(g => g.SucursalId == sucursalId);

        if (!incluirInactivos)
            query = query.Where(g => g.Activo);

        var list = await query
            .OrderBy(g => g.ProximaFechaPago)
            .Select(g => new GastoRecurrenteDto(
                g.GastoRecurrenteId,
                g.SucursalId,
                g.CategoriaMovimientoId,
                g.CategoriaMovimiento.Nombre,
                g.ConceptoBase,
                g.MontoEstimado,
                g.EsMontoVariable,
                g.Frecuencia,
                g.DiaVencimiento,
                g.FechaInicio,
                g.ProximaFechaPago,
                g.FechaFin,
                g.DiasAnticipacionAlerta,
                g.Activo))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<GastoRecurrenteDto>>(list);
    }

    public async Task<Result<IReadOnlyList<GastoRecurrenteAlertaDto>>> ObtenerAlertasPendientesAsync(
        int sucursalId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var alertas = await db.VwGastosRecurrentesPendientes
            .AsNoTracking()
            .Where(v => v.SucursalId == sucursalId)
            .OrderBy(v => v.ProximaFechaPago)
            .Select(v => new GastoRecurrenteAlertaDto(
                v.GastoRecurrenteId,
                v.SucursalId,
                v.CategoriaNombre,
                v.ConceptoBase,
                v.MontoEstimado,
                v.EsMontoVariable,
                v.Frecuencia,
                v.ProximaFechaPago,
                v.UltimaFechaPagoUtc,
                v.DiasRestantes ?? 0,
                v.EstadoAlerta))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<GastoRecurrenteAlertaDto>>(alertas);
    }

    public async Task<Result<GastoRecurrenteDto>> GuardarAsync(
        GuardarGastoRecurrenteRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ConceptoBase) || request.ConceptoBase.Trim().Length < 3)
            return Result.Fail<GastoRecurrenteDto>(ErrorCodes.ValidationError, "El concepto base debe tener al menos 3 caracteres.");

        if (request.MontoEstimado <= 0m)
            return Result.Fail<GastoRecurrenteDto>(ErrorCodes.ValidationError, "El monto estimado debe ser mayor a cero.");

        var frecuencia = request.Frecuencia?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!FrecuenciasValidas.Contains(frecuencia))
            return Result.Fail<GastoRecurrenteDto>(ErrorCodes.ValidationError, "Frecuencia inválida.");

        if (request.ProximaFechaPago < request.FechaInicio)
            return Result.Fail<GastoRecurrenteDto>(ErrorCodes.ValidationError, "La próxima fecha de pago no puede ser anterior a la fecha de inicio.");

        if (request.FechaFin.HasValue && request.FechaFin.Value < request.FechaInicio)
            return Result.Fail<GastoRecurrenteDto>(ErrorCodes.ValidationError, "La fecha fin no puede ser anterior a la fecha de inicio.");

        if (request.DiasAnticipacionAlerta > 30)
            return Result.Fail<GastoRecurrenteDto>(ErrorCodes.ValidationError, "Los días de anticipación deben estar entre 0 y 30.");

        // Coherencia con CK_GasRec_DiaVencimiento
        byte? diaVencimiento = frecuencia is "DIARIO" or "QUINCENAL" ? null : request.DiaVencimiento;
        if (frecuencia == "SEMANAL" && diaVencimiento.HasValue && (diaVencimiento.Value < 1 || diaVencimiento.Value > 7))
            return Result.Fail<GastoRecurrenteDto>(ErrorCodes.ValidationError, "Para frecuencia SEMANAL, el día de vencimiento debe estar entre 1 y 7.");

        if (frecuencia is "MENSUAL" or "BIMESTRAL" or "ANUAL" && diaVencimiento.HasValue && (diaVencimiento.Value < 1 || diaVencimiento.Value > 31))
            return Result.Fail<GastoRecurrenteDto>(ErrorCodes.ValidationError, "El día de vencimiento debe estar entre 1 y 31.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var categoria = await db.CategoriasMovimientoCaja
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CategoriaMovimientoId == request.CategoriaMovimientoId
                && c.NaturalezaCodigo == NaturalezasFlujoConstants.GastoOperativo, cancellationToken)
            .ConfigureAwait(false);

        if (categoria is null)
            return Result.Fail<GastoRecurrenteDto>(ErrorCodes.ValidationError, "Los gastos recurrentes solo pueden asociarse a categorías de GASTO_OPERATIVO.");

        GastosRecurrentes entity;
        if (!request.GastoRecurrenteId.HasValue || request.GastoRecurrenteId.Value <= 0)
        {
            entity = new GastosRecurrentes
            {
                SyncId = Guid.NewGuid(),
                SucursalId = request.SucursalId,
                NaturalezaCodigo = NaturalezasFlujoConstants.GastoOperativo,
                CreadoPorUsuarioId = request.UsuarioId,
                FechaCreacionUtc = DateTime.UtcNow
            };
            db.GastosRecurrentes.Add(entity);
        }
        else
        {
            var existing = await db.GastosRecurrentes
                .FirstOrDefaultAsync(g => g.GastoRecurrenteId == request.GastoRecurrenteId.Value && g.SucursalId == request.SucursalId, cancellationToken)
                .ConfigureAwait(false);

            if (existing is null)
                return Result.Fail<GastoRecurrenteDto>(ErrorCodes.NotFound, "Gasto recurrente no encontrado.");

            entity = existing;
        }

        entity.CategoriaMovimientoId = request.CategoriaMovimientoId;
        entity.ConceptoBase = request.ConceptoBase.Trim();
        entity.MontoEstimado = request.MontoEstimado;
        entity.EsMontoVariable = request.EsMontoVariable;
        entity.Frecuencia = frecuencia;
        entity.DiaVencimiento = diaVencimiento;
        entity.FechaInicio = request.FechaInicio;
        entity.ProximaFechaPago = request.ProximaFechaPago;
        entity.FechaFin = request.FechaFin;
        entity.DiasAnticipacionAlerta = request.DiasAnticipacionAlerta;
        entity.Activo = request.Activo;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Ok(new GastoRecurrenteDto(
            entity.GastoRecurrenteId,
            entity.SucursalId,
            entity.CategoriaMovimientoId,
            categoria.Nombre,
            entity.ConceptoBase,
            entity.MontoEstimado,
            entity.EsMontoVariable,
            entity.Frecuencia,
            entity.DiaVencimiento,
            entity.FechaInicio,
            entity.ProximaFechaPago,
            entity.FechaFin,
            entity.DiasAnticipacionAlerta,
            entity.Activo));
    }

    private static DateOnly AjustarDiaMes(DateOnly fecha, byte? diaObjetivo)
    {
        if (!diaObjetivo.HasValue)
            return fecha;

        var maxDia = DateTime.DaysInMonth(fecha.Year, fecha.Month);
        return new DateOnly(fecha.Year, fecha.Month, Math.Min(diaObjetivo.Value, maxDia));
    }
}
