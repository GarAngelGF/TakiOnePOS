using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Inventory.Services;

public sealed class DepartamentoService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public DepartamentoService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    /// <summary>
    /// Valida estrictamente la regla de jerarquía: máximo 1 subnivel (Departamento raíz -> N Subdepartamentos).
    /// </summary>
    public static Result ValidarReglaUnNivelSubdepartamento(
        int? departamentoId,
        int? padreId,
        bool padreExisteEnMismoNegocio,
        int? padreDepartamentoPadreId,
        bool entidadYaTieneHijos)
    {
        if (!padreId.HasValue)
            return Result.Ok();

        if (departamentoId.HasValue && departamentoId.Value == padreId.Value)
            return Result.Fail(ErrorCodes.ValidationError, "Un departamento no puede ser padre de sí mismo.");

        if (!padreExisteEnMismoNegocio)
            return Result.Fail(ErrorCodes.NotFound, "El departamento padre no existe en este negocio.");

        if (padreDepartamentoPadreId.HasValue)
            return Result.Fail(ErrorCodes.ValidationError, "No se permite crear un subdepartamento dentro de otro subdepartamento (profundidad máxima: 1 subnivel).");

        if (entidadYaTieneHijos)
            return Result.Fail(ErrorCodes.ValidationError, "Un departamento que ya tiene subdepartamentos no puede convertirse en subdepartamento.");

        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<DepartamentoDto>>> ListarAsync(
        int negocioId,
        bool incluirInactivos = false,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.Departamentos
            .AsNoTracking()
            .Include(d => d.DepartamentoPadre)
            .Include(d => d.InverseDepartamentoPadre)
            .Where(d => d.NegocioId == negocioId);

        if (!incluirInactivos)
            query = query.Where(d => d.Activo);

        var raw = await query
            .OrderBy(d => d.DepartamentoPadreId.HasValue ? 1 : 0)
            .ThenBy(d => d.OrdenVisual)
            .ThenBy(d => d.Nombre)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var list = raw.Select(d => new DepartamentoDto(
            d.DepartamentoId,
            d.NegocioId,
            d.Nombre,
            d.Descripcion,
            d.Activo,
            d.ImagenRuta,
            d.ColorTarjetaHex,
            d.OrdenVisual,
            d.DepartamentoPadreId,
            d.DepartamentoPadre?.Nombre,
            d.InverseDepartamentoPadre.Count(h => incluirInactivos || h.Activo)))
            .ToList();

        return Result.Ok<IReadOnlyList<DepartamentoDto>>(list);
    }

    public async Task<Result<DepartamentoDto>> GuardarAsync(
        GuardarDepartamentoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Nombre) || request.Nombre.Trim().Length < 2)
            return Result.Fail<DepartamentoDto>(ErrorCodes.ValidationError, "El nombre del departamento debe tener al menos 2 caracteres.");

        var nombre = request.Nombre.Trim();
        var color = NormalizarHex(request.ColorTarjetaHex, "#EFF6FF");
        var padreId = request.DepartamentoPadreId.HasValue && request.DepartamentoPadreId.Value > 0
            ? request.DepartamentoPadreId
            : null;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        Departamentos? padre = null;
        if (padreId.HasValue)
        {
            padre = await db.Departamentos
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.DepartamentoId == padreId.Value && d.NegocioId == request.NegocioId, cancellationToken)
                .ConfigureAwait(false);
        }

        var tieneHijos = false;
        if (request.DepartamentoId.HasValue && request.DepartamentoId.Value > 0)
        {
            tieneHijos = await db.Departamentos
                .AsNoTracking()
                .AnyAsync(d => d.DepartamentoPadreId == request.DepartamentoId.Value, cancellationToken)
                .ConfigureAwait(false);
        }

        var regla = ValidarReglaUnNivelSubdepartamento(
            request.DepartamentoId,
            padreId,
            padre is not null,
            padre?.DepartamentoPadreId,
            tieneHijos);

        if (regla.IsFailure)
            return Result.Fail<DepartamentoDto>(regla.ErrorCode!, regla.ErrorMessage!);

        var duplicado = await db.Departamentos
            .AnyAsync(d => d.NegocioId == request.NegocioId
                && d.DepartamentoPadreId == padreId
                && d.Nombre == nombre
                && d.DepartamentoId != (request.DepartamentoId ?? 0), cancellationToken)
            .ConfigureAwait(false);

        if (duplicado)
            return Result.Fail<DepartamentoDto>(ErrorCodes.Conflict, "Ya existe un departamento o subdepartamento con ese nombre en el mismo nivel.");

        Departamentos entity;
        if (!request.DepartamentoId.HasValue || request.DepartamentoId.Value <= 0)
        {
            entity = new Departamentos
            {
                SyncId = Guid.NewGuid(),
                NegocioId = request.NegocioId
            };
            db.Departamentos.Add(entity);
        }
        else
        {
            var existing = await db.Departamentos
                .FirstOrDefaultAsync(d => d.DepartamentoId == request.DepartamentoId.Value && d.NegocioId == request.NegocioId, cancellationToken)
                .ConfigureAwait(false);
            if (existing is null)
                return Result.Fail<DepartamentoDto>(ErrorCodes.NotFound, "Departamento no encontrado.");
            entity = existing;
        }

        entity.DepartamentoPadreId = padreId;
        entity.Nombre = nombre;
        entity.Descripcion = string.IsNullOrWhiteSpace(request.Descripcion) ? null : request.Descripcion.Trim();
        entity.ImagenRuta = string.IsNullOrWhiteSpace(request.ImagenRuta) ? null : request.ImagenRuta.Trim();
        entity.ColorTarjetaHex = color;
        entity.OrdenVisual = request.OrdenVisual;
        entity.Activo = request.Activo;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var totalHijos = await db.Departamentos
            .AsNoTracking()
            .CountAsync(d => d.DepartamentoPadreId == entity.DepartamentoId && d.Activo, cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok(new DepartamentoDto(
            entity.DepartamentoId,
            entity.NegocioId,
            entity.Nombre,
            entity.Descripcion,
            entity.Activo,
            entity.ImagenRuta,
            entity.ColorTarjetaHex,
            entity.OrdenVisual,
            entity.DepartamentoPadreId,
            padre?.Nombre,
            totalHijos));
    }

    public async Task<Result> DesactivarAsync(
        int negocioId,
        int departamentoId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var entity = await db.Departamentos
            .FirstOrDefaultAsync(d => d.DepartamentoId == departamentoId && d.NegocioId == negocioId, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
            return Result.Fail(ErrorCodes.NotFound, "Departamento no encontrado.");

        entity.Activo = false;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok();
    }

    public static async Task<Departamentos> AsegurarDepartamentoGeneralEnContextoAsync(
        TakiOneDbContext db,
        int negocioId,
        CancellationToken cancellationToken = default)
    {
        var existente = await db.Departamentos
            .FirstOrDefaultAsync(
                d => d.NegocioId == negocioId
                    && d.DepartamentoPadreId == null
                    && d.Nombre == ProductoSistemaConstants.NombreDepartamentoGeneral,
                cancellationToken)
            .ConfigureAwait(false);

        if (existente is not null)
        {
            if (!existente.Activo)
            {
                existente.Activo = true;
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            return existente;
        }

        var nuevo = new Departamentos
        {
            SyncId = Guid.NewGuid(),
            NegocioId = negocioId,
            DepartamentoPadreId = null,
            Nombre = ProductoSistemaConstants.NombreDepartamentoGeneral,
            Descripcion = "Departamento base para cargos generales",
            ColorTarjetaHex = "#F1F5F9",
            OrdenVisual = 999,
            Activo = true
        };
        db.Departamentos.Add(nuevo);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return nuevo;
    }

    internal static string NormalizarHex(string? hex, string fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return fallback;
        var clean = hex.Trim().ToUpperInvariant();
        if (clean.Length == 7 && clean[0] == '#' && clean[1..].All(Uri.IsHexDigit))
            return clean;
        return fallback;
    }
}
