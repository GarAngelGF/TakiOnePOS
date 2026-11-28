using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Shared.Abstractions;

public sealed record SyncEnvelope(
    Guid SyncId,
    int NegocioId,
    int? SucursalId,
    string Entidad,
    string Operacion,
    string PayloadJson,
    DateTime FechaCreacionUtc);

public interface ISyncService
{
    Task EncolarCambioAsync(SyncEnvelope envelope, CancellationToken cancellationToken = default);

    int ObtenerCantidadPendiente();

    Task<Result<int>> ProcesarColaPendienteAsync(CancellationToken cancellationToken = default);
}
