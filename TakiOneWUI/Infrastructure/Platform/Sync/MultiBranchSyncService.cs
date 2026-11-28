using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Infrastructure.Platform.Sync;

/// <summary>
/// Cola base offline-first para sincronización multisucursal mediante SyncId,
/// lista para conectar el endpoint cloud de la futura aplicación móvil del Administrador.
/// </summary>
public sealed class MultiBranchSyncService : ISyncService
{
    private readonly ConcurrentQueue<SyncQueueItem> _queue = new();
    private readonly ILogger<MultiBranchSyncService>? _logger;

    public MultiBranchSyncService(ILogger<MultiBranchSyncService>? logger = null)
    {
        _logger = logger;
    }

    public Task EncolarCambioAsync(SyncEnvelope envelope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        _queue.Enqueue(new SyncQueueItem(envelope));
        return Task.CompletedTask;
    }

    public int ObtenerCantidadPendiente() => _queue.Count;

    public Task<Result<int>> ProcesarColaPendienteAsync(CancellationToken cancellationToken = default)
    {
        var procesados = 0;
        while (!cancellationToken.IsCancellationRequested && _queue.TryDequeue(out var item))
        {
            _logger?.LogInformation(
                "Cambio multisucursal listo para sincronización cloud: {Entidad} ({Operacion}) SyncId={SyncId}",
                item.Envelope.Entidad,
                item.Envelope.Operacion,
                item.Envelope.SyncId);
            procesados++;
        }

        return Task.FromResult(Result.Ok(procesados));
    }
}
