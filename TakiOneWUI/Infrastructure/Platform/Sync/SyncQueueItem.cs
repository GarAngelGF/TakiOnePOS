using TakiOneWUI.Shared.Abstractions;

namespace TakiOneWUI.Infrastructure.Platform.Sync;

public sealed record SyncQueueItem(
    SyncEnvelope Envelope,
    int Intentos = 0,
    DateTime? UltimoIntentoUtc = null,
    string? UltimoError = null);
