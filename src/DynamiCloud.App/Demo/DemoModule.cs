using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Modules;

namespace DynamiCloud.App.Demo;

/// <summary>
/// Módulo de demostración para probar eventos difíciles de provocar a mano
/// (p. ej. batería baja en un equipo de sobremesa). Datos ficticios.
/// </summary>
public sealed class DemoModule(IEventBus bus) : IDynamiCloudModule
{
    private const string VolumeKey = "demo.volume";
    private const string BatteryKey = "demo.battery";

    private readonly Lock _gate = new();
    private int _volume = 50;

    public string Id => "demo";
    public string Name => "Demostración";

    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    public Task StartAsync(CancellationToken ct) => Task.CompletedTask;
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    /// <summary>Simula un cambio de volumen; pulsaciones seguidas se agrupan en un solo evento.</summary>
    public void ShowVolume()
    {
        int level;
        lock (_gate)
            level = _volume = _volume >= 100 ? 0 : _volume + 10;

        bus.Publish(new ActivityPosted(new Activity(
            VolumeKey, Id, EventPriorities.Volume, IsPersistent: false, TimeSpan.FromSeconds(2),
            new ActivityContent("Volumen", "Demostración", "", Progress: level / 100.0, Trailing: $"{level}%"))));
    }

    public void ShowBatteryAlert() =>
        bus.Publish(new ActivityPosted(new Activity(
            BatteryKey, Id, EventPriorities.CriticalBattery, IsPersistent: false, TimeSpan.FromSeconds(5),
            new ActivityContent("Batería crítica", "Demostración", "", ActivityAccent.Red, Trailing: "9%"))));
}
