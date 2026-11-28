using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Auth.Security;

/// <summary>
/// Verifica permisos de Administrador en sesión activa o mediante autorización explícita por PIN de un Administrador.
/// </summary>
public sealed class AdminPinVerifier
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ISessionContext _sessionContext;

    public AdminPinVerifier(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        IPasswordHasher passwordHasher,
        ISessionContext sessionContext)
    {
        _dbFactory = dbFactory;
        _passwordHasher = passwordHasher;
        _sessionContext = sessionContext;
    }

    /// <summary>
    /// Autoriza una operación sensible: si el usuario actual es ADMIN activo, autoriza directo;
    /// de lo contrario exige y valida el PIN de un ADMIN activo del mismo negocio.
    /// </summary>
    public async Task<Result<int>> VerificarAutorizacionAdminAsync(
        int negocioId,
        string? pinAutorizacionAdmin = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        if (_sessionContext.EstaAutenticado &&
            _sessionContext.EsAdministrador &&
            _sessionContext.UsuarioId.HasValue)
        {
            var currentAdmin = await db.Usuarios
                .AsNoTracking()
                .Where(u => u.UsuarioId == _sessionContext.UsuarioId.Value
                    && u.NegocioId == negocioId
                    && u.Activo
                    && u.RolCodigo == RolesConstants.Admin)
                .Select(u => (int?)u.UsuarioId)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            if (currentAdmin.HasValue)
                return Result.Ok(currentAdmin.Value);
        }

        if (string.IsNullOrWhiteSpace(pinAutorizacionAdmin))
        {
            return Result.Fail<int>(
                ErrorCodes.Forbidden,
                "Esta operación requiere autorización de un Administrador (PIN de administrador).");
        }

        return await VerificarPinAdminExplicitoAsync(negocioId, pinAutorizacionAdmin, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Valida explícitamente que el PIN corresponda a algún Administrador activo del negocio.
    /// </summary>
    public async Task<Result<int>> VerificarPinAdminExplicitoAsync(
        int negocioId,
        string pinAdmin,
        CancellationToken cancellationToken = default)
    {
        if (!_passwordHasher.IsValidPinFormat(pinAdmin))
        {
            return Result.Fail<int>(
                ErrorCodes.InvalidCredentials,
                "El PIN de administrador debe tener entre 4 y 8 dígitos numéricos.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var admins = await db.Usuarios
            .AsNoTracking()
            .Where(u => u.NegocioId == negocioId && u.Activo && u.RolCodigo == RolesConstants.Admin)
            .Select(u => new { u.UsuarioId, u.PinHash })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var admin in admins)
        {
            if (_passwordHasher.VerifyPin(pinAdmin, admin.PinHash))
            {
                return Result.Ok(admin.UsuarioId);
            }
        }

        return Result.Fail<int>(
            ErrorCodes.InvalidCredentials,
            "PIN de administrador inválido.");
    }
}
