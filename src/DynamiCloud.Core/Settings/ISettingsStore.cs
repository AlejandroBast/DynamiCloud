namespace DynamiCloud.Core.Settings;

/// <summary>Acceso a las preferencias persistentes. Seguro entre hilos.</summary>
public interface ISettingsStore
{
    /// <summary>Preferencias vigentes (siempre normalizadas).</summary>
    AppSettings Current { get; }

    /// <summary>Aplica un cambio, lo guarda y notifica con <see cref="Changed"/>.</summary>
    void Update(Func<AppSettings, AppSettings> change);

    /// <summary>Se produce tras guardar un cambio (desde el hilo que llamó a <see cref="Update"/>).</summary>
    event EventHandler<AppSettings>? Changed;
}
