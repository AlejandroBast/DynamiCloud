namespace DynamiCloud.Modules.Battery;

/// <param name="HasBattery">El equipo tiene batería (en sobremesa normalmente no).</param>
/// <param name="Percent">Carga restante 0..100, si se conoce.</param>
/// <param name="OnExternalPower">Conectado a la corriente.</param>
/// <param name="IsCharging">La batería se está cargando.</param>
public sealed record PowerState(bool HasBattery, int? Percent, bool OnExternalPower, bool IsCharging);

/// <summary>Estado energético del sistema (RF-03).</summary>
public interface IPowerSource : IDisposable
{
    event EventHandler<PowerState>? Changed;

    PowerState Current { get; }

    void Start();
}
