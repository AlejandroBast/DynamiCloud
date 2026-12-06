namespace DynamiCloud.Modules.Media;

public enum MediaPlaybackState
{
    Unknown,
    Stopped,
    Paused,
    Playing,
}

public enum MediaCommand
{
    TogglePlayPause,
    Next,
    Previous,
}

/// <summary>Acciones que la sesión declara soportar. Solo se muestran estas.</summary>
public sealed record MediaCapabilities(bool CanPlayPause, bool CanNext, bool CanPrevious)
{
    public static readonly MediaCapabilities None = new(false, false, false);
}

/// <summary>
/// Sesión multimedia normalizada, independiente del proveedor (SPECIFICATION.md §5).
/// Los campos opcionales son <c>null</c> cuando el origen no los expone: nunca se inventan.
/// </summary>
/// <param name="Id">Identificador estable mientras dure la sesión.</param>
/// <param name="SourceApp">Aplicación de origen (AUMID en GSMTC).</param>
/// <param name="Position">Posición en el momento <paramref name="PositionUpdatedAt"/>.</param>
public sealed record MediaSessionInfo(
    string Id,
    string SourceApp,
    string? Title,
    string? Artist,
    MediaPlaybackState State,
    MediaCapabilities Capabilities,
    TimeSpan? Position = null,
    TimeSpan? Duration = null,
    DateTimeOffset? PositionUpdatedAt = null);

/// <param name="Sessions">Sesiones activas.</param>
/// <param name="CurrentSessionId">Sesión que el sistema considera actual, si la hay.</param>
public sealed record MediaSnapshot(IReadOnlyList<MediaSessionInfo> Sessions, string? CurrentSessionId)
{
    public static readonly MediaSnapshot Empty = new([], null);
}

/// <summary>Proveedor de sesiones multimedia (GSMTC hoy; extensión de navegador en el futuro).</summary>
public interface IMediaSessionSource : IAsyncDisposable
{
    /// <summary>Se produce (desde cualquier hilo) cuando cambia cualquier sesión.</summary>
    event EventHandler? Changed;

    Task StartAsync(CancellationToken ct);

    MediaSnapshot GetSnapshot();

    Task<bool> ExecuteAsync(string sessionId, MediaCommand command, CancellationToken ct);
}

/// <summary>Sesión que el usuario puede elegir en el menú.</summary>
/// <param name="AppName">Nombre legible de la aplicación.</param>
/// <param name="IsShown">Es la que se muestra ahora en la isla.</param>
public sealed record MediaSessionChoice(string Id, string SourceApp, string AppName, string? Title, bool IsPlaying, bool IsShown);
