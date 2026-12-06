using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Updates;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Application.Updates;

/// <summary>Estados del flujo de actualización (SPECIFICATION.md §10).</summary>
public enum UpdateState
{
    Idle,
    NotSupported,
    Checking,
    UpToDate,
    Available,
    Downloading,
    ReadyToInstall,
    Installing,
    Failed,
}

/// <summary>
/// Orquesta el flujo de actualización y lo refleja en la isla con acento azul.
/// Nada se descarga ni se instala sin una acción explícita del usuario.
/// </summary>
public sealed class UpdateCoordinator(IUpdateService updates, IEventBus bus, ILogger<UpdateCoordinator> logger)
{
    public const string ActivityKey = "updates";
    private const string ModuleId = "updates";

    private readonly SemaphoreSlim _busy = new(1, 1);

    public UpdateState State { get; private set; } = UpdateState.Idle;

    public string? AvailableVersion { get; private set; }

    public string CurrentVersion => updates.CurrentVersion;

    /// <summary>False en compilaciones de desarrollo (no instaladas).</summary>
    public bool IsSupported => updates.IsSupported;

    public event EventHandler? StateChanged;

    public bool CanDownload => State == UpdateState.Available;

    public bool CanInstall => State == UpdateState.ReadyToInstall;

    /// <summary>Comprobación pedida por el usuario: informa siempre del resultado.</summary>
    public Task<UpdateState?> CheckAsync(CancellationToken ct = default) => CheckAsync(silent: false, ct);

    /// <summary>
    /// Busca una versión nueva. En modo silencioso (comprobación automática) solo se avisa
    /// en la isla si hay una versión disponible. Devuelve null si ya había otra operación en curso.
    /// </summary>
    public async Task<UpdateState?> CheckAsync(bool silent, CancellationToken ct = default)
    {
        if (!await _busy.WaitAsync(0, ct).ConfigureAwait(false))
            return null; // Evita ejecuciones simultáneas.
        try
        {
            SetState(UpdateState.Checking);
            var result = await updates.CheckAsync(ct).ConfigureAwait(false);

            switch (result.Status)
            {
                case UpdateCheckStatus.NotSupported:
                    SetState(UpdateState.NotSupported);
                    if (!silent)
                        Notify("Actualizaciones no disponibles", "Solo en la versión instalada", "", TimeSpan.FromSeconds(3));
                    break;
                case UpdateCheckStatus.UpToDate:
                    SetState(UpdateState.UpToDate);
                    if (!silent)
                        Notify("DynamiCloud está actualizado", null, "", TimeSpan.FromSeconds(3), trailing: updates.CurrentVersion);
                    break;
                case UpdateCheckStatus.Available:
                    AvailableVersion = result.Version;
                    SetState(UpdateState.Available);
                    Notify("Nueva versión disponible", "Clic derecho > Descargar", "", TimeSpan.FromSeconds(5), trailing: result.Version);
                    break;
                default:
                    SetState(UpdateState.Failed);
                    if (!silent)
                        Notify("No se pudo buscar actualizaciones", null, "", TimeSpan.FromSeconds(3), ActivityAccent.Red);
                    break;
            }
            return State;
        }
        finally
        {
            _busy.Release();
        }
    }

    /// <summary>Descarga y verifica la versión encontrada. Requiere estado Available.</summary>
    public async Task DownloadAsync(CancellationToken ct = default)
    {
        if (!CanDownload || !await _busy.WaitAsync(0, ct).ConfigureAwait(false))
            return;
        try
        {
            SetState(UpdateState.Downloading);
            PostDownloadProgress(0);
            var progress = new Progress<int>(PostDownloadProgress);

            await updates.DownloadAsync(progress, ct).ConfigureAwait(false);

            SetState(UpdateState.ReadyToInstall);
            Notify("Actualización lista", "Clic derecho > Instalar y reiniciar", "", TimeSpan.FromSeconds(5), trailing: AvailableVersion);
        }
        catch (OperationCanceledException)
        {
            SetState(UpdateState.Available);
            bus.Publish(new ActivityCleared(ActivityKey));
        }
        catch (Exception ex)
        {
            // Paquete alterado, red caída, etc.: se conserva la versión actual.
            logger.LogWarning(ex, "Fallo al descargar o verificar la actualización");
            SetState(UpdateState.Failed);
            Notify("La descarga falló", "Se mantiene la versión actual", "", TimeSpan.FromSeconds(4), ActivityAccent.Red);
        }
        finally
        {
            _busy.Release();
        }
    }

    /// <summary>Aplica la actualización descargada. Llamar solo tras confirmación del usuario.</summary>
    public void InstallAndRestart()
    {
        if (!CanInstall)
            return;
        SetState(UpdateState.Installing);
        updates.ApplyAndRestart();
    }

    private void PostDownloadProgress(int percent) =>
        bus.Publish(new ActivityPosted(new Activity(
            ActivityKey, ModuleId, EventPriorities.UpdateAvailable, IsPersistent: true, Duration: null,
            new ActivityContent("Descargando actualización", AvailableVersion, "", ActivityAccent.Blue,
                Progress: Math.Clamp(percent, 0, 100) / 100.0, Trailing: $"{Math.Clamp(percent, 0, 100)}%"))));

    private void Notify(string title, string? subtitle, string glyph, TimeSpan duration,
        ActivityAccent accent = ActivityAccent.Blue, string? trailing = null) =>
        bus.Publish(new ActivityPosted(new Activity(
            ActivityKey, ModuleId, EventPriorities.UpdateAvailable, IsPersistent: false, duration,
            new ActivityContent(title, subtitle, glyph, accent, Trailing: trailing))));

    private void SetState(UpdateState state)
    {
        State = state;
        logger.LogDebug("Actualizaciones: {State}", state);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
