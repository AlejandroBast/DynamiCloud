namespace DynamiCloud.Modules.Volume;

/// <param name="Level">Volumen general 0..1.</param>
/// <param name="Muted">Silenciado.</param>
/// <param name="DeviceName">Nombre del dispositivo de salida predeterminado.</param>
public sealed record AudioState(float Level, bool Muted, string? DeviceName)
{
    public int Percent => (int)Math.Round(Math.Clamp(Level, 0f, 1f) * 100);
}

/// <summary>Volumen del dispositivo de salida predeterminado (RF-04).</summary>
public interface IAudioEndpointSource : IAsyncDisposable
{
    /// <summary>Cambió el volumen o el silencio del dispositivo actual.</summary>
    event EventHandler<AudioState>? VolumeChanged;

    /// <summary>Cambió el dispositivo de salida predeterminado.</summary>
    event EventHandler<AudioState>? DeviceChanged;

    /// <summary>Estado actual; <c>null</c> si no hay dispositivo de salida.</summary>
    AudioState? Current { get; }

    Task StartAsync(CancellationToken ct);
}
