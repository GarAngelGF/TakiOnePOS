using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Infrastructure.Platform.Licensing;

/// <summary>
/// Gestión y validación de licencias sobre [core].[Licencias] preparada para planes y multisucursal.
/// </summary>
public sealed class LicenseService : ILicenseService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public LicenseService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public string ObtenerHuellaHardware()
    {
        var raw = $"{Environment.MachineName}|{Environment.UserDomainName}|{Environment.OSVersion.VersionString}|{Environment.ProcessorCount}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }

    public async Task<Result<LicenseStatusDto>> ValidarLicenciaAsync(
        int negocioId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var licencia = await db.Licencias
            .Where(l => l.NegocioId == negocioId)
            .OrderByDescending(l => l.Estado == EstadosConstants.Licencia.Activa)
            .ThenByDescending(l => l.FechaVencimientoUtc)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (licencia is null)
        {
            return Result.Ok(new LicenseStatusDto(
                ClaveLicencia: null,
                PlanTipo: "TRIAL",
                Estado: EstadosConstants.Licencia.Pendiente,
                EsValida: true,
                MaxSucursales: 1,
                MaxCajas: 1,
                FechaVencimientoUtc: null,
                Mensaje: "Modo evaluación / sin clave de licencia registrada."));
        }

        var ahora = DateTime.UtcNow;
        var vencida = licencia.FechaVencimientoUtc.HasValue && licencia.FechaVencimientoUtc.Value < ahora;
        if (vencida && licencia.Estado == EstadosConstants.Licencia.Activa)
        {
            licencia.Estado = EstadosConstants.Licencia.Vencida;
        }

        licencia.UltimaValidacionUtc = ahora;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var esValida = licencia.Estado == EstadosConstants.Licencia.Activa && !vencida;
        var mensaje = esValida
            ? $"Licencia {licencia.PlanTipo} activa."
            : $"Licencia en estado {licencia.Estado}.";

        return Result.Ok(new LicenseStatusDto(
            licencia.ClaveLicencia,
            licencia.PlanTipo,
            licencia.Estado,
            esValida,
            licencia.MaxSucursales,
            licencia.MaxCajas,
            licencia.FechaVencimientoUtc,
            mensaje));
    }

    public async Task<Result<LicenseStatusDto>> ActivarLicenciaAsync(
        int negocioId,
        string claveLicencia,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(claveLicencia))
            return Result.Fail<LicenseStatusDto>(ErrorCodes.ValidationError, "Ingresa una clave de licencia válida.");

        var clave = claveLicencia.Trim().ToUpperInvariant();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var licencia = await db.Licencias
            .FirstOrDefaultAsync(l => l.ClaveLicencia == clave && l.NegocioId == negocioId, cancellationToken)
            .ConfigureAwait(false);

        if (licencia is null)
            return Result.Fail<LicenseStatusDto>(ErrorCodes.LicenseInvalid, "Clave de licencia no encontrada para este negocio.");

        if (licencia.Estado is EstadosConstants.Licencia.Revocada or EstadosConstants.Licencia.Suspendida)
            return Result.Fail<LicenseStatusDto>(ErrorCodes.LicenseInvalid, $"La licencia está en estado {licencia.Estado}.");

        var ahora = DateTime.UtcNow;
        licencia.Estado = EstadosConstants.Licencia.Activa;
        licencia.HuellaHardware = ObtenerHuellaHardware();
        licencia.FechaActivacionUtc ??= ahora;
        licencia.UltimaValidacionUtc = ahora;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Ok(new LicenseStatusDto(
            licencia.ClaveLicencia,
            licencia.PlanTipo,
            licencia.Estado,
            true,
            licencia.MaxSucursales,
            licencia.MaxCajas,
            licencia.FechaVencimientoUtc,
            "Licencia activada correctamente."));
    }
}
