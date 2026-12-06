using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Modules;

namespace DynamiCloud.App.Demo;

/// <summary>
/// Módulo de demostración: publica actividades simuladas para probar la isla
/// mientras no existen los módulos reales (multimedia, volumen, batería, temporizador).
/// Todos los datos son ficticios.
/// </summary>
public sealed class DemoModule(IEventBus bus, TimeProvider time) : IDynamiCloudModule, IDisposable
{
    private const string MediaKey = "demo.media";
    private const string TimerKey = "demo.timer";
    private const string TimerDoneKey = "demo.timer.done";
    private const string VolumeKey = "demo.volume";
    private const string BatteryKey = "demo.battery";

    private static readonly TimeSpan SongLength = TimeSpan.FromSeconds(231);
    private static readonly TimeSpan TimerLength = TimeSpan.FromMinutes(5);

    private readonly Lock _gate = new();
    private ITimer? _ticker;
    private TimeSpan? _mediaPosition;
    private TimeSpan? _timerRemaining;
    private int _volume = 50;

    public string Id => "demo";
    public string Name => "Demostración";

    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;

    public Task StartAsync(CancellationToken ct)
    {
        lock (_gate)
            _ticker = time.CreateTimer(_ => Tick(), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        Dispose();
        return Task.CompletedTask;
    }

    public bool IsMediaPlaying { get { lock (_gate) return _mediaPosition is not null; } }

    public bool IsTimerRunning { get { lock (_gate) return _timerRemaining is not null; } }

    public void ToggleMedia()
    {
        lock (_gate)
        {
            if (_mediaPosition is null)
            {
                _mediaPosition = TimeSpan.FromSeconds(84);
                PostMedia();
            }
            else
            {
                _mediaPosition = null;
                bus.Publish(new ActivityCleared(MediaKey));
            }
        }
    }

    public void ToggleTimer()
    {
        lock (_gate)
        {
            if (_timerRemaining is null)
            {
                _timerRemaining = TimerLength;
                PostTimer();
            }
            else
            {
                _timerRemaining = null;
                bus.Publish(new ActivityCleared(TimerKey));
            }
        }
    }

    /// <summary>Simula un cambio de volumen; pulsaciones seguidas se agrupan en un solo evento.</summary>
    public void ShowVolume()
    {
        lock (_gate)
            _volume = _volume >= 100 ? 0 : _volume + 10;

        bus.Publish(new ActivityPosted(new Activity(
            VolumeKey, Id, EventPriorities.Volume, IsPersistent: false, TimeSpan.FromSeconds(2),
            new ActivityContent("Volumen", Glyph: "", Progress: _volume / 100.0, Trailing: $"{_volume}%"))));
    }

    public void ShowBatteryAlert() =>
        bus.Publish(new ActivityPosted(new Activity(
            BatteryKey, Id, EventPriorities.CriticalBattery, IsPersistent: false, TimeSpan.FromSeconds(5),
            new ActivityContent("Batería baja", "Conecta el cargador", "", ActivityAccent.Red, Trailing: "10%"))));

    private void Tick()
    {
        lock (_gate)
        {
            if (_mediaPosition is { } pos)
            {
                _mediaPosition = pos + TimeSpan.FromSeconds(1) >= SongLength ? TimeSpan.Zero : pos + TimeSpan.FromSeconds(1);
                PostMedia();
            }

            if (_timerRemaining is { } remaining)
            {
                remaining -= TimeSpan.FromSeconds(1);
                if (remaining <= TimeSpan.Zero)
                {
                    _timerRemaining = null;
                    bus.Publish(new ActivityCleared(TimerKey));
                    bus.Publish(new ActivityPosted(new Activity(
                        TimerDoneKey, Id, EventPriorities.Alarm, IsPersistent: false, TimeSpan.FromSeconds(5),
                        new ActivityContent("Temporizador finalizado", Glyph: "", Accent: ActivityAccent.Orange))));
                }
                else
                {
                    _timerRemaining = remaining;
                    PostTimer();
                }
            }
        }
    }

    private void PostMedia()
    {
        var pos = _mediaPosition!.Value;
        bus.Publish(new ActivityPosted(new Activity(
            MediaKey, Id, EventPriorities.Media, IsPersistent: true, Duration: null,
            new ActivityContent(
                "Canción de ejemplo", "Artista de ejemplo", "", ActivityAccent.Green,
                Progress: pos / SongLength,
                Trailing: $"{(int)pos.TotalMinutes}:{pos.Seconds:00}"))));
    }

    private void PostTimer()
    {
        var remaining = _timerRemaining!.Value;
        bus.Publish(new ActivityPosted(new Activity(
            TimerKey, Id, EventPriorities.Timer, IsPersistent: true, Duration: null,
            new ActivityContent(
                "Temporizador", Glyph: "", Accent: ActivityAccent.Orange,
                Progress: 1 - remaining / TimerLength,
                Trailing: $"{(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}"))));
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _ticker?.Dispose();
            _ticker = null;
        }
    }
}
