using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Promotions.Services;

/// <summary>
/// CRUD de promociones, reactivación con nueva vigencia (bitácora en HistorialReactivaciones)
/// y consulta del historial auditable de promociones aplicadas.
/// </summary>
public sealed class PromocionService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public PromocionService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<IReadOnlyList<PromocionDto>>> ListarAsync(
        int negocioId,
        bool soloVigentes = false,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var ahora = DateTime.UtcNow;

        var query = db.Promociones
            .AsNoTracking()
            .Include(p => p.PromocionProductosCondicion)
            .Include(p => p.PromocionProductosBeneficio)
            .Where(p => p.NegocioId == negocioId);

        if (soloVigentes)
        {
            query = query.Where(p => p.Activa && p.FechaInicio <= ahora && (p.FechaFin == null || p.FechaFin >= ahora));
        }

        var list = await query
            .OrderByDescending(p => p.Activa)
            .ThenByDescending(p => p.FechaInicio)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<PromocionDto>>(list.Select(MapDto).ToList());
    }

    public async Task<Result<PromocionDto>> GuardarAsync(
        GuardarPromocionRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var validacion = ValidarReglasPromocion(request);
        if (validacion.IsFailure)
            return Result.Fail<PromocionDto>(validacion.ErrorCode!, validacion.ErrorMessage!);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var ahora = DateTime.UtcNow;
            var tipo = request.TipoPromocion.Trim().ToUpperInvariant();
            var alcance = request.Alcance.Trim().ToUpperInvariant();

            Promociones entity;
            if (!request.PromocionId.HasValue || request.PromocionId.Value <= 0)
            {
                entity = new Promociones
                {
                    SyncId = Guid.NewGuid(),
                    NegocioId = request.NegocioId,
                    CreadoPorUsuarioId = request.UsuarioId,
                    VecesReactivada = 0,
                    FechaCreacionUtc = ahora
                };
                db.Promociones.Add(entity);
            }
            else
            {
                var existing = await db.Promociones
                    .Include(p => p.PromocionProductosCondicion)
                    .Include(p => p.PromocionProductosBeneficio)
                    .FirstOrDefaultAsync(p => p.PromocionId == request.PromocionId.Value && p.NegocioId == request.NegocioId, cancellationToken)
                    .ConfigureAwait(false);

                if (existing is null)
                    return Result.Fail<PromocionDto>(ErrorCodes.NotFound, "Promoción no encontrada.");

                entity = existing;
                db.PromocionProductosCondicion.RemoveRange(entity.PromocionProductosCondicion);
                db.PromocionProductosBeneficio.RemoveRange(entity.PromocionProductosBeneficio);
            }

            entity.Nombre = request.Nombre.Trim();
            entity.Descripcion = string.IsNullOrWhiteSpace(request.Descripcion) ? null : request.Descripcion.Trim();
            entity.TipoPromocion = tipo;
            entity.Alcance = alcance;
            entity.ValorDescuento = tipo is "PORCENTAJE" or "MONTO_FIJO" ? request.ValorDescuento : null;
            entity.CantidadCompraNxM = tipo == "NXM" ? request.CantidadCompraNxM : null;
            entity.CantidadPagaNxM = tipo == "NXM" ? request.CantidadPagaNxM : null;
            entity.MontoMinimoCompra = request.MontoMinimoCompra;
            entity.CantidadMinimaCompra = request.CantidadMinimaCompra;
            entity.FechaInicio = request.FechaInicio;
            entity.FechaFin = request.FechaFin;
            entity.Activa = request.Activa;
            entity.FechaActualizacionUtc = ahora;

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            foreach (var cond in request.Condiciones.DistinctBy(c => c.CodigoProducto, StringComparer.OrdinalIgnoreCase))
            {
                db.PromocionProductosCondicion.Add(new PromocionProductosCondicion
                {
                    PromocionId = entity.PromocionId,
                    CodigoProducto = cond.CodigoProducto.Trim(),
                    CantidadRequerida = cond.CantidadRequerida
                });
            }

            foreach (var ben in request.Beneficios.DistinctBy(b => b.CodigoProducto, StringComparer.OrdinalIgnoreCase))
            {
                db.PromocionProductosBeneficio.Add(new PromocionProductosBeneficio
                {
                    PromocionId = entity.PromocionId,
                    CodigoProducto = ben.CodigoProducto.Trim(),
                    CantidadBeneficio = ben.CantidadBeneficio,
                    EsRegalo = tipo == "REGALO_COMPRA" || ben.EsRegalo
                });
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            await db.Entry(entity).Collection(p => p.PromocionProductosCondicion).LoadAsync(cancellationToken).ConfigureAwait(false);
            await db.Entry(entity).Collection(p => p.PromocionProductosBeneficio).LoadAsync(cancellationToken).ConfigureAwait(false);

            return Result.Ok(MapDto(entity));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<PromocionDto>(ErrorCodes.UnexpectedError, $"Error al guardar la promoción: {ex.Message}");
        }
    }

    public async Task<Result<PromocionDto>> ReactivarPromocionAsync(
        ReactivarPromocionRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.FechaFinNueva.HasValue && request.FechaFinNueva.Value < request.FechaInicioNueva)
            return Result.Fail<PromocionDto>(ErrorCodes.ValidationError, "La fecha de vencimiento no puede ser anterior a la fecha de inicio.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var entity = await db.Promociones
            .Include(p => p.PromocionProductosCondicion)
            .Include(p => p.PromocionProductosBeneficio)
            .FirstOrDefaultAsync(p => p.PromocionId == request.PromocionId && p.NegocioId == request.NegocioId, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
            return Result.Fail<PromocionDto>(ErrorCodes.NotFound, "Promoción no encontrada.");

        var ahora = DateTime.UtcNow;

        db.HistorialReactivaciones.Add(new HistorialReactivaciones
        {
            PromocionId = entity.PromocionId,
            UsuarioId = request.UsuarioId,
            FechaInicioAnterior = entity.FechaInicio,
            FechaFinAnterior = entity.FechaFin,
            FechaInicioNueva = request.FechaInicioNueva,
            FechaFinNueva = request.FechaFinNueva,
            Motivo = string.IsNullOrWhiteSpace(request.Motivo) ? "Reactivación desde pantalla de edición" : request.Motivo.Trim(),
            FechaRegistroUtc = ahora
        });

        entity.FechaInicio = request.FechaInicioNueva;
        entity.FechaFin = request.FechaFinNueva;
        entity.Activa = true;
        entity.VecesReactivada++;
        entity.FechaUltimaReactivacionUtc = ahora;
        entity.FechaActualizacionUtc = ahora;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok(MapDto(entity));
    }

    public async Task<Result> DesactivarAsync(
        int negocioId,
        int promocionId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await db.Promociones
            .FirstOrDefaultAsync(p => p.PromocionId == promocionId && p.NegocioId == negocioId, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
            return Result.Fail(ErrorCodes.NotFound, "Promoción no encontrada.");

        entity.Activa = false;
        entity.FechaActualizacionUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<HistorialAplicacionDto>>> ObtenerHistorialAplicacionesAsync(
        int negocioId,
        int? promocionId = null,
        DateTime? desdeUtc = null,
        DateTime? hastaUtc = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.HistorialAplicaciones
            .AsNoTracking()
            .Include(h => h.Promocion)
            .Where(h => h.Promocion.NegocioId == negocioId);

        if (promocionId.HasValue)
            query = query.Where(h => h.PromocionId == promocionId.Value);

        if (desdeUtc.HasValue)
            query = query.Where(h => h.FechaAplicacionUtc >= desdeUtc.Value);

        if (hastaUtc.HasValue)
            query = query.Where(h => h.FechaAplicacionUtc <= hastaUtc.Value);

        var rows = await query
            .OrderByDescending(h => h.FechaAplicacionUtc)
            .Select(h => new HistorialAplicacionDto(
                h.HistorialPromoId,
                h.PromocionId,
                h.VentaId,
                h.PedidoClienteId,
                h.NombrePromocionSnapshot,
                h.TipoPromocionSnapshot,
                h.MontoDescontado,
                h.FechaAplicacionUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<HistorialAplicacionDto>>(rows);
    }

    public async Task<Result<IReadOnlyList<HistorialReactivacionDto>>> ObtenerHistorialReactivacionesAsync(
        int promocionId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var rows = await db.HistorialReactivaciones
            .AsNoTracking()
            .Include(h => h.Usuario)
            .Where(h => h.PromocionId == promocionId)
            .OrderByDescending(h => h.FechaRegistroUtc)
            .Select(h => new HistorialReactivacionDto(
                h.HistorialReactivacionId,
                h.PromocionId,
                h.UsuarioId,
                h.Usuario.NombreMostrar,
                h.FechaInicioAnterior,
                h.FechaFinAnterior,
                h.FechaInicioNueva,
                h.FechaFinNueva,
                h.Motivo,
                h.FechaRegistroUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<HistorialReactivacionDto>>(rows);
    }

    private static Result ValidarReglasPromocion(GuardarPromocionRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Nombre) || request.Nombre.Trim().Length < 2)
            return Result.Fail(ErrorCodes.ValidationError, "El nombre de la promoción es obligatorio.");

        var tipo = request.TipoPromocion?.Trim().ToUpperInvariant() ?? string.Empty;
        var alcance = request.Alcance?.Trim().ToUpperInvariant() ?? string.Empty;

        if (alcance is not ("PRODUCTOS_ESPECIFICOS" or "COMPRA_GENERAL"))
            return Result.Fail(ErrorCodes.ValidationError, "El alcance debe ser PRODUCTOS_ESPECIFICOS o COMPRA_GENERAL.");

        if (request.FechaFin.HasValue && request.FechaFin.Value < request.FechaInicio)
            return Result.Fail(ErrorCodes.ValidationError, "La fecha fin no puede ser menor a la fecha inicio.");

        if (request.MontoMinimoCompra.HasValue && request.MontoMinimoCompra.Value <= 0m)
            return Result.Fail(ErrorCodes.ValidationError, "El monto mínimo de compra debe ser mayor a cero.");

        if (request.CantidadMinimaCompra.HasValue && request.CantidadMinimaCompra.Value <= 0m)
            return Result.Fail(ErrorCodes.ValidationError, "La cantidad mínima de compra debe ser mayor a cero.");

        // Coherencia exacta con CK_Promos_ReglasPorTipo
        switch (tipo)
        {
            case "PORCENTAJE":
                if (!request.ValorDescuento.HasValue || request.ValorDescuento.Value <= 0m || request.ValorDescuento.Value > 100m)
                    return Result.Fail(ErrorCodes.ValidationError, "El porcentaje de descuento debe ser mayor a 0 y menor o igual a 100.");
                break;

            case "MONTO_FIJO":
                if (!request.ValorDescuento.HasValue || request.ValorDescuento.Value <= 0m)
                    return Result.Fail(ErrorCodes.ValidationError, "El monto fijo de descuento debe ser mayor a cero.");
                break;

            case "NXM":
                if (!request.CantidadCompraNxM.HasValue || !request.CantidadPagaNxM.HasValue ||
                    request.CantidadCompraNxM.Value < 2 || request.CantidadPagaNxM.Value < 1 ||
                    request.CantidadPagaNxM.Value >= request.CantidadCompraNxM.Value)
                {
                    return Result.Fail(ErrorCodes.ValidationError, "En promociones NxM, N debe ser >= 2 y M debe estar entre 1 y N - 1.");
                }
                break;

            case "REGALO_COMPRA":
                if (request.Beneficios.Count == 0)
                    return Result.Fail(ErrorCodes.ValidationError, "Una promoción de regalo por compra debe especificar al menos un producto de regalo.");
                break;

            default:
                return Result.Fail(ErrorCodes.ValidationError, "Tipo de promoción inválido.");
        }

        return Result.Ok();
    }

    internal static PromocionDto MapDto(Promociones p) => new(
        p.PromocionId,
        p.NegocioId,
        p.Nombre,
        p.Descripcion,
        p.TipoPromocion,
        p.Alcance,
        p.ValorDescuento,
        p.CantidadCompraNxM,
        p.CantidadPagaNxM,
        p.MontoMinimoCompra,
        p.CantidadMinimaCompra,
        p.FechaInicio,
        p.FechaFin,
        p.Activa,
        p.VecesReactivada,
        p.FechaUltimaReactivacionUtc,
        p.PromocionProductosCondicion.Select(c => new CondicionPromocionDto(c.CodigoProducto, c.CantidadRequerida)).ToList(),
        p.PromocionProductosBeneficio.Select(b => new BeneficioPromocionDto(b.CodigoProducto, b.CantidadBeneficio, b.EsRegalo)).ToList());
}
