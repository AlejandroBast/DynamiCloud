using System.Globalization;
using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Modules;

namespace DynamiCloud.Modules.Timer;

/// <summary>
/// Reloj persistente de prioridad mínima (10): ocupa la isla solo cuando no hay
/// otra actividad. Desactivado por defecto (SPECIFICATION.md §11, modules.clock = false).
/// Se actualiza en el cambio de minuto, no cada segundo.
/// </summary>
public sealed class ClockModule(IEventBus bus, TimeProvider time) : IDynamiCloudModule, IDisposable
{
    public const string ModuleId = "clock";
    public const string ActivityKey = "clock";

    private readonly Lock _gate = new();
    private ITimer? _timer;
    private bool _enabled;
    private bool _running;

    public string Id => ModuleId;
    public string Name => "Reloj";

    /// <summary>Cultura para el formato de hora y fecha (la del sistema por defecto).</summary>
    public CultureInfo Culture { get; init; } = CultureInfo.CurrentCulture;

    public bool IsEnabled { get { lock (_gate) return _enabled; } }

    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;

    public Task StartAsync(CancellationToken ct)
    {
        lock (_gate)
        {
            _running = true;
            if (_enabled)
                PublishAndScheduleLocked();
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        lock (_gate)
        {
            _running = false;
            DisableLocked();
        }
        return Task.CompletedTask;
    }

    public void SetEnabled(bool enabled)
    {
        lock (_gate)
        {
            if (_enabled == enabled)
                return;
            _enabled = enabled;
            if (!_running)
                return;
            if (enabled)
                PublishAndScheduleLocked();
            else
                DisableLocked();
        }
    }

    public ActivityContent BuildContent(DateTimeOffset localNow) =>
        new(localNow.ToString("t", Culture),
            Culture.TextInfo.ToTitleCase(localNow.ToString("dddd d MMMM", Culture)),
            "");

    /// <summary>Tiempo hasta el siguiente cambio de minuto (más un margen pequeño).</summary>
    public static TimeSpan UntilNextMinute(DateTimeOffset now)
    {
        var next = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, now.Offset).AddMinutes(1);
        return next - now + TimeSpan.FromMilliseconds(50);
    }

    private void PublishAndScheduleLocked()
    {
        var now = time.GetLocalNow();
        bus.Publish(new ActivityPosted(new Activity(
            ActivityKey, Id, EventPriorities.Clock, IsPersistent: true, Duration: null, BuildContent(now))));

        // Temporizador de un solo disparo, reprogramado cada minuto para no derivar.
        _timer?.Dispose();
        _timer = time.CreateTimer(_ => OnMinute(), null, UntilNextMinute(now), Timeout.InfiniteTimeSpan);
    }

    private void OnMinute()
    {
        lock (_gate)
        {
            if (_enabled && _running)
                PublishAndScheduleLocked();
        }
    }

    private void DisableLocked()
    {
        _timer?.Dispose();
        _timer = null;
        bus.Publish(new ActivityCleared(ActivityKey));
    }

    public void Dispose() => StopAsync(CancellationToken.None);
}
