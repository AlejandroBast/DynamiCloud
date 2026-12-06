using DynamiCloud.Core.Settings;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Application.Updates;

/// <summary>
/// Comprobación automática de actualizaciones (SPECIFICATION.md §10):
/// <list type="bullet">
/// <item>Solo en la versión instalada y si <c>updates.autoCheck</c> está activo.</item>
/// <item>Nunca durante el arranque: espera al menos <see cref="MinimumDelay"/>.</item>
/// <item>Como mucho una vez cada <c>checkIntervalHours</c> (24 h por defecto), también entre reinicios:
/// la fecha de la última comprobación se guarda en la configuración.</item>
/// <item>Silenciosa: solo aparece en la isla si hay una versión nueva. Con <c>autoInstall</c> se
/// descarga sola, pero instalar siempre requiere confirmación del usuario.</item>
/// </list>
/// </summary>
public sealed class AutoUpdateScheduler(
    UpdateCoordinator coordinator,
    ISettingsStore settings,
    TimeProvider time,
    ILogger<AutoUpdateScheduler> logger) : IDisposable
{
    /// <summary>Espera mínima tras el arranque o un cambio de preferencias.</summary>
    public static readonly TimeSpan MinimumDelay = TimeSpan.FromMinutes(2);

    /// <summary>Reintento si había otra operación de actualización en curso.</summary>
    public static readonly TimeSpan BusyRetry = TimeSpan.FromMinutes(10);

    private readonly Lock _gate = new();
    private ITimer? _timer;
    private bool _started;
    private (bool AutoCheck, int Hours) _applied;

    /// <summary>Momento de la próxima comprobación, o null si no hay ninguna programada.</summary>
    public DateTimeOffset? NextCheck { get; private set; }

    public void Start()
    {
        lock (_gate)
        {
            if (_started)
                return;
            _started = true;
        }
        if (!coordinator.IsSupported)
        {
            logger.LogInformation("Comprobación automática desactivada: no es una versión instalada");
            return;
        }
        settings.Changed += OnSettingsChanged;
        Schedule(settings.Current.Updates, MinimumDelay);
    }

    /// <summary>
    /// Espera hasta la siguiente comprobación: al cumplirse el intervalo desde la última,
    /// y nunca antes de <paramref name="minimum"/>. Una fecha futura (reloj cambiado) se ignora.
    /// </summary>
    public static TimeSpan ComputeDelay(UpdateSettings updates, DateTimeOffset now, TimeSpan minimum)
    {
        var last = updates.LastCheck is { } l && l <= now ? l : (DateTimeOffset?)null;
        var due = last is null ? now : last.Value + TimeSpan.FromHours(updates.CheckIntervalHours);
        var delay = due - now;
        return delay < minimum ? minimum : delay;
    }

    private void OnSettingsChanged(object? sender, AppSettings s)
    {
        // Solo reprogramar si cambia lo que afecta al calendario (no al guardar LastCheck).
        bool changed;
        lock (_gate)
            changed = (s.Updates.AutoCheck, s.Updates.CheckIntervalHours) != _applied;
        if (changed)
            Schedule(s.Updates, MinimumDelay);
    }

    private void Schedule(UpdateSettings updates, TimeSpan minimum)
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
            _applied = (updates.AutoCheck, updates.CheckIntervalHours);
            if (!updates.AutoCheck)
            {
                NextCheck = null;
                logger.LogInformation("Comprobación automática de actualizaciones desactivada");
                return;
            }
            var delay = ComputeDelay(updates, time.GetUtcNow(), minimum);
            NextCheck = time.GetUtcNow() + delay;
            _timer = time.CreateTimer(_ => _ = RunAsync(), null, delay, Timeout.InfiniteTimeSpan);
            logger.LogInformation("Próxima comprobación de actualizaciones: {When:u}", NextCheck);
        }
    }

    private async Task RunAsync()
    {
        try
        {
            var updates = settings.Current.Updates;
            if (!updates.AutoCheck)
                return;

            var result = await coordinator.CheckAsync(silent: true).ConfigureAwait(false);
            if (result is null)
            {
                // El usuario estaba buscando o descargando a mano: probar más tarde.
                Schedule(updates, BusyRetry);
                return;
            }

            // Se cuenta también un fallo: así un servidor caído no provoca comprobaciones seguidas.
            settings.Update(s => s with { Updates = s.Updates with { LastCheck = time.GetUtcNow() } });
            Schedule(settings.Current.Updates, MinimumDelay);

            if (result == UpdateState.Available && updates.AutoInstall)
                await coordinator.DownloadAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error en la comprobación automática de actualizaciones");
        }
    }

    public void Dispose()
    {
        settings.Changed -= OnSettingsChanged;
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }
}
