using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Modules;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Modules.Battery;

/// <summary>
/// Batería, cargador y alertas energéticas (RF-03). Si el equipo no tiene batería
/// el módulo no muestra nada.
/// <list type="bullet">
/// <item>Conectar o desconectar el cargador: evento breve (prioridad 70, 3 s).</item>
/// <item>Batería baja (≤ 20 %): aviso breve, una vez por descenso.</item>
/// <item>Batería crítica (≤ 10 %): alerta (prioridad 100) hasta conectar el cargador
/// o descartarla con un clic.</item>
/// </list>
/// </summary>
public sealed class BatteryModule(IPowerSource source, IEventBus bus, ILogger<BatteryModule> logger)
    : IDynamiCloudModule, IDisposable
{
    public const string ChargerKey = "battery.charger";
    public const string LevelKey = "battery.level";
    public const int LowThreshold = 20;
    public const int CriticalThreshold = 10;

    public static readonly TimeSpan ChargerDisplay = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan LowDisplay = TimeSpan.FromSeconds(5);

    /// <summary>"Hasta resolverse": se retira al conectar el cargador o al descartarla.</summary>
    public static readonly TimeSpan CriticalDisplay = TimeSpan.FromHours(12);

    private readonly Lock _gate = new();
    private PowerState? _last;
    private bool _lowShown;
    private bool _criticalShown;

    public string Id => "battery";
    public string Name => "Batería";

    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;

    public Task StartAsync(CancellationToken ct)
    {
        source.Changed += OnChanged;
        source.Start();
        var initial = source.Current;
        if (!initial.HasBattery)
            logger.LogInformation("Equipo sin batería: el módulo de batería queda inactivo");
        Evaluate(initial, isInitial: true);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        source.Changed -= OnChanged;
        return Task.CompletedTask;
    }

    private void OnChanged(object? sender, PowerState state) => Evaluate(state, isInitial: false);

    private void Evaluate(PowerState state, bool isInitial)
    {
        var posts = new List<object>();
        lock (_gate)
        {
            var previous = _last;
            _last = state;
            if (!state.HasBattery || state.Percent is not { } percent)
                return;

            // Cargador conectado o desconectado (no se anuncia el estado inicial).
            if (!isInitial && previous is not null && previous.OnExternalPower != state.OnExternalPower)
                posts.Add(Posted(ChargerKey, EventPriorities.Charger, ChargerDisplay, BuildChargerContent(state)));

            if (state.OnExternalPower)
            {
                // Resuelto: retirar la alerta crítica y rearmar los avisos.
                if (_criticalShown)
                    posts.Add(new ActivityCleared(LevelKey));
                _lowShown = _criticalShown = false;
            }
            else if (percent <= CriticalThreshold && !_criticalShown)
            {
                _criticalShown = _lowShown = true;
                posts.Add(Posted(LevelKey, EventPriorities.CriticalBattery, CriticalDisplay,
                    new ActivityContent("Batería crítica", "Conecta el cargador", BatteryGlyph(percent, false),
                        ActivityAccent.Red, Trailing: $"{percent}%")));
            }
            else if (percent <= LowThreshold && !_lowShown)
            {
                _lowShown = true;
                posts.Add(Posted(LevelKey, EventPriorities.Charger, LowDisplay,
                    new ActivityContent("Batería baja", null, BatteryGlyph(percent, false),
                        ActivityAccent.Orange, Trailing: $"{percent}%")));
            }
        }

        foreach (var message in posts)
        {
            if (message is ActivityPosted p)
                bus.Publish(p);
            else if (message is ActivityCleared c)
                bus.Publish(c);
        }
    }

    public static ActivityContent BuildChargerContent(PowerState state)
    {
        var percent = state.Percent ?? 0;
        return state.OnExternalPower
            ? new ActivityContent("Cargando", null, BatteryGlyph(percent, charging: true), ActivityAccent.Green,
                Progress: percent / 100.0, Trailing: $"{percent}%")
            : new ActivityContent("Cargador desconectado", null, BatteryGlyph(percent, charging: false),
                percent <= LowThreshold ? ActivityAccent.Orange : ActivityAccent.White, Trailing: $"{percent}%");
    }

    /// <summary>Iconos Battery0..Battery10 y BatteryCharging0..9 de Segoe Fluent Icons.</summary>
    public static string BatteryGlyph(int percent, bool charging)
    {
        var step = Math.Clamp((int)Math.Round(percent / 10.0), 0, 10);
        if (charging)
            return step >= 9 ? "" : ((char)(0xE85A + step)).ToString();
        return step == 10 ? "" : ((char)(0xE850 + step)).ToString();
    }

    private ActivityPosted Posted(string key, int priority, TimeSpan duration, ActivityContent content) =>
        new(new Activity(key, Id, priority, IsPersistent: false, duration, content));

    public void Dispose()
    {
        StopAsync(CancellationToken.None);
        source.Dispose();
    }
}
