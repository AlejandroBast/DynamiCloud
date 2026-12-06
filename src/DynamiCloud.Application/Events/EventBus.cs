using System.Collections.Concurrent;
using System.Collections.Immutable;
using DynamiCloud.Core.Events;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Application.Events;

/// <summary>
/// Bus de eventos en memoria. Seguro entre hilos; un manejador que falla
/// se registra y no impide que reciban el evento los demás.
/// </summary>
public sealed class EventBus(ILogger<EventBus> logger) : IEventBus
{
    private readonly ConcurrentDictionary<Type, ImmutableList<Delegate>> _handlers = new();

    public void Publish<TEvent>(TEvent message) where TEvent : class
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!_handlers.TryGetValue(typeof(TEvent), out var handlers))
            return;

        foreach (var handler in handlers)
        {
            try
            {
                ((Action<TEvent>)handler)(message);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error en un manejador de {Event}", typeof(TEvent).Name);
            }
        }
    }

    public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : class
    {
        ArgumentNullException.ThrowIfNull(handler);
        _handlers.AddOrUpdate(typeof(TEvent),
            _ => [handler],
            (_, list) => list.Add(handler));
        return new Subscription(() =>
            _handlers.AddOrUpdate(typeof(TEvent),
                _ => [],
                (_, list) => list.Remove(handler)));
    }

    private sealed class Subscription(Action unsubscribe) : IDisposable
    {
        private Action? _unsubscribe = unsubscribe;

        public void Dispose() => Interlocked.Exchange(ref _unsubscribe, null)?.Invoke();
    }
}
