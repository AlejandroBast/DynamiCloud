using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Application.Activities;

/// <summary>
/// Mantiene las actividades vigentes: agrupa por clave, expira las temporales
/// y publica <see cref="ActivitiesChanged"/> tras cada cambio.
/// </summary>
public sealed class ActivityManager : IDisposable
{
    private readonly IEventBus _bus;
    private readonly TimeProvider _time;
    private readonly ILogger<ActivityManager> _logger;
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private readonly IDisposable[] _subscriptions;
    private bool _disposed;

    public ActivityManager(IEventBus bus, TimeProvider time, ILogger<ActivityManager> logger)
    {
        _bus = bus;
        _time = time;
        _logger = logger;
        _subscriptions =
        [
            bus.Subscribe<ActivityPosted>(e => Post(e.Activity)),
            bus.Subscribe<ActivityCleared>(e => Clear(e.Key)),
        ];
    }

    public IReadOnlyList<ActiveActivity> Snapshot()
    {
        lock (_gate)
            return _entries.Values.Select(e => e.Active).ToArray();
    }

    public void Post(Activity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        lock (_gate)
        {
            if (_disposed)
                return;

            var duration = activity.Duration
                ?? (activity.IsPersistent ? (TimeSpan?)null : EventPriorities.DefaultTransientDuration);
            var now = _time.GetUtcNow();
            var active = new ActiveActivity(activity, now, now + duration);

            if (_entries.Remove(activity.Key, out var previous))
                previous.Timer?.Dispose();

            ITimer? timer = null;
            if (duration is { } d)
            {
                var key = activity.Key;
                timer = _time.CreateTimer(_ => Expire(key, active), null, d, Timeout.InfiniteTimeSpan);
            }

            _entries[activity.Key] = new Entry(active, timer);
            PublishLocked();
        }
    }

    public void Clear(string key)
    {
        lock (_gate)
        {
            if (_disposed || !_entries.Remove(key, out var entry))
                return;
            entry.Timer?.Dispose();
            PublishLocked();
        }
    }

    private void Expire(string key, ActiveActivity expected)
    {
        lock (_gate)
        {
            // Solo expira si sigue siendo la misma publicación (no una sustituta).
            if (_disposed || !_entries.TryGetValue(key, out var entry) || !ReferenceEquals(entry.Active, expected))
                return;
            _entries.Remove(key);
            entry.Timer?.Dispose();
            _logger.LogDebug("Actividad {Key} expirada", key);
            PublishLocked();
        }
    }

    // Se publica dentro del cerrojo para que los consumidores reciban los cambios en orden.
    private void PublishLocked() =>
        _bus.Publish(new ActivitiesChanged(_entries.Values.Select(e => e.Active).ToArray()));

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            foreach (var entry in _entries.Values)
                entry.Timer?.Dispose();
            _entries.Clear();
        }
        foreach (var s in _subscriptions)
            s.Dispose();
    }

    private sealed record Entry(ActiveActivity Active, ITimer? Timer);
}
