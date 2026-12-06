namespace DynamiCloud.Core.Activities;

/// <summary>
/// Prioridades propuestas (SPECIFICATION.md §7). Mayor valor = más importante.
/// </summary>
public static class EventPriorities
{
    public const int CriticalBattery = 100;
    public const int Alarm = 90;
    public const int Notification = 80;
    public const int Charger = 70;
    public const int DeviceConnected = 65;
    public const int Volume = 60;
    public const int UpdateAvailable = 55;
    public const int Timer = 50;
    public const int Media = 40;
    public const int Monitor = 20;
    public const int Clock = 10;
    public const int Idle = 0;

    /// <summary>
    /// A partir de esta prioridad un evento transitorio se muestra como alerta
    /// y atraviesa el modo no molestar.
    /// </summary>
    public const int AlertThreshold = Alarm;

    /// <summary>Duración por defecto de un evento transitorio sin duración explícita.</summary>
    public static readonly TimeSpan DefaultTransientDuration = TimeSpan.FromSeconds(3);
}
