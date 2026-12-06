using DynamiCloud.Application.Events;
using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Modules.Timer;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace DynamiCloud.Modules.Tests;

public class TimerModuleTests
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-12-06T10:00:00Z"));
    private readonly EventBus _bus = new(NullLogger<EventBus>.Instance);
    private readonly List<object> _events = [];
    private readonly TimerModule _module;

    public TimerModuleTests()
    {
        _bus.Subscribe<ActivityPosted>(_events.Add);
        _bus.Subscribe<ActivityCleared>(_events.Add);
        _module = new TimerModule(_bus, _time, NullLogger<TimerModule>.Instance);
        _module.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    private Activity Last(string key) =>
        _events.OfType<ActivityPosted>().Last(p => p.Activity.Key == key).Activity;

    [Fact]
    public void Timer_counts_down_and_raises_alarm()
    {
        _module.StartTimer(TimeSpan.FromSeconds(5));
        Assert.Equal("00:05", Last(TimerModule.TimerKey).Content.Trailing);

        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal("00:03", Last(TimerModule.TimerKey).Content.Trailing);

        _time.Advance(TimeSpan.FromSeconds(3));
        Assert.Contains(_events, e => e is ActivityCleared c && c.Key == TimerModule.TimerKey);
        var alarm = Last(TimerModule.AlarmKey);
        Assert.Equal(EventPriorities.Alarm, alarm.Priority);
        Assert.False(alarm.IsPersistent);
        Assert.False(_module.IsTimerActive);
    }

    [Fact]
    public void Pause_freezes_remaining_time()
    {
        _module.StartTimer(TimeSpan.FromMinutes(1));
        _time.Advance(TimeSpan.FromSeconds(10));
        _module.ToggleTimerPause();

        _time.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(TimeSpan.FromSeconds(50), _module.TimerRemaining);
        Assert.Equal("Temporizador en pausa", Last(TimerModule.TimerKey).Content.Title);

        _module.ToggleTimerPause();
        _time.Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(TimeSpan.FromSeconds(30), _module.TimerRemaining);
    }

    [Fact]
    public void Actions_from_the_island_control_the_timer()
    {
        _module.StartTimer(TimeSpan.FromMinutes(1));

        _bus.Publish(new ActivityActionInvoked(TimerModule.TimerKey, TimerModule.ActionAddMinute));
        Assert.Equal(TimeSpan.FromMinutes(2), _module.TimerRemaining);

        // Una acción con la misma id pero de otra actividad no afecta.
        _bus.Publish(new ActivityActionInvoked("media", TimerModule.ActionCancel));
        Assert.True(_module.IsTimerActive);

        _bus.Publish(new ActivityActionInvoked(TimerModule.TimerKey, TimerModule.ActionCancel));
        Assert.False(_module.IsTimerActive);
        Assert.DoesNotContain(_events, e => e is ActivityPosted p && p.Activity.Key == TimerModule.AlarmKey);
    }

    [Fact]
    public void Timer_offers_cancel_pause_and_add_actions()
    {
        _module.StartTimer(TimeSpan.FromMinutes(5));
        var ids = Last(TimerModule.TimerKey).Content.Actions!.Items.Select(a => a.Id);
        Assert.Equal([TimerModule.ActionCancel, TimerModule.ActionPauseResume, TimerModule.ActionAddMinute], ids);
    }

    [Fact]
    public void Stopwatch_measures_with_pauses()
    {
        _module.StartStopwatch();
        _time.Advance(TimeSpan.FromSeconds(10));
        _module.ToggleStopwatchPause();
        _time.Advance(TimeSpan.FromSeconds(30));
        _module.ToggleStopwatchPause();
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(TimeSpan.FromSeconds(15), _module.StopwatchElapsed);
        Assert.Equal("00:15", Last(TimerModule.StopwatchKey).Content.Trailing);

        _module.ResetStopwatch();
        Assert.False(_module.IsStopwatchActive);
        Assert.Contains(_events, e => e is ActivityCleared c && c.Key == TimerModule.StopwatchKey);
    }

    [Fact]
    public void Restarting_timer_clears_pending_alarm()
    {
        _module.StartTimer(TimeSpan.FromSeconds(1));
        _time.Advance(TimeSpan.FromSeconds(1));
        _events.Clear();

        _module.StartTimer(TimeSpan.FromMinutes(1));
        Assert.Contains(_events, e => e is ActivityCleared c && c.Key == TimerModule.AlarmKey);
    }

    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(65, "01:05")]
    [InlineData(3725, "1:02:05")]
    public void Clock_format(int seconds, string expected)
    {
        Assert.Equal(expected, TimerModule.FormatClock(TimeSpan.FromSeconds(seconds)));
    }
}
