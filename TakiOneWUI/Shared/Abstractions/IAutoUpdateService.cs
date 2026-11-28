using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Shared.Abstractions;

public sealed record UpdateCheckResult(
    bool HayActualizacionDisponible,
    string VersionActual,
    string? VersionDisponible,
    string? UrlDescarga,
    string? Notas);

public interface IAutoUpdateService
{
    Task<Result<UpdateCheckResult>> VerificarActualizacionAsync(
        string? manifestUrl = null,
        CancellationToken cancellationToken = default);
}
