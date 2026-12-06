using DynamiCloud.Application.Events;
using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Modules.Battery;
using Microsoft.Extensions.Logging.Abstractions;

namespace DynamiCloud.Modules.Tests;

public class BatteryModuleTests
{
    private sealed class FakePower : IPowerSource
    {
        public event EventHandler<PowerState>? Changed;
        public PowerState Current { get; set; } = Battery(80, plugged: false);

        public void Start() { }
        public void Set(PowerState s) { Current = s; Changed?.Invoke(this, s); }
        public void Dispose() { }
    }

    private static PowerState Battery(int percent, bool plugged) => new(true, percent, plugged, plugged && percent < 100);

    private readonly FakePower _power = new();
    private readonly EventBus _bus = new(NullLogger<EventBus>.Instance);
    private readonly List<object> _events = [];
    private readonly BatteryModule _module;

    public BatteryModuleTests()
    {
        _bus.Subscribe<ActivityPosted>(_events.Add);
        _bus.Subscribe<ActivityCleared>(_events.Add);
        _module = new BatteryModule(_power, _bus, NullLogger<BatteryModule>.Instance);
    }

    private List<Activity> Posted => _events.OfType<ActivityPosted>().Select(p => p.Activity).ToList();

    [Fact]
    public async Task Desktop_without_battery_shows_nothing()
    {
        _power.Current = new PowerState(false, null, true, false);
        await _module.StartAsync(CancellationToken.None);
        _power.Set(new PowerState(false, null, false, false));
        Assert.Empty(_events);
    }

    [Fact]
    public async Task Charger_connect_and_disconnect_are_announced()
    {
        await _module.StartAsync(CancellationToken.None);
        _power.Set(Battery(80, plugged: true));
        _power.Set(Battery(80, plugged: false));

        Assert.Equal(["Cargando", "Cargador desconectado"], Posted.Select(a => a.Content.Title));
        Assert.All(Posted, a => Assert.Equal(EventPriorities.Charger, a.Priority));
    }

    [Fact]
    public async Task Low_battery_warns_once_per_descent()
    {
        await _module.StartAsync(CancellationToken.None);
        _power.Set(Battery(20, false));
        _power.Set(Battery(19, false));
        _power.Set(Battery(18, false));

        var low = Assert.Single(Posted);
        Assert.Equal("Batería baja", low.Content.Title);
        Assert.True(low.Priority < EventPriorities.AlertThreshold);
    }

    [Fact]
    public async Task Critical_is_an_alert_until_charger_connected()
    {
        await _module.StartAsync(CancellationToken.None);
        _power.Set(Battery(9, false));

        var critical = Posted.Single(a => a.Key == BatteryModule.LevelKey);
        Assert.Equal(EventPriorities.CriticalBattery, critical.Priority);
        Assert.Equal(BatteryModule.CriticalDisplay, critical.Duration);

        _power.Set(Battery(9, true));
        Assert.Contains(_events, e => e is ActivityCleared c && c.Key == BatteryModule.LevelKey);
    }

    [Fact]
    public async Task Warnings_rearm_after_charging()
    {
        await _module.StartAsync(CancellationToken.None);
        _power.Set(Battery(15, false));
        _power.Set(Battery(50, true));
        _power.Set(Battery(50, false));
        _power.Set(Battery(15, false));

        Assert.Equal(2, Posted.Count(a => a.Content.Title == "Batería baja"));
    }

    [Fact]
    public async Task Starting_already_low_warns_but_does_not_announce_charger()
    {
        _power.Current = Battery(15, false);
        await _module.StartAsync(CancellationToken.None);

        var only = Assert.Single(Posted);
        Assert.Equal("Batería baja", only.Content.Title);
    }

    [Theory]
    [InlineData(0, false, '')]
    [InlineData(50, false, '')]
    [InlineData(100, false, '')]
    [InlineData(30, true, '')]
    [InlineData(95, true, '')]
    public void Battery_glyphs(int percent, bool charging, char glyph)
    {
        Assert.Equal(glyph.ToString(), BatteryModule.BatteryGlyph(percent, charging));
    }
}
