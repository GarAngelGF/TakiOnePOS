using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Security;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Auth.Services;

/// <summary>
/// Autenticación dual del POS:
/// 1) Acceso diario táctil en 2 pasos (selección de tarjeta de usuario + PIN de 4-8 dígitos).
/// 2) Inicio de sesión directo por correo y contraseña de Administrador (unificado con app móvil).
/// </summary>
public sealed class AuthService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ISessionContext _sessionContext;
    private readonly CorteCajaService? _corteCajaService;

    public AuthService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        IPasswordHasher passwordHasher,
        ISessionContext sessionContext,
        CorteCajaService? corteCajaService = null)
    {
        _dbFactory = dbFactory;
        _passwordHasher = passwordHasher;
        _sessionContext = sessionContext;
        _corteCajaService = corteCajaService;
    }

    /// <summary>
    /// Paso 1 del acceso táctil diario: devuelve las tarjetas activas para selección rápida.
    /// </summary>
    public async Task<Result<IReadOnlyList<UsuarioTarjetaDto>>> ObtenerTarjetasUsuariosAsync(
        int? negocioId = null,
        int? sucursalId = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var targetNegocioId = negocioId ?? _sessionContext.NegocioId;
        if (!targetNegocioId.HasValue)
        {
            targetNegocioId = await db.Negocios
                .AsNoTracking()
                .Where(n => n.Activo && n.ConfiguracionInicialCompleta)
                .OrderBy(n => n.NegocioId)
                .Select(n => (int?)n.NegocioId)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        if (!targetNegocioId.HasValue)
        {
            return Result.Fail<IReadOnlyList<UsuarioTarjetaDto>>(
                ErrorCodes.SetupRequired,
                "Aún no se ha realizado la configuración inicial del negocio.");
        }

        var query = db.Usuarios
            .AsNoTracking()
            .Where(u => u.NegocioId == targetNegocioId.Value && u.Activo);

        if (sucursalId.HasValue)
        {
            // Los administradores globales (SucursalId == null) también aparecen en cualquier sucursal
            query = query.Where(u => u.SucursalId == null || u.SucursalId == sucursalId.Value);
        }

        var tarjetas = await query
            .OrderByDescending(u => u.EsAdministradorPrincipal)
            .ThenBy(u => u.RolCodigo)
            .ThenBy(u => u.NombreMostrar)
            .Select(u => new UsuarioTarjetaDto(
                u.UsuarioId,
                u.NombreMostrar,
                u.RolCodigo,
                u.ColorTarjetaHex,
                u.PinLongitud,
                u.EsAdministradorPrincipal,
                u.SucursalId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<UsuarioTarjetaDto>>(tarjetas);
    }

    /// <summary>
    /// Paso 2 del acceso táctil diario: autentica al usuario seleccionado con su PIN numérico (4-8 dígitos).
    /// </summary>
    public async Task<Result<LoginResponseDto>> IniciarSesionConPinAsync(
        PinLoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.UsuarioId <= 0)
            return Result.Fail<LoginResponseDto>(ErrorCodes.ValidationError, "Selecciona un usuario válido.");

        if (!_passwordHasher.IsValidPinFormat(request.Pin))
            return Result.Fail<LoginResponseDto>(ErrorCodes.InvalidCredentials, "El PIN debe contener entre 4 y 8 dígitos numéricos.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var usuario = await db.Usuarios
            .Include(u => u.Negocio)
            .Include(u => u.Sucursal)
            .FirstOrDefaultAsync(u => u.UsuarioId == request.UsuarioId, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null)
            return Result.Fail<LoginResponseDto>(ErrorCodes.InvalidCredentials, "Usuario o PIN incorrectos.");

        if (!usuario.Activo || !usuario.Negocio.Activo)
            return Result.Fail<LoginResponseDto>(ErrorCodes.InactiveAccount, "La cuenta se encuentra desactivada.");

        if (!_passwordHasher.VerifyPin(request.Pin, usuario.PinHash))
            return Result.Fail<LoginResponseDto>(ErrorCodes.InvalidCredentials, "PIN incorrecto.");

        return await CompletarLoginAsync(db, usuario, request.CajaId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Inicio de sesión directo con correo electrónico y contraseña (Administrador).
    /// Disponible en la pantalla inicial y alineado con la futura app móvil administrativa.
    /// </summary>
    public async Task<Result<LoginResponseDto>> IniciarSesionConCorreoAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!_passwordHasher.IsValidEmail(request.Correo))
            return Result.Fail<LoginResponseDto>(ErrorCodes.ValidationError, "Ingresa un correo electrónico válido.");

        if (string.IsNullOrWhiteSpace(request.Password))
            return Result.Fail<LoginResponseDto>(ErrorCodes.ValidationError, "Ingresa la contraseña.");

        var correoNormalizado = request.Correo.Trim().ToLowerInvariant();

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var usuario = await db.Usuarios
            .Include(u => u.Negocio)
            .Include(u => u.Sucursal)
            .FirstOrDefaultAsync(u => u.Correo == correoNormalizado, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null || string.IsNullOrWhiteSpace(usuario.PasswordHash))
            return Result.Fail<LoginResponseDto>(ErrorCodes.InvalidCredentials, "Correo electrónico o contraseña incorrectos.");

        if (!usuario.Activo || !usuario.Negocio.Activo)
            return Result.Fail<LoginResponseDto>(ErrorCodes.InactiveAccount, "La cuenta se encuentra desactivada.");

        if (!string.Equals(usuario.RolCodigo, RolesConstants.Admin, StringComparison.OrdinalIgnoreCase))
            return Result.Fail<LoginResponseDto>(ErrorCodes.Forbidden, "El acceso con correo y contraseña está reservado para el rol Administrador.");

        if (!_passwordHasher.VerifyPassword(request.Password, usuario.PasswordHash))
            return Result.Fail<LoginResponseDto>(ErrorCodes.InvalidCredentials, "Correo electrónico o contraseña incorrectos.");

        return await CompletarLoginAsync(db, usuario, request.CajaId, cancellationToken).ConfigureAwait(false);
    }

    public void CerrarSesionUsuario()
    {
        _sessionContext.ClearUsuario();
    }

    public async Task<Result> CambiarPinAsync(
        CambiarPinRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!_passwordHasher.IsValidPinFormat(request.NuevoPin))
            return Result.Fail(ErrorCodes.ValidationError, "El nuevo PIN debe contener entre 4 y 8 dígitos numéricos.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var usuario = await db.Usuarios
            .FirstOrDefaultAsync(u => u.UsuarioId == request.UsuarioId && u.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null)
            return Result.Fail(ErrorCodes.NotFound, "Usuario no encontrado o inactivo.");

        if (!_passwordHasher.VerifyPin(request.PinActual, usuario.PinHash))
            return Result.Fail(ErrorCodes.InvalidCredentials, "El PIN actual es incorrecto.");

        usuario.PinHash = _passwordHasher.HashPin(request.NuevoPin);
        usuario.PinLongitud = (byte)request.NuevoPin.Length;
        usuario.FechaActualizacionUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok();
    }

    public async Task<Result> CambiarPasswordAdminAsync(
        CambiarPasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!_passwordHasher.IsValidPasswordStrength(request.NuevoPassword))
            return Result.Fail(ErrorCodes.ValidationError, "La nueva contraseña debe tener al menos 8 caracteres, incluyendo letras y números.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var usuario = await db.Usuarios
            .FirstOrDefaultAsync(u => u.UsuarioId == request.UsuarioId && u.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null)
            return Result.Fail(ErrorCodes.NotFound, "Usuario no encontrado o inactivo.");

        if (!string.Equals(usuario.RolCodigo, RolesConstants.Admin, StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(usuario.PasswordHash))
        {
            return Result.Fail(ErrorCodes.Forbidden, "Solo los usuarios con rol Administrador gestionan contraseña.");
        }

        if (!_passwordHasher.VerifyPassword(request.PasswordActual, usuario.PasswordHash))
            return Result.Fail(ErrorCodes.InvalidCredentials, "La contraseña actual es incorrecta.");

        usuario.PasswordHash = _passwordHasher.HashPassword(request.NuevoPassword);
        usuario.FechaActualizacionUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok();
    }

    private async Task<Result<LoginResponseDto>> CompletarLoginAsync(
        TakiOneDbContext db,
        Usuarios usuario,
        int? cajaIdSolicitada,
        CancellationToken cancellationToken)
    {
        // Resolver sucursal activa
        var sucursal = usuario.Sucursal is { Activo: true }
            ? usuario.Sucursal
            : await db.Sucursales
                .AsNoTracking()
                .Where(s => s.NegocioId == usuario.NegocioId && s.Activo)
                .OrderBy(s => s.SucursalId)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

        if (sucursal is null)
            return Result.Fail<LoginResponseDto>(ErrorCodes.NotFound, "No existe una sucursal activa configurada para este negocio.");

        // Resolver caja local (explícita -> en contexto -> por nombre de equipo -> primera activa)
        Cajas? caja = null;
        var targetCajaId = cajaIdSolicitada ?? _sessionContext.CajaId;
        if (targetCajaId.HasValue)
        {
            caja = await db.Cajas
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.CajaId == targetCajaId.Value && c.SucursalId == sucursal.SucursalId && c.Activo, cancellationToken)
                .ConfigureAwait(false);
        }

        if (caja is null)
        {
            var machineName = Environment.MachineName;
            caja = await db.Cajas
                .AsNoTracking()
                .Where(c => c.SucursalId == sucursal.SucursalId && c.Activo)
                .OrderByDescending(c => c.NombreEquipoWindows == machineName)
                .ThenBy(c => c.CajaId)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        if (caja is null)
            return Result.Fail<LoginResponseDto>(ErrorCodes.NotFound, "No existe una estación de caja activa configurada en la sucursal.");

        var ahora = DateTime.UtcNow;
        usuario.UltimoAccesoUtc = ahora;
        usuario.FechaActualizacionUtc = ahora;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _sessionContext.SetTerminalContext(
            usuario.NegocioId,
            usuario.Negocio.NombreComercial,
            sucursal.SucursalId,
            sucursal.Nombre,
            caja.CajaId,
            caja.NombreCaja);

        _sessionContext.SetTouchLayoutConfig(
            caja.TecladoVirtualModo,
            caja.MostrarPadNumericoPos,
            caja.MostrarCuadriculaRapidaPos,
            caja.ColumnasCuadriculaPos);

        _sessionContext.SetNegocioPoliticas(
            usuario.Negocio.PermitirAperturaCajonSinVenta,
            usuario.Negocio.ModoRedondeoPrecio);

        _sessionContext.SetUsuario(
            usuario.UsuarioId,
            usuario.NombreMostrar,
            usuario.RolCodigo,
            usuario.EsAdministradorPrincipal);

        // Corte automático por cambio de día: cierra días calendario locales anteriores sin corte
        // y deja el día actual limpio en $0.00 sin abrir físicamente el cajón.
        if (_corteCajaService is not null)
        {
            _ = await _corteCajaService
                .EjecutarCorteAutomaticoPorCambioDiaAsync(caja.CajaId, usuario.UsuarioId, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        var usuarioDto = new UsuarioDto(
            usuario.UsuarioId,
            usuario.SyncId,
            usuario.NegocioId,
            usuario.SucursalId,
            sucursal.Nombre,
            usuario.RolCodigo,
            usuario.NombreMostrar,
            usuario.Correo,
            usuario.PinLongitud,
            usuario.EsAdministradorPrincipal,
            usuario.ColorTarjetaHex,
            usuario.Activo,
            usuario.UltimoAccesoUtc,
            usuario.FechaCreacionUtc);

        return Result.Ok(new LoginResponseDto(
            usuarioDto,
            usuario.NegocioId,
            usuario.Negocio.NombreComercial,
            sucursal.SucursalId,
            sucursal.Nombre,
            caja.CajaId,
            caja.NombreCaja,
            caja.TecladoVirtualModo));
    }
}
