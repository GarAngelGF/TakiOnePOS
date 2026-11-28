using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Inventory.Services;

public sealed class DepartamentoService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public DepartamentoService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<IReadOnlyList<DepartamentoDto>>> ListarAsync(
        int negocioId,
        bool incluirInactivos = false,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.Departamentos
            .AsNoTracking()
            .Where(d => d.NegocioId == negocioId);

        if (!incluirInactivos)
            query = query.Where(d => d.Activo);

        var list = await query
            .OrderBy(d => d.OrdenVisual)
            .ThenBy(d => d.Nombre)
            .Select(d => new DepartamentoDto(
                d.DepartamentoId,
                d.NegocioId,
                d.Nombre,
                d.Descripcion,
                d.Activo,
                d.ImagenRuta,
                d.ColorTarjetaHex,
                d.OrdenVisual))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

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

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var duplicado = await db.Departamentos
            .AnyAsync(d => d.NegocioId == request.NegocioId && d.Nombre == nombre && d.DepartamentoId != (request.DepartamentoId ?? 0), cancellationToken)
            .ConfigureAwait(false);

        if (duplicado)
            return Result.Fail<DepartamentoDto>(ErrorCodes.Conflict, "Ya existe un departamento con ese nombre.");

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

        entity.Nombre = nombre;
        entity.Descripcion = string.IsNullOrWhiteSpace(request.Descripcion) ? null : request.Descripcion.Trim();
        entity.ImagenRuta = string.IsNullOrWhiteSpace(request.ImagenRuta) ? null : request.ImagenRuta.Trim();
        entity.ColorTarjetaHex = color;
        entity.OrdenVisual = request.OrdenVisual;
        entity.Activo = request.Activo;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok(new DepartamentoDto(
            entity.DepartamentoId,
            entity.NegocioId,
            entity.Nombre,
            entity.Descripcion,
            entity.Activo,
            entity.ImagenRuta,
            entity.ColorTarjetaHex,
            entity.OrdenVisual));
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
