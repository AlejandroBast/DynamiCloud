using Windows.System.Power;

namespace DynamiCloud.Modules.Battery;

/// <summary>Estado energético mediante <see cref="PowerManager"/>, por eventos.</summary>
public sealed class WindowsPowerSource : IPowerSource
{
    private bool _started;

    public event EventHandler<PowerState>? Changed;

    public PowerState Current => Read();

    public void Start()
    {
        if (_started)
            return;
        _started = true;
        PowerManager.BatteryStatusChanged += OnChanged;
        PowerManager.PowerSupplyStatusChanged += OnChanged;
        PowerManager.RemainingChargePercentChanged += OnChanged;
    }

    private void OnChanged(object? sender, object e) => Changed?.Invoke(this, Read());

    private static PowerState Read()
    {
        var battery = PowerManager.BatteryStatus;
        var hasBattery = battery != BatteryStatus.NotPresent;
        int? percent = hasBattery ? Math.Clamp(PowerManager.RemainingChargePercent, 0, 100) : null;
        var external = PowerManager.PowerSupplyStatus != PowerSupplyStatus.NotPresent;
        return new PowerState(hasBattery, percent, external, battery == BatteryStatus.Charging);
    }

    public void Dispose()
    {
        if (!_started)
            return;
        _started = false;
        PowerManager.BatteryStatusChanged -= OnChanged;
        PowerManager.PowerSupplyStatusChanged -= OnChanged;
        PowerManager.RemainingChargePercentChanged -= OnChanged;
    }
}
