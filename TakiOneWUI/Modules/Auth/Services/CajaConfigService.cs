using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Security;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Auth.Services;

/// <summary>
/// Gestión de cajas (configuración local de impresora térmica y cajón), sucursales y parámetros del negocio.
/// </summary>
public sealed class CajaConfigService
{
    private static readonly HashSet<string> ModosImpresoraValidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "SPOOLER", "ESCPOS_USB", "ESCPOS_SERIAL", "ESCPOS_TCP"
    };

    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly AdminPinVerifier _adminPinVerifier;

    public CajaConfigService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        AdminPinVerifier adminPinVerifier)
    {
        _dbFactory = dbFactory;
        _adminPinVerifier = adminPinVerifier;
    }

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
                c.Activo))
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
        entity.ComandoAbrirCajonHex = string.IsNullOrWhiteSpace(dto.ComandoAbrirCajonHex) ? "1B700019FA" : dto.ComandoAbrirCajonHex.Trim().ToUpperInvariant();
        entity.ImprimirTicketAutomatico = dto.ImprimirTicketAutomatico;
        entity.Activo = dto.Activo;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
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

        return Result.Ok(new NegocioConfigDto(
            negocio.NegocioId,
            negocio.NombreComercial,
            negocio.Giro,
            negocio.Rfc,
            negocio.MargenGananciaDefault,
            negocio.ConfiguracionInicialCompleta,
            negocio.Activo));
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

        return Result.Ok(new NegocioConfigDto(
            negocio.NegocioId,
            negocio.NombreComercial,
            negocio.Giro,
            negocio.Rfc,
            negocio.MargenGananciaDefault,
            negocio.ConfiguracionInicialCompleta,
            negocio.Activo));
    }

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
        c.Activo);
}
