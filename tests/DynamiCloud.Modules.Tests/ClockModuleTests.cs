using System.Globalization;
using DynamiCloud.Application.Events;
using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Modules.Timer;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace DynamiCloud.Modules.Tests;

public class ClockModuleTests
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-12-06T14:35:20Z"));
    private readonly EventBus _bus = new(NullLogger<EventBus>.Instance);
    private readonly List<object> _events = [];
    private readonly ClockModule _module;

    public ClockModuleTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _bus.Subscribe<ActivityPosted>(_events.Add);
        _bus.Subscribe<ActivityCleared>(_events.Add);
        _module = new ClockModule(_bus, _time) { Culture = CultureInfo.GetCultureInfo("es-ES") };
    }

    private IEnumerable<Activity> Posted => _events.OfType<ActivityPosted>().Select(p => p.Activity);

    [Fact]
    public async Task Disabled_by_default()
    {
        await _module.StartAsync(CancellationToken.None);
        Assert.False(_module.IsEnabled);
        Assert.Empty(_events);
    }

    [Fact]
    public async Task Shows_time_with_lowest_priority_and_updates_each_minute()
    {
        await _module.StartAsync(CancellationToken.None);
        _module.SetEnabled(true);

        var first = Assert.Single(Posted);
        Assert.Equal("14:35", first.Content.Title);
        Assert.Equal(EventPriorities.Clock, first.Priority);
        Assert.True(first.IsPersistent);

        _time.Advance(TimeSpan.FromSeconds(41)); // pasa a 14:36:01
        Assert.Equal("14:36", Posted.Last().Content.Title);
        Assert.Equal(2, Posted.Count());
    }

    [Fact]
    public async Task Disabling_clears_and_stops_updates()
    {
        await _module.StartAsync(CancellationToken.None);
        _module.SetEnabled(true);
        _module.SetEnabled(false);
        _time.Advance(TimeSpan.FromMinutes(5));

        Assert.Single(Posted);
        Assert.IsType<ActivityCleared>(_events.Last());
    }

    [Fact]
    public void Next_minute_delay()
    {
        var delay = ClockModule.UntilNextMinute(DateTimeOffset.Parse("2026-12-06T14:35:20Z"));
        Assert.InRange(delay.TotalSeconds, 40, 40.1);
    }

    [Fact]
    public void Date_subtitle_uses_culture()
    {
        var content = _module.BuildContent(DateTimeOffset.Parse("2026-12-06T14:35:00Z"));
        Assert.Equal("Domingo 6 Diciembre", content.Subtitle);
    }
}
