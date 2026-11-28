using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Security;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Auth.Services;

/// <summary>
/// Gestión de usuarios del POS con control estricto de rol: únicamente el Administrador
/// puede crear, modificar o desactivar usuarios posteriores al asistente inicial.
/// </summary>
public sealed class UsuarioService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly IPasswordHasher _passwordHasher;
    private readonly AdminPinVerifier _adminPinVerifier;
    private readonly ISessionContext _sessionContext;

    public UsuarioService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        IPasswordHasher passwordHasher,
        AdminPinVerifier adminPinVerifier,
        ISessionContext sessionContext)
    {
        _dbFactory = dbFactory;
        _passwordHasher = passwordHasher;
        _adminPinVerifier = adminPinVerifier;
        _sessionContext = sessionContext;
    }

    public async Task<Result<IReadOnlyList<UsuarioDto>>> ListarUsuariosAsync(
        int negocioId,
        bool incluirInactivos = false,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.Usuarios
            .AsNoTracking()
            .Include(u => u.Sucursal)
            .Where(u => u.NegocioId == negocioId);

        if (!incluirInactivos)
            query = query.Where(u => u.Activo);

        var usuarios = await query
            .OrderByDescending(u => u.EsAdministradorPrincipal)
            .ThenBy(u => u.RolCodigo)
            .ThenBy(u => u.NombreMostrar)
            .Select(u => new UsuarioDto(
                u.UsuarioId,
                u.SyncId,
                u.NegocioId,
                u.SucursalId,
                u.Sucursal != null ? u.Sucursal.Nombre : null,
                u.RolCodigo,
                u.NombreMostrar,
                u.Correo,
                u.PinLongitud,
                u.EsAdministradorPrincipal,
                u.ColorTarjetaHex,
                u.Activo,
                u.UltimoAccesoUtc,
                u.FechaCreacionUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<UsuarioDto>>(usuarios);
    }

    public async Task<Result<UsuarioDto>> ObtenerPorIdAsync(
        int usuarioId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var usuario = await db.Usuarios
            .AsNoTracking()
            .Include(u => u.Sucursal)
            .FirstOrDefaultAsync(u => u.UsuarioId == usuarioId, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null)
            return Result.Fail<UsuarioDto>(ErrorCodes.NotFound, "Usuario no encontrado.");

        return Result.Ok(MapDto(usuario));
    }

    public async Task<Result<UsuarioDto>> CrearUsuarioAsync(
        CrearUsuarioRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var authResult = await _adminPinVerifier
            .VerificarAutorizacionAdminAsync(request.NegocioId, request.PinAutorizacionAdmin, cancellationToken)
            .ConfigureAwait(false);

        if (authResult.IsFailure)
            return Result.Fail<UsuarioDto>(authResult.ErrorCode!, authResult.ErrorMessage!);

        var rol = request.RolCodigo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (rol is not (RolesConstants.Admin or RolesConstants.Vendedor))
            return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "El rol debe ser ADMIN o VENDEDOR.");

        if (string.IsNullOrWhiteSpace(request.NombreMostrar) || request.NombreMostrar.Trim().Length < 2)
            return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "El nombre para mostrar es obligatorio (mín. 2 caracteres).");

        if (!_passwordHasher.IsValidPinFormat(request.Pin))
            return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "El PIN debe contener entre 4 y 8 dígitos numéricos.");

        if (!_passwordHasher.IsValidHexColor(request.ColorTarjetaHex))
            return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "El color de tarjeta debe tener formato hexadecimal #RRGGBB.");

        if (rol == RolesConstants.Vendedor && !request.SucursalId.HasValue)
            return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "Un Vendedor debe estar asignado a una sucursal.");

        string? correoNormalizado = null;
        if (!string.IsNullOrWhiteSpace(request.Correo))
        {
            if (!_passwordHasher.IsValidEmail(request.Correo))
                return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "El formato del correo electrónico no es válido.");

            correoNormalizado = request.Correo.Trim().ToLowerInvariant();
        }

        if (rol == RolesConstants.Admin)
        {
            if (correoNormalizado is null)
                return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "Un Administrador requiere correo electrónico.");

            if (!_passwordHasher.IsValidPasswordStrength(request.Password))
                return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "Un Administrador requiere contraseña segura (mín. 8 caracteres con letras y números).");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        if (correoNormalizado is not null &&
            await db.Usuarios.AnyAsync(u => u.Correo == correoNormalizado, cancellationToken).ConfigureAwait(false))
        {
            return Result.Fail<UsuarioDto>(ErrorCodes.Conflict, "Ya existe otro usuario registrado con ese correo electrónico.");
        }

        if (request.SucursalId.HasValue)
        {
            var sucursalExiste = await db.Sucursales
                .AnyAsync(s => s.SucursalId == request.SucursalId.Value && s.NegocioId == request.NegocioId && s.Activo, cancellationToken)
                .ConfigureAwait(false);

            if (!sucursalExiste)
                return Result.Fail<UsuarioDto>(ErrorCodes.NotFound, "La sucursal especificada no existe o está inactiva.");
        }

        var ahora = DateTime.UtcNow;
        var entity = new Usuarios
        {
            SyncId = Guid.NewGuid(),
            NegocioId = request.NegocioId,
            SucursalId = request.SucursalId,
            RolCodigo = rol,
            NombreMostrar = request.NombreMostrar.Trim(),
            Correo = correoNormalizado,
            PasswordHash = string.IsNullOrWhiteSpace(request.Password)
                ? null
                : _passwordHasher.HashPassword(request.Password),
            PinHash = _passwordHasher.HashPin(request.Pin),
            PinLongitud = (byte)request.Pin.Length,
            EsAdministradorPrincipal = false,
            ColorTarjetaHex = request.ColorTarjetaHex.Trim().ToUpperInvariant(),
            Activo = true,
            FechaCreacionUtc = ahora,
            FechaActualizacionUtc = ahora
        };

        db.Usuarios.Add(entity);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await db.Entry(entity).Reference(u => u.Sucursal).LoadAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok(MapDto(entity));
    }

    public async Task<Result<UsuarioDto>> ActualizarUsuarioAsync(
        ActualizarUsuarioRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var usuario = await db.Usuarios
            .Include(u => u.Sucursal)
            .FirstOrDefaultAsync(u => u.UsuarioId == request.UsuarioId, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null)
            return Result.Fail<UsuarioDto>(ErrorCodes.NotFound, "Usuario no encontrado.");

        var authResult = await _adminPinVerifier
            .VerificarAutorizacionAdminAsync(usuario.NegocioId, request.PinAutorizacionAdmin, cancellationToken)
            .ConfigureAwait(false);

        if (authResult.IsFailure)
            return Result.Fail<UsuarioDto>(authResult.ErrorCode!, authResult.ErrorMessage!);

        var rol = request.RolCodigo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (rol is not (RolesConstants.Admin or RolesConstants.Vendedor))
            return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "El rol debe ser ADMIN o VENDEDOR.");

        if (usuario.EsAdministradorPrincipal && rol != RolesConstants.Admin)
            return Result.Fail<UsuarioDto>(ErrorCodes.Forbidden, "No se puede cambiar el rol del Administrador principal.");

        if (string.IsNullOrWhiteSpace(request.NombreMostrar) || request.NombreMostrar.Trim().Length < 2)
            return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "El nombre para mostrar es obligatorio.");

        if (!_passwordHasher.IsValidHexColor(request.ColorTarjetaHex))
            return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "El color de tarjeta debe tener formato #RRGGBB.");

        if (rol == RolesConstants.Vendedor && !request.SucursalId.HasValue)
            return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "Un Vendedor debe estar asignado a una sucursal.");

        string? correoNormalizado = null;
        if (!string.IsNullOrWhiteSpace(request.Correo))
        {
            if (!_passwordHasher.IsValidEmail(request.Correo))
                return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "El formato del correo electrónico no es válido.");

            correoNormalizado = request.Correo.Trim().ToLowerInvariant();
            var correoDuplicado = await db.Usuarios
                .AnyAsync(u => u.Correo == correoNormalizado && u.UsuarioId != usuario.UsuarioId, cancellationToken)
                .ConfigureAwait(false);

            if (correoDuplicado)
                return Result.Fail<UsuarioDto>(ErrorCodes.Conflict, "Ya existe otro usuario con ese correo electrónico.");
        }

        if (rol == RolesConstants.Admin)
        {
            if (correoNormalizado is null)
                return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "Un Administrador requiere correo electrónico.");

            if (string.IsNullOrWhiteSpace(usuario.PasswordHash) && string.IsNullOrWhiteSpace(request.NuevoPassword))
                return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "Debes asignar una contraseña segura para promover al usuario a Administrador.");
        }

        if (!string.IsNullOrWhiteSpace(request.NuevoPassword))
        {
            if (!_passwordHasher.IsValidPasswordStrength(request.NuevoPassword))
                return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "La contraseña debe tener al menos 8 caracteres con letras y números.");

            usuario.PasswordHash = _passwordHasher.HashPassword(request.NuevoPassword);
        }

        if (!string.IsNullOrWhiteSpace(request.NuevoPin))
        {
            if (!_passwordHasher.IsValidPinFormat(request.NuevoPin))
                return Result.Fail<UsuarioDto>(ErrorCodes.ValidationError, "El PIN debe contener entre 4 y 8 dígitos numéricos.");

            usuario.PinHash = _passwordHasher.HashPin(request.NuevoPin);
            usuario.PinLongitud = (byte)request.NuevoPin.Length;
        }

        usuario.SucursalId = request.SucursalId;
        usuario.RolCodigo = rol;
        usuario.NombreMostrar = request.NombreMostrar.Trim();
        usuario.Correo = correoNormalizado;
        usuario.ColorTarjetaHex = request.ColorTarjetaHex.Trim().ToUpperInvariant();
        usuario.FechaActualizacionUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await db.Entry(usuario).Reference(u => u.Sucursal).LoadAsync(cancellationToken).ConfigureAwait(false);

        return Result.Ok(MapDto(usuario));
    }

    public async Task<Result> CambiarEstadoUsuarioAsync(
        int usuarioId,
        bool activo,
        string? pinAutorizacionAdmin = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var usuario = await db.Usuarios
            .FirstOrDefaultAsync(u => u.UsuarioId == usuarioId, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null)
            return Result.Fail(ErrorCodes.NotFound, "Usuario no encontrado.");

        var authResult = await _adminPinVerifier
            .VerificarAutorizacionAdminAsync(usuario.NegocioId, pinAutorizacionAdmin, cancellationToken)
            .ConfigureAwait(false);

        if (authResult.IsFailure)
            return Result.Fail(authResult.ErrorCode!, authResult.ErrorMessage!);

        if (!activo && usuario.EsAdministradorPrincipal)
            return Result.Fail(ErrorCodes.Forbidden, "No es posible desactivar al Administrador principal del negocio.");

        if (!activo && _sessionContext.UsuarioId == usuarioId)
            return Result.Fail(ErrorCodes.Forbidden, "No puedes desactivar tu propia cuenta mientras tienes la sesión iniciada.");

        usuario.Activo = activo;
        usuario.FechaActualizacionUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok();
    }

    private static UsuarioDto MapDto(Usuarios u) => new(
        u.UsuarioId,
        u.SyncId,
        u.NegocioId,
        u.SucursalId,
        u.Sucursal?.Nombre,
        u.RolCodigo,
        u.NombreMostrar,
        u.Correo,
        u.PinLongitud,
        u.EsAdministradorPrincipal,
        u.ColorTarjetaHex,
        u.Activo,
        u.UltimoAccesoUtc,
        u.FechaCreacionUtc);
}
