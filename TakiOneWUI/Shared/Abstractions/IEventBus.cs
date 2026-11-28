using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using TakiOneWUI.Shared.Events;

namespace TakiOneWUI.Shared.Abstractions;

public interface IEventBus
{
    IDisposable Subscribe<TEvent>(Func<TEvent, CancellationToken, Task> handler)
        where TEvent : IDomainEvent;

    Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken = default)
        where TEvent : IDomainEvent;
}

/// <summary>
/// Bus de eventos de dominio en memoria con aislamiento de excepciones por suscriptor
/// para evitar fallos en cascada entre módulos.
/// </summary>
public sealed class InMemoryEventBus : IEventBus
{
    private readonly ConcurrentDictionary<Type, ConcurrentDictionary<Guid, Func<IDomainEvent, CancellationToken, Task>>> _handlers = new();
    private readonly ILogger<InMemoryEventBus>? _logger;

    public InMemoryEventBus(ILogger<InMemoryEventBus>? logger = null)
    {
        _logger = logger;
    }

    public IDisposable Subscribe<TEvent>(Func<TEvent, CancellationToken, Task> handler)
        where TEvent : IDomainEvent
    {
        ArgumentNullException.ThrowIfNull(handler);

        var eventType = typeof(TEvent);
        var id = Guid.NewGuid();
        var bucket = _handlers.GetOrAdd(eventType, _ => new ConcurrentDictionary<Guid, Func<IDomainEvent, CancellationToken, Task>>());
        bucket[id] = (evt, ct) => handler((TEvent)evt, ct);

        return new Subscription(() =>
        {
            if (_handlers.TryGetValue(eventType, out var existing))
            {
                existing.TryRemove(id, out _);
            }
        });
    }

    public async Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken = default)
        where TEvent : IDomainEvent
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        if (!_handlers.TryGetValue(typeof(TEvent), out var bucket) || bucket.IsEmpty)
        {
            return;
        }

        foreach (var entry in bucket.Values)
        {
            try
            {
                await entry(domainEvent, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error aislado al despachar evento de dominio {EventType}.", typeof(TEvent).Name);
            }
        }
    }

    private sealed class Subscription(Action disposeAction) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                disposeAction();
            }
        }
    }
}
