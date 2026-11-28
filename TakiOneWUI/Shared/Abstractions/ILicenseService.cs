using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Shared.Abstractions;

public sealed record LicenseStatusDto(
    string? ClaveLicencia,
    string PlanTipo,
    string Estado,
    bool EsValida,
    short MaxSucursales,
    short MaxCajas,
    DateTime? FechaVencimientoUtc,
    string Mensaje);

public interface ILicenseService
{
    Task<Result<LicenseStatusDto>> ValidarLicenciaAsync(int negocioId, CancellationToken cancellationToken = default);

    Task<Result<LicenseStatusDto>> ActivarLicenciaAsync(int negocioId, string claveLicencia, CancellationToken cancellationToken = default);

    string ObtenerHuellaHardware();
}
