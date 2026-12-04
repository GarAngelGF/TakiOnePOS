using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Auth.Security;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Suppliers.Services;

public sealed class ProveedorService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly IPasswordHasher _validator;

    public ProveedorService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        IPasswordHasher validator)
    {
        _dbFactory = dbFactory;
        _validator = validator;
    }

    public async Task<Result<IReadOnlyList<ProveedorDto>>> ListarAsync(
        int negocioId,
        string? termino = null,
        bool incluirInactivos = false,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.Proveedores
            .AsNoTracking()
            .Where(p => p.NegocioId == negocioId);

        if (!incluirInactivos)
            query = query.Where(p => p.Activo);

        if (!string.IsNullOrWhiteSpace(termino))
        {
            var t = termino.Trim();
            query = query.Where(p => p.NombreComercial.Contains(t)
                || (p.NombreContacto != null && p.NombreContacto.Contains(t))
                || p.Telefono.Contains(t)
                || (p.Correo != null && p.Correo.Contains(t))
                || (p.Rfc != null && p.Rfc.Contains(t)));
        }

        var rows = await query
            .OrderBy(p => p.NombreComercial)
            .Select(p => new ProveedorDto(
                p.ProveedorId,
                p.NegocioId,
                p.NombreComercial,
                p.NombreContacto,
                p.Telefono,
                p.Correo,
                p.Rfc,
                p.Notas,
                p.Activo,
                p.FechaCreacionUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<ProveedorDto>>(rows);
    }

    public async Task<Result<ProveedorDto>> GuardarAsync(
        GuardarProveedorRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.NombreComercial) || request.NombreComercial.Trim().Length < 2)
            return Result.Fail<ProveedorDto>(ErrorCodes.ValidationError, "El nombre comercial del proveedor es obligatorio.");

        if (string.IsNullOrWhiteSpace(request.Telefono) || request.Telefono.Trim().Length < 7)
            return Result.Fail<ProveedorDto>(ErrorCodes.ValidationError, "El teléfono del proveedor debe tener al menos 7 caracteres.");

        if (!string.IsNullOrWhiteSpace(request.Correo) && !_validator.IsValidEmail(request.Correo))
            return Result.Fail<ProveedorDto>(ErrorCodes.ValidationError, "El correo electrónico del proveedor no tiene formato válido.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        Proveedores entity;
        if (!request.ProveedorId.HasValue || request.ProveedorId.Value <= 0)
        {
            entity = new Proveedores
            {
                SyncId = Guid.NewGuid(),
                NegocioId = request.NegocioId,
                FechaCreacionUtc = DateTime.UtcNow
            };
            db.Proveedores.Add(entity);
        }
        else
        {
            var existing = await db.Proveedores
                .FirstOrDefaultAsync(p => p.ProveedorId == request.ProveedorId.Value && p.NegocioId == request.NegocioId, cancellationToken)
                .ConfigureAwait(false);

            if (existing is null)
                return Result.Fail<ProveedorDto>(ErrorCodes.NotFound, "Proveedor no encontrado.");

            entity = existing;
        }

        entity.NombreComercial = request.NombreComercial.Trim();
        entity.NombreContacto = string.IsNullOrWhiteSpace(request.NombreContacto) ? null : request.NombreContacto.Trim();
        entity.Telefono = request.Telefono.Trim();
        entity.Correo = string.IsNullOrWhiteSpace(request.Correo) ? null : request.Correo.Trim().ToLowerInvariant();
        entity.Rfc = string.IsNullOrWhiteSpace(request.Rfc) ? null : request.Rfc.Trim().ToUpperInvariant();
        entity.Notas = string.IsNullOrWhiteSpace(request.Notas) ? null : request.Notas.Trim();
        entity.Activo = request.Activo;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Ok(new ProveedorDto(
            entity.ProveedorId,
            entity.NegocioId,
            entity.NombreComercial,
            entity.NombreContacto,
            entity.Telefono,
            entity.Correo,
            entity.Rfc,
            entity.Notas,
            entity.Activo,
            entity.FechaCreacionUtc));
    }

    public Task<Result> DesactivarAsync(
        int negocioId,
        int proveedorId,
        CancellationToken cancellationToken = default) =>
        CambiarEstadoAsync(negocioId, proveedorId, activo: false, cancellationToken);

    public async Task<Result> CambiarEstadoAsync(
        int negocioId,
        int proveedorId,
        bool activo,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await db.Proveedores
            .FirstOrDefaultAsync(p => p.ProveedorId == proveedorId && p.NegocioId == negocioId, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
            return Result.Fail(ErrorCodes.NotFound, "Proveedor no encontrado.");

        entity.Activo = activo;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok();
    }
}
