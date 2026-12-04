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
/// Gestión de cajas (impresora térmica, cajón, teclado virtual integrado y cuadrícula táctil),
/// sucursales y parámetros del negocio.
/// </summary>
public sealed class CajaConfigService
{
    private static readonly HashSet<string> ModosImpresoraValidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "SPOOLER", "ESCPOS_USB", "ESCPOS_SERIAL", "ESCPOS_TCP"
    };

    private static readonly HashSet<string> ModosTecladoValidos = new(StringComparer.OrdinalIgnoreCase)
    {
        EstadosConstants.TecladoVirtual.Completo,
        EstadosConstants.TecladoVirtual.SoloNumerico,
        EstadosConstants.TecladoVirtual.Desactivado
    };

    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly AdminPinVerifier _adminPinVerifier;
    private readonly ISessionContext _sessionContext;

    public CajaConfigService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        AdminPinVerifier adminPinVerifier,
        ISessionContext sessionContext)
    {
        _dbFactory = dbFactory;
        _adminPinVerifier = adminPinVerifier;
        _sessionContext = sessionContext;
    }

    public static Result<string> ValidarTecladoVirtualModo(string? modo)
    {
        var norm = modo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!ModosTecladoValidos.Contains(norm))
            return Result.Fail<string>(ErrorCodes.ValidationError, "TecladoVirtualModo debe ser COMPLETO, SOLO_NUMERICO o DESACTIVADO.");
        return Result.Ok(norm);
    }

    public static string SiguienteModoTeclado(string? modoActual) =>
        modoActual?.Trim().ToUpperInvariant() switch
        {
            EstadosConstants.TecladoVirtual.Completo => EstadosConstants.TecladoVirtual.SoloNumerico,
            EstadosConstants.TecladoVirtual.SoloNumerico => EstadosConstants.TecladoVirtual.Desactivado,
            _ => EstadosConstants.TecladoVirtual.Completo
        };

    public async Task<Result<CajaConfigDto>> ObtenerCajaLocalAsync(
        int sucursalId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var machineName = Environment.MachineName;

        var caja = await db.Cajas
            .AsNoTracking()
            .Where(c => c.SucursalId == sucursalId && c.Activo)
            .OrderByDescending(c => c.NombreEquipoWindows == machineName)
            .ThenBy(c => c.CajaId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (caja is null)
            return Result.Fail<CajaConfigDto>(ErrorCodes.NotFound, "No se encontró una caja activa para la sucursal.");

        return Result.Ok(MapCaja(caja));
    }

    public async Task<Result<CajaConfigDto>> CambiarModoTecladoRapidoAsync(
        int cajaId,
        string nuevoModo,
        CancellationToken cancellationToken = default)
    {
        var modoVal = ValidarTecladoVirtualModo(nuevoModo);
        if (modoVal.IsFailure)
            return Result.Fail<CajaConfigDto>(modoVal.ErrorCode!, modoVal.ErrorMessage!);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await db.Cajas.FirstOrDefaultAsync(c => c.CajaId == cajaId, cancellationToken).ConfigureAwait(false);
        if (entity is null)
            return Result.Fail<CajaConfigDto>(ErrorCodes.NotFound, "Caja no encontrada.");

        entity.TecladoVirtualModo = modoVal.Value!;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (_sessionContext.CajaId == entity.CajaId)
        {
            _sessionContext.SetTouchLayoutConfig(
                entity.TecladoVirtualModo,
                entity.MostrarPadNumericoPos,
                entity.MostrarCuadriculaRapidaPos,
                entity.ColumnasCuadriculaPos);
        }

        return Result.Ok(MapCaja(entity));
    }

    public async Task<Result<IReadOnlyList<CajaConfigDto>>> ListarCajasAsync(
        int sucursalId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var cajas = await db.Cajas
            .AsNoTracking()
            .Where(c => c.SucursalId == sucursalId)
            .OrderBy(c => c.NombreCaja)
            .Select(c => new CajaConfigDto(
                c.CajaId,
                c.SucursalId,
                c.NombreCaja,
                c.NombreEquipoWindows,
                c.ImpresoraNombre,
                c.ImpresoraModo,
                c.ImpresoraPuertoOIp,
                c.AnchoPapelMm,
                c.ComandoAbrirCajonHex,
                c.ImprimirTicketAutomatico,
                c.Activo,
                c.TecladoVirtualModo,
                c.MostrarPadNumericoPos,
                c.MostrarCuadriculaRapidaPos,
                c.ColumnasCuadriculaPos))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<CajaConfigDto>>(cajas);
    }

    public async Task<Result<CajaConfigDto>> GuardarCajaAsync(
        CajaConfigDto dto,
        string? pinAutorizacionAdmin = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dto.NombreCaja))
            return Result.Fail<CajaConfigDto>(ErrorCodes.ValidationError, "El nombre de la caja es obligatorio.");

        if (dto.AnchoPapelMm is not (58 or 80))
            return Result.Fail<CajaConfigDto>(ErrorCodes.ValidationError, "El ancho de papel permitido es 58 mm u 80 mm.");

        var modo = dto.ImpresoraModo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!ModosImpresoraValidos.Contains(modo))
            return Result.Fail<CajaConfigDto>(ErrorCodes.ValidationError, "Modo de impresora no soportado.");

        var tecladoModo = ValidarTecladoVirtualModo(dto.TecladoVirtualModo);
        if (tecladoModo.IsFailure)
            return Result.Fail<CajaConfigDto>(tecladoModo.ErrorCode!, tecladoModo.ErrorMessage!);

        if (dto.ColumnasCuadriculaPos is < 3 or > 10)
            return Result.Fail<CajaConfigDto>(ErrorCodes.ValidationError, "Las columnas de cuadrícula deben estar entre 3 y 10.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var sucursal = await db.Sucursales
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SucursalId == dto.SucursalId, cancellationToken)
            .ConfigureAwait(false);

        if (sucursal is null)
            return Result.Fail<CajaConfigDto>(ErrorCodes.NotFound, "Sucursal no encontrada.");

        var auth = await _adminPinVerifier
            .VerificarAutorizacionAdminAsync(sucursal.NegocioId, pinAutorizacionAdmin, cancellationToken)
            .ConfigureAwait(false);
        if (auth.IsFailure)
            return Result.Fail<CajaConfigDto>(auth.ErrorCode!, auth.ErrorMessage!);

        var nombreCaja = dto.NombreCaja.Trim();
        var duplicada = await db.Cajas
            .AnyAsync(c => c.SucursalId == dto.SucursalId && c.NombreCaja == nombreCaja && c.CajaId != dto.CajaId, cancellationToken)
            .ConfigureAwait(false);

        if (duplicada)
            return Result.Fail<CajaConfigDto>(ErrorCodes.Conflict, "Ya existe una caja con ese nombre en la sucursal.");

        Cajas entity;
        if (dto.CajaId <= 0)
        {
            entity = new Cajas
            {
                SyncId = Guid.NewGuid(),
                SucursalId = dto.SucursalId
            };
            db.Cajas.Add(entity);
        }
        else
        {
            var existing = await db.Cajas.FirstOrDefaultAsync(c => c.CajaId == dto.CajaId, cancellationToken).ConfigureAwait(false);
            if (existing is null)
                return Result.Fail<CajaConfigDto>(ErrorCodes.NotFound, "Caja no encontrada.");
            entity = existing;
        }

        entity.NombreCaja = nombreCaja;
        entity.NombreEquipoWindows = string.IsNullOrWhiteSpace(dto.NombreEquipoWindows) ? null : dto.NombreEquipoWindows.Trim();
        entity.ImpresoraNombre = string.IsNullOrWhiteSpace(dto.ImpresoraNombre) ? null : dto.ImpresoraNombre.Trim();
        entity.ImpresoraModo = modo;
        entity.ImpresoraPuertoOIp = string.IsNullOrWhiteSpace(dto.ImpresoraPuertoOIp) ? null : dto.ImpresoraPuertoOIp.Trim();
        entity.AnchoPapelMm = dto.AnchoPapelMm;
        // Comando general estándar de apertura de cajón (no configurable manualmente por estación)
        entity.ComandoAbrirCajonHex = "1B700019FA";
        entity.ImprimirTicketAutomatico = dto.ImprimirTicketAutomatico;
        entity.TecladoVirtualModo = tecladoModo.Value!;
        entity.MostrarPadNumericoPos = dto.MostrarPadNumericoPos;
        entity.MostrarCuadriculaRapidaPos = dto.MostrarCuadriculaRapidaPos;
        entity.ColumnasCuadriculaPos = dto.ColumnasCuadriculaPos;
        entity.Activo = dto.Activo;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (_sessionContext.CajaId == entity.CajaId)
        {
            _sessionContext.SetTouchLayoutConfig(
                entity.TecladoVirtualModo,
                entity.MostrarPadNumericoPos,
                entity.MostrarCuadriculaRapidaPos,
                entity.ColumnasCuadriculaPos);
        }

        return Result.Ok(MapCaja(entity));
    }

    public async Task<Result<IReadOnlyList<SucursalDto>>> ListarSucursalesAsync(
        int negocioId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var sucursales = await db.Sucursales
            .AsNoTracking()
            .Where(s => s.NegocioId == negocioId)
            .OrderBy(s => s.Nombre)
            .Select(s => new SucursalDto(
                s.SucursalId,
                s.NegocioId,
                s.CodigoSucursal,
                s.Nombre,
                s.Direccion,
                s.Telefono,
                s.MensajeTicketPie,
                s.Activo))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<SucursalDto>>(sucursales);
    }

    public async Task<Result<NegocioConfigDto>> ObtenerNegocioAsync(
        int negocioId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var negocio = await db.Negocios
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.NegocioId == negocioId, cancellationToken)
            .ConfigureAwait(false);

        if (negocio is null)
            return Result.Fail<NegocioConfigDto>(ErrorCodes.NotFound, "Negocio no encontrado.");

        return Result.Ok(MapNegocio(negocio));
    }

    public static Result ValidarPermisoAdministradorPrincipal(bool usuarioActivoEnNegocio, bool esAdministradorPrincipal)
    {
        if (!usuarioActivoEnNegocio || !esAdministradorPrincipal)
        {
            return Result.Fail(
                ErrorCodes.Forbidden,
                "Esta configuración está reservada exclusivamente para el Administrador Principal.");
        }

        return Result.Ok();
    }

    public async Task<Result<NegocioConfigDto>> ActualizarConfiguracionAdminPrincipalAsync(
        int negocioId,
        int usuarioSolicitanteId,
        bool permitirAperturaCajonSinVenta,
        string? ticketEncabezadoTexto,
        string? ticketPieTexto,
        string? logoImagenRuta,
        bool incluirLogoEnTicket,
        CancellationToken cancellationToken = default)
    {
        if (negocioId <= 0 || usuarioSolicitanteId <= 0)
            return Result.Fail<NegocioConfigDto>(ErrorCodes.ValidationError, "Negocio y usuario solicitante son obligatorios.");

        var encabezado = string.IsNullOrWhiteSpace(ticketEncabezadoTexto) ? null : ticketEncabezadoTexto.Trim();
        var pie = string.IsNullOrWhiteSpace(ticketPieTexto) ? null : ticketPieTexto.Trim();
        var logo = string.IsNullOrWhiteSpace(logoImagenRuta) ? null : logoImagenRuta.Trim();

        if (encabezado is { Length: > 300 })
            return Result.Fail<NegocioConfigDto>(ErrorCodes.ValidationError, "El texto al principio del ticket no puede exceder 300 caracteres.");

        if (pie is { Length: > 300 })
            return Result.Fail<NegocioConfigDto>(ErrorCodes.ValidationError, "El texto al final del ticket no puede exceder 300 caracteres.");

        if (logo is { Length: > 300 })
            return Result.Fail<NegocioConfigDto>(ErrorCodes.ValidationError, "La ruta del logo no puede exceder 300 caracteres.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var usuario = await db.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(
                u => u.UsuarioId == usuarioSolicitanteId && u.NegocioId == negocioId && u.Activo,
                cancellationToken)
            .ConfigureAwait(false);

        var perm = ValidarPermisoAdministradorPrincipal(usuario is not null, usuario?.EsAdministradorPrincipal == true);
        if (perm.IsFailure)
            return Result.Fail<NegocioConfigDto>(perm.ErrorCode!, perm.ErrorMessage!);

        var negocio = await db.Negocios
            .FirstOrDefaultAsync(n => n.NegocioId == negocioId, cancellationToken)
            .ConfigureAwait(false);

        if (negocio is null)
            return Result.Fail<NegocioConfigDto>(ErrorCodes.NotFound, "Negocio no encontrado.");

        negocio.PermitirAperturaCajonSinVenta = permitirAperturaCajonSinVenta;
        negocio.TicketEncabezadoTexto = encabezado;
        negocio.TicketPieTexto = pie;
        negocio.LogoImagenRuta = logo;
        negocio.IncluirLogoEnTicket = incluirLogoEnTicket && !string.IsNullOrWhiteSpace(logo);
        negocio.FechaActualizacionUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (_sessionContext.NegocioId == negocio.NegocioId)
            _sessionContext.SetNegocioPoliticas(negocio.PermitirAperturaCajonSinVenta);

        return Result.Ok(MapNegocio(negocio));
    }

    public static Result<string> ValidarModoRedondeoPrecio(string? modo)
    {
        var trimmed = modo?.Trim() ?? string.Empty;
        if (string.Equals(trimmed, EstadosConstants.ModoRedondeoPrecio.SinRedondeo, StringComparison.OrdinalIgnoreCase))
            return Result.Ok(EstadosConstants.ModoRedondeoPrecio.SinRedondeo);
        if (string.Equals(trimmed, EstadosConstants.ModoRedondeoPrecio.RedondeoEntero30, StringComparison.OrdinalIgnoreCase))
            return Result.Ok(EstadosConstants.ModoRedondeoPrecio.RedondeoEntero30);
        if (string.Equals(trimmed, EstadosConstants.ModoRedondeoPrecio.RedondeoMedio50, StringComparison.OrdinalIgnoreCase))
            return Result.Ok(EstadosConstants.ModoRedondeoPrecio.RedondeoMedio50);

        return Result.Fail<string>(
            ErrorCodes.ValidationError,
            "ModoRedondeoPrecio debe ser SinRedondeo, RedondeoEntero30 o RedondeoMedio50.");
    }

    public async Task<Result<NegocioConfigDto>> ActualizarModoRedondeoPrecioAsync(
        int negocioId,
        string modoRedondeoPrecio,
        string? pinAutorizacionAdmin = null,
        CancellationToken cancellationToken = default)
    {
        var modoVal = ValidarModoRedondeoPrecio(modoRedondeoPrecio);
        if (modoVal.IsFailure)
            return Result.Fail<NegocioConfigDto>(modoVal.ErrorCode!, modoVal.ErrorMessage!);

        var auth = await _adminPinVerifier
            .VerificarAutorizacionAdminAsync(negocioId, pinAutorizacionAdmin, cancellationToken)
            .ConfigureAwait(false);
        if (auth.IsFailure)
            return Result.Fail<NegocioConfigDto>(auth.ErrorCode!, auth.ErrorMessage!);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var negocio = await db.Negocios
            .FirstOrDefaultAsync(n => n.NegocioId == negocioId, cancellationToken)
            .ConfigureAwait(false);

        if (negocio is null)
            return Result.Fail<NegocioConfigDto>(ErrorCodes.NotFound, "Negocio no encontrado.");

        negocio.ModoRedondeoPrecio = modoVal.Value!;
        negocio.FechaActualizacionUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (_sessionContext.NegocioId == negocio.NegocioId)
            _sessionContext.SetModoRedondeoPrecio(negocio.ModoRedondeoPrecio);

        return Result.Ok(MapNegocio(negocio));
    }

    public async Task<Result<NegocioConfigDto>> ActualizarNegocioAsync(
        NegocioConfigDto dto,
        string? pinAutorizacionAdmin = null,
        CancellationToken cancellationToken = default)
    {
        var auth = await _adminPinVerifier
            .VerificarAutorizacionAdminAsync(dto.NegocioId, pinAutorizacionAdmin, cancellationToken)
            .ConfigureAwait(false);
        if (auth.IsFailure)
            return Result.Fail<NegocioConfigDto>(auth.ErrorCode!, auth.ErrorMessage!);

        if (string.IsNullOrWhiteSpace(dto.NombreComercial) || dto.NombreComercial.Trim().Length < 2)
            return Result.Fail<NegocioConfigDto>(ErrorCodes.ValidationError, "El nombre comercial debe tener al menos 2 caracteres.");

        if (dto.MargenGananciaDefault < 0m || dto.MargenGananciaDefault > 1000m)
            return Result.Fail<NegocioConfigDto>(ErrorCodes.ValidationError, "El margen predeterminado debe estar entre 0 y 1000.");

        if (!string.IsNullOrWhiteSpace(dto.Rfc) && dto.Rfc.Trim().Length is not (12 or 13))
            return Result.Fail<NegocioConfigDto>(ErrorCodes.ValidationError, "El RFC debe tener 12 o 13 caracteres.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var negocio = await db.Negocios.FirstOrDefaultAsync(n => n.NegocioId == dto.NegocioId, cancellationToken).ConfigureAwait(false);
        if (negocio is null)
            return Result.Fail<NegocioConfigDto>(ErrorCodes.NotFound, "Negocio no encontrado.");

        negocio.NombreComercial = dto.NombreComercial.Trim();
        negocio.Giro = dto.Giro.Trim();
        negocio.Rfc = string.IsNullOrWhiteSpace(dto.Rfc) ? null : dto.Rfc.Trim().ToUpperInvariant();
        negocio.MargenGananciaDefault = dto.MargenGananciaDefault;
        negocio.FechaActualizacionUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Ok(MapNegocio(negocio));
    }

    private static NegocioConfigDto MapNegocio(Negocios n) => new(
        n.NegocioId,
        n.NombreComercial,
        n.Giro,
        n.Rfc,
        n.MargenGananciaDefault,
        n.ConfiguracionInicialCompleta,
        n.Activo,
        n.PermitirAperturaCajonSinVenta,
        n.TicketEncabezadoTexto,
        n.TicketPieTexto,
        n.LogoImagenRuta,
        n.IncluirLogoEnTicket,
        n.ModoRedondeoPrecio);

    private static CajaConfigDto MapCaja(Cajas c) => new(
        c.CajaId,
        c.SucursalId,
        c.NombreCaja,
        c.NombreEquipoWindows,
        c.ImpresoraNombre,
        c.ImpresoraModo,
        c.ImpresoraPuertoOIp,
        c.AnchoPapelMm,
        c.ComandoAbrirCajonHex,
        c.ImprimirTicketAutomatico,
        c.Activo,
        c.TecladoVirtualModo,
        c.MostrarPadNumericoPos,
        c.MostrarCuadriculaRapidaPos,
        c.ColumnasCuadriculaPos);
}
