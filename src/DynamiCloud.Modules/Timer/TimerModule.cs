using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Modules;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Modules.Timer;

/// <summary>
/// Temporizador y cronómetro (RF-05). Un temporizador y un cronómetro a la vez.
/// El tiempo se calcula desde una marca de referencia (no se descuenta por tics),
/// así que no acumula deriva aunque un tic llegue tarde.
/// </summary>
public sealed class TimerModule(IEventBus bus, TimeProvider time, ILogger<TimerModule> logger)
    : IDynamiCloudModule, IDisposable
{
    public const string TimerKey = "timer";
    public const string StopwatchKey = "stopwatch";
    public const string AlarmKey = "timer.alarm";

    public const string ActionPauseResume = "timer.pause";
    public const string ActionAddMinute = "timer.add";
    public const string ActionCancel = "timer.cancel";
    public const string ActionStopwatchPause = "stopwatch.pause";
    public const string ActionStopwatchReset = "stopwatch.reset";

    /// <summary>La alarma permanece "hasta descartar"; este es solo un límite de seguridad.</summary>
    public static readonly TimeSpan AlarmDisplay = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    private readonly Lock _gate = new();
    private IDisposable? _actionSubscription;
    private ITimer? _ticker;

    // Temporizador: si corre, termina en _timerDeadline; si está en pausa, quedan _timerRemaining.
    private TimeSpan _timerTotal;
    private DateTimeOffset? _timerDeadline;
    private TimeSpan? _timerRemaining;

    // Cronómetro: si corre, empezó en _stopwatchStart; además acumula lo medido antes de pausar.
    private DateTimeOffset? _stopwatchStart;
    private TimeSpan _stopwatchAccumulated;
    private bool _stopwatchActive;

    public string Id => "timer";
    public string Name => "Reloj y temporizador";

    public bool IsTimerActive { get { lock (_gate) return _timerDeadline is not null || _timerRemaining is not null; } }

    public bool IsStopwatchActive { get { lock (_gate) return _stopwatchActive; } }

    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;

    public Task StartAsync(CancellationToken ct)
    {
        _actionSubscription = bus.Subscribe<ActivityActionInvoked>(OnAction);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        _actionSubscription?.Dispose();
        lock (_gate)
        {
            _ticker?.Dispose();
            _ticker = null;
        }
        return Task.CompletedTask;
    }

    // ------------------------------------------------------------------ Temporizador

    public void StartTimer(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration));
        lock (_gate)
        {
            _timerTotal = duration;
            _timerDeadline = time.GetUtcNow() + duration;
            _timerRemaining = null;
            bus.Publish(new ActivityCleared(AlarmKey));
            PublishTimerLocked();
            EnsureTickerLocked();
        }
        logger.LogInformation("Temporizador iniciado ({Minutes} min)", duration.TotalMinutes);
    }

    public void ToggleTimerPause()
    {
        lock (_gate)
        {
            var now = time.GetUtcNow();
            if (_timerDeadline is { } deadline)
            {
                _timerRemaining = deadline - now;
                _timerDeadline = null;
            }
            else if (_timerRemaining is { } remaining)
            {
                _timerDeadline = now + remaining;
                _timerRemaining = null;
                EnsureTickerLocked();
            }
            else
            {
                return;
            }
            PublishTimerLocked();
        }
    }

    public void AddMinute()
    {
        lock (_gate)
        {
            var extra = TimeSpan.FromMinutes(1);
            if (_timerDeadline is { } deadline)
                _timerDeadline = deadline + extra;
            else if (_timerRemaining is { } remaining)
                _timerRemaining = remaining + extra;
            else
                return;
            _timerTotal += extra;
            PublishTimerLocked();
        }
    }

    public void CancelTimer()
    {
        lock (_gate)
        {
            if (_timerDeadline is null && _timerRemaining is null)
                return;
            _timerDeadline = null;
            _timerRemaining = null;
            bus.Publish(new ActivityCleared(TimerKey));
            StopTickerIfIdleLocked();
        }
    }

    public TimeSpan? TimerRemaining
    {
        get
        {
            lock (_gate)
                return RemainingLocked(time.GetUtcNow());
        }
    }

    private TimeSpan? RemainingLocked(DateTimeOffset now) =>
        _timerDeadline is { } deadline ? (deadline > now ? deadline - now : TimeSpan.Zero) : _timerRemaining;

    private void PublishTimerLocked()
    {
        if (RemainingLocked(time.GetUtcNow()) is not { } remaining)
            return;
        var running = _timerDeadline is not null;
        var progress = _timerTotal > TimeSpan.Zero ? 1 - remaining / _timerTotal : 0;

        bus.Publish(new ActivityPosted(new Activity(
            TimerKey, Id, EventPriorities.Timer, IsPersistent: true, Duration: null,
            new ActivityContent(
                running ? "Temporizador" : "Temporizador en pausa",
                $"{FormatClock(_timerTotal)} en total",
                "",
                ActivityAccent.Orange,
                Progress: Math.Clamp(progress, 0, 1),
                Trailing: FormatClock(RoundUp(remaining)),
                Actions: new ActivityActions(
                [
                    new ActivityAction(ActionCancel, "", "Cancelar"),
                    running
                        ? new ActivityAction(ActionPauseResume, "", "Pausar", IsPrimary: true)
                        : new ActivityAction(ActionPauseResume, "", "Reanudar", IsPrimary: true),
                    new ActivityAction(ActionAddMinute, "", "Añadir un minuto"),
                ])))));
    }

    private void FinishTimerLocked()
    {
        _timerDeadline = null;
        _timerRemaining = null;
        bus.Publish(new ActivityCleared(TimerKey));
        bus.Publish(new ActivityPosted(new Activity(
            AlarmKey, Id, EventPriorities.Alarm, IsPersistent: false, AlarmDisplay,
            new ActivityContent("Temporizador finalizado", FormatClock(_timerTotal), "", ActivityAccent.Orange,
                Trailing: "Clic para cerrar"))));
        logger.LogInformation("Temporizador finalizado");
    }

    // ------------------------------------------------------------------ Cronómetro

    public void StartStopwatch()
    {
        lock (_gate)
        {
            _stopwatchActive = true;
            _stopwatchAccumulated = TimeSpan.Zero;
            _stopwatchStart = time.GetUtcNow();
            PublishStopwatchLocked();
            EnsureTickerLocked();
        }
    }

    public void ToggleStopwatchPause()
    {
        lock (_gate)
        {
            if (!_stopwatchActive)
                return;
            var now = time.GetUtcNow();
            if (_stopwatchStart is { } start)
            {
                _stopwatchAccumulated += now - start;
                _stopwatchStart = null;
            }
            else
            {
                _stopwatchStart = now;
                EnsureTickerLocked();
            }
            PublishStopwatchLocked();
        }
    }

    public void ResetStopwatch()
    {
        lock (_gate)
        {
            if (!_stopwatchActive)
                return;
            _stopwatchActive = false;
            _stopwatchStart = null;
            _stopwatchAccumulated = TimeSpan.Zero;
            bus.Publish(new ActivityCleared(StopwatchKey));
            StopTickerIfIdleLocked();
        }
    }

    public TimeSpan StopwatchElapsed
    {
        get
        {
            lock (_gate)
                return ElapsedLocked(time.GetUtcNow());
        }
    }

    private TimeSpan ElapsedLocked(DateTimeOffset now) =>
        _stopwatchAccumulated + (_stopwatchStart is { } start ? now - start : TimeSpan.Zero);

    private void PublishStopwatchLocked()
    {
        if (!_stopwatchActive)
            return;
        var running = _stopwatchStart is not null;
        bus.Publish(new ActivityPosted(new Activity(
            StopwatchKey, Id, EventPriorities.Timer, IsPersistent: true, Duration: null,
            new ActivityContent(
                running ? "Cronómetro" : "Cronómetro en pausa",
                null,
                "",
                ActivityAccent.Orange,
                Trailing: FormatClock(ElapsedLocked(time.GetUtcNow())),
                Actions: new ActivityActions(
                [
                    new ActivityAction(ActionStopwatchReset, "", "Detener"),
                    running
                        ? new ActivityAction(ActionStopwatchPause, "", "Pausar", IsPrimary: true)
                        : new ActivityAction(ActionStopwatchPause, "", "Reanudar", IsPrimary: true),
                ])))));
    }

    // ------------------------------------------------------------------ Tics y acciones

    private void EnsureTickerLocked() =>
        _ticker ??= time.CreateTimer(_ => Tick(), null, TickInterval, TickInterval);

    private void StopTickerIfIdleLocked()
    {
        if (_timerDeadline is null && _stopwatchStart is null)
        {
            _ticker?.Dispose();
            _ticker = null;
        }
    }

    private void Tick()
    {
        lock (_gate)
        {
            var now = time.GetUtcNow();
            if (_timerDeadline is { } deadline)
            {
                if (now >= deadline)
                    FinishTimerLocked();
                else
                    PublishTimerLocked();
            }
            if (_stopwatchStart is not null)
                PublishStopwatchLocked();
            StopTickerIfIdleLocked();
        }
    }

    private void OnAction(ActivityActionInvoked e)
    {
        switch (e.ActionId)
        {
            case ActionPauseResume when e.Key == TimerKey: ToggleTimerPause(); break;
            case ActionAddMinute when e.Key == TimerKey: AddMinute(); break;
            case ActionCancel when e.Key == TimerKey: CancelTimer(); break;
            case ActionStopwatchPause when e.Key == StopwatchKey: ToggleStopwatchPause(); break;
            case ActionStopwatchReset when e.Key == StopwatchKey: ResetStopwatch(); break;
        }
    }

    /// <summary>Formato mm:ss, o h:mm:ss a partir de una hora.</summary>
    public static string FormatClock(TimeSpan t)
    {
        if (t < TimeSpan.Zero)
            t = TimeSpan.Zero;
        return t.TotalHours >= 1
            ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{t.Minutes:00}:{t.Seconds:00}";
    }

    /// <summary>Un temporizador con 4,2 s restantes muestra 00:05, no 00:04.</summary>
    private static TimeSpan RoundUp(TimeSpan t) =>
        TimeSpan.FromSeconds(Math.Ceiling(t.TotalSeconds - 0.001));

    public void Dispose() => StopAsync(CancellationToken.None);
}
