using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Auth.Security;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.CashFlow;

/// <summary>
/// Catálogo personalizable de categorías de flujo de efectivo sobre las 3 naturalezas manuales fijas
/// (GASTO_OPERATIVO, RETIRO_CAJA, INGRESO_EXTRA), usando baja lógica para preservar auditoría histórica.
/// </summary>
public sealed class CategoriasMovimientoService
{
    private static readonly HashSet<string> NaturalezasPermitidas = new(StringComparer.OrdinalIgnoreCase)
    {
        NaturalezasFlujoConstants.GastoOperativo,
        NaturalezasFlujoConstants.RetiroCaja,
        NaturalezasFlujoConstants.IngresoExtra
    };

    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly AdminPinVerifier _adminPinVerifier;

    public CategoriasMovimientoService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        AdminPinVerifier adminPinVerifier)
    {
        _dbFactory = dbFactory;
        _adminPinVerifier = adminPinVerifier;
    }

    public async Task<Result<IReadOnlyList<CategoriaMovimientoDto>>> ListarAsync(
        int negocioId,
        string? naturalezaCodigo = null,
        bool incluirInactivas = false,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.CategoriasMovimientoCaja
            .AsNoTracking()
            .Include(c => c.NaturalezaCodigoNavigation)
            .Where(c => c.NegocioId == negocioId);

        if (!incluirInactivas)
            query = query.Where(c => c.Activo);

        if (!string.IsNullOrWhiteSpace(naturalezaCodigo))
        {
            var nat = naturalezaCodigo.Trim().ToUpperInvariant();
            query = query.Where(c => c.NaturalezaCodigo == nat);
        }

        var rows = await query
            .OrderBy(c => c.NaturalezaCodigo)
            .ThenBy(c => c.Nombre)
            .Select(c => new CategoriaMovimientoDto(
                c.CategoriaMovimientoId,
                c.NegocioId,
                c.NaturalezaCodigo,
                c.NaturalezaCodigoNavigation.Nombre,
                c.NaturalezaCodigoNavigation.Signo,
                c.NaturalezaCodigoNavigation.AfectaUtilidadOperativa,
                c.Nombre,
                c.Descripcion,
                c.RequiereAutorizacionAdmin,
                c.RequiereConcepto,
                c.Activo))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<CategoriaMovimientoDto>>(rows);
    }

    public async Task<Result<CategoriaMovimientoDto>> GuardarAsync(
        GuardarCategoriaMovimientoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var auth = await _adminPinVerifier
            .VerificarAutorizacionAdminAsync(request.NegocioId, request.PinAutorizacionAdmin, cancellationToken)
            .ConfigureAwait(false);

        if (auth.IsFailure)
            return Result.Fail<CategoriaMovimientoDto>(auth.ErrorCode!, auth.ErrorMessage!);

        var naturaleza = request.NaturalezaCodigo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!NaturalezasPermitidas.Contains(naturaleza))
            return Result.Fail<CategoriaMovimientoDto>(ErrorCodes.ValidationError, "La naturaleza debe ser GASTO_OPERATIVO, RETIRO_CAJA o INGRESO_EXTRA.");

        if (string.IsNullOrWhiteSpace(request.Nombre) || request.Nombre.Trim().Length < 2)
            return Result.Fail<CategoriaMovimientoDto>(ErrorCodes.ValidationError, "El nombre de la categoría debe tener al menos 2 caracteres.");

        var soloEfectivoVal = FlujoEfectivoService.ValidarMovimientoSoloEfectivo(
            MetodosPagoConstants.Efectivo,
            naturaleza,
            request.Nombre,
            request.Descripcion);
        if (soloEfectivoVal.IsFailure)
            return Result.Fail<CategoriaMovimientoDto>(soloEfectivoVal.ErrorCode!, soloEfectivoVal.ErrorMessage!);

        var nombre = request.Nombre.Trim();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var duplicada = await db.CategoriasMovimientoCaja
            .AnyAsync(c => c.NegocioId == request.NegocioId
                && c.NaturalezaCodigo == naturaleza
                && c.Nombre == nombre
                && c.CategoriaMovimientoId != (request.CategoriaMovimientoId ?? 0), cancellationToken)
            .ConfigureAwait(false);

        if (duplicada)
            return Result.Fail<CategoriaMovimientoDto>(ErrorCodes.Conflict, "Ya existe una categoría con ese nombre para esta naturaleza.");

        CategoriasMovimientoCaja entity;
        if (!request.CategoriaMovimientoId.HasValue || request.CategoriaMovimientoId.Value <= 0)
        {
            entity = new CategoriasMovimientoCaja
            {
                SyncId = Guid.NewGuid(),
                NegocioId = request.NegocioId,
                NaturalezaCodigo = naturaleza,
                FechaCreacionUtc = DateTime.UtcNow
            };
            db.CategoriasMovimientoCaja.Add(entity);
        }
        else
        {
            var existing = await db.CategoriasMovimientoCaja
                .FirstOrDefaultAsync(c => c.CategoriaMovimientoId == request.CategoriaMovimientoId.Value && c.NegocioId == request.NegocioId, cancellationToken)
                .ConfigureAwait(false);

            if (existing is null)
                return Result.Fail<CategoriaMovimientoDto>(ErrorCodes.NotFound, "Categoría no encontrada.");

            // La naturaleza contable fija de una categoría existente es inmutable para no corromper el historial
            if (!string.Equals(existing.NaturalezaCodigo, naturaleza, StringComparison.OrdinalIgnoreCase))
                return Result.Fail<CategoriaMovimientoDto>(ErrorCodes.Forbidden, "No se puede cambiar la naturaleza contable fija de una categoría existente.");

            entity = existing;
        }

        entity.Nombre = nombre;
        entity.Descripcion = string.IsNullOrWhiteSpace(request.Descripcion) ? null : request.Descripcion.Trim();
        entity.RequiereAutorizacionAdmin = request.RequiereAutorizacionAdmin;
        entity.RequiereConcepto = request.RequiereConcepto;
        entity.Activo = request.Activo;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await db.Entry(entity).Reference(c => c.NaturalezaCodigoNavigation).LoadAsync(cancellationToken).ConfigureAwait(false);

        return Result.Ok(new CategoriaMovimientoDto(
            entity.CategoriaMovimientoId,
            entity.NegocioId,
            entity.NaturalezaCodigo,
            entity.NaturalezaCodigoNavigation.Nombre,
            entity.NaturalezaCodigoNavigation.Signo,
            entity.NaturalezaCodigoNavigation.AfectaUtilidadOperativa,
            entity.Nombre,
            entity.Descripcion,
            entity.RequiereAutorizacionAdmin,
            entity.RequiereConcepto,
            entity.Activo));
    }

    public async Task<Result> DesactivarAsync(
        int negocioId,
        int categoriaMovimientoId,
        string? pinAutorizacionAdmin = null,
        CancellationToken cancellationToken = default)
    {
        var auth = await _adminPinVerifier
            .VerificarAutorizacionAdminAsync(negocioId, pinAutorizacionAdmin, cancellationToken)
            .ConfigureAwait(false);

        if (auth.IsFailure)
            return auth;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await db.CategoriasMovimientoCaja
            .FirstOrDefaultAsync(c => c.CategoriaMovimientoId == categoriaMovimientoId && c.NegocioId == negocioId, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
            return Result.Fail(ErrorCodes.NotFound, "Categoría no encontrada.");

        // Baja lógica para preservar trazabilidad en reportes históricos
        entity.Activo = false;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok();
    }
}
