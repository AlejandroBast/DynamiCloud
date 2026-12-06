using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Modules;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Modules.Volume;

/// <summary>
/// Muestra un evento breve al cambiar el volumen, el silencio o el dispositivo de salida.
/// Cambios seguidos (arrastrar el control) se agrupan en un único evento que se renueva.
/// </summary>
public sealed class VolumeModule(IAudioEndpointSource source, IEventBus bus, ILogger<VolumeModule> logger)
    : IDynamiCloudModule, IAsyncDisposable
{
    public const string ActivityKey = "volume";
    public static readonly TimeSpan VolumeDisplay = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan DeviceDisplay = TimeSpan.FromSeconds(3);

    private readonly Lock _gate = new();
    private AudioState? _last;

    public string Id => "volume";
    public string Name => "Volumen";

    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;

    public async Task StartAsync(CancellationToken ct)
    {
        source.VolumeChanged += OnVolumeChanged;
        source.DeviceChanged += OnDeviceChanged;
        await source.StartAsync(ct).ConfigureAwait(false);
        lock (_gate)
            _last = source.Current; // El estado inicial no se anuncia.
    }

    public Task StopAsync(CancellationToken ct)
    {
        source.VolumeChanged -= OnVolumeChanged;
        source.DeviceChanged -= OnDeviceChanged;
        return Task.CompletedTask;
    }

    public static ActivityContent BuildVolumeContent(AudioState state) =>
        state.Muted
            ? new ActivityContent("Silenciado", state.DeviceName, "")
            : new ActivityContent("Volumen", state.DeviceName, GlyphFor(state.Percent),
                Progress: state.Percent / 100.0, Trailing: $"{state.Percent}%");

    public static ActivityContent BuildDeviceContent(AudioState state) =>
        new(state.DeviceName ?? "Dispositivo de audio", "Salida de audio", "",
            Trailing: state.Muted ? "Silenciado" : $"{state.Percent}%");

    /// <summary>Icono de volumen por tramos (Volume0..Volume3).</summary>
    public static string GlyphFor(int percent) => percent switch
    {
        0 => "",
        < 34 => "",
        < 67 => "",
        _ => "",
    };

    private void OnVolumeChanged(object? sender, AudioState state)
    {
        lock (_gate)
        {
            // Core Audio notifica también cambios por canal que no alteran lo visible.
            if (_last is { } last && last.Percent == state.Percent && last.Muted == state.Muted)
                return;
            _last = state;
        }
        Post(BuildVolumeContent(state), VolumeDisplay);
    }

    private void OnDeviceChanged(object? sender, AudioState state)
    {
        lock (_gate)
            _last = state;
        logger.LogInformation("Cambio de dispositivo de salida de audio");
        Post(BuildDeviceContent(state), DeviceDisplay);
    }

    private void Post(ActivityContent content, TimeSpan duration) =>
        bus.Publish(new ActivityPosted(new Activity(
            ActivityKey, Id, EventPriorities.Volume, IsPersistent: false, duration, content)));

    public async ValueTask DisposeAsync()
    {
        await StopAsync(CancellationToken.None).ConfigureAwait(false);
        await source.DisposeAsync().ConfigureAwait(false);
    }
}
