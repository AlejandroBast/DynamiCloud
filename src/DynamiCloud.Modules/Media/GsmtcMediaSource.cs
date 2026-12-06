using Microsoft.Extensions.Logging;
using Windows.Media.Control;
using GsmtcManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using GsmtcSession = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using GsmtcStatus = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace DynamiCloud.Modules.Media;

/// <summary>
/// Sesiones multimedia de Windows (Global System Media Transport Controls).
/// Funciona con cualquier aplicación o navegador que publique su sesión al sistema;
/// no usa credenciales ni APIs de servicios de streaming.
/// </summary>
public sealed class GsmtcMediaSource(ILogger<GsmtcMediaSource> logger) : IMediaSessionSource
{
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly Lock _gate = new();
    private GsmtcManager? _manager;
    private List<GsmtcSession> _hooked = [];
    private Dictionary<string, GsmtcSession> _byId = new(StringComparer.Ordinal);
    private MediaSnapshot _snapshot = MediaSnapshot.Empty;
    private bool _disposed;

    public event EventHandler? Changed;

    public async Task StartAsync(CancellationToken ct)
    {
        _manager = await GsmtcManager.RequestAsync().AsTask(ct).ConfigureAwait(false);
        _manager.SessionsChanged += OnSessionsChanged;
        _manager.CurrentSessionChanged += OnCurrentSessionChanged;
        await RefreshAsync(rehook: true).ConfigureAwait(false);
    }

    public MediaSnapshot GetSnapshot()
    {
        lock (_gate)
            return _snapshot;
    }

    public async Task<bool> ExecuteAsync(string sessionId, MediaCommand command, CancellationToken ct)
    {
        GsmtcSession? session;
        lock (_gate)
            _byId.TryGetValue(sessionId, out session);
        if (session is null)
            return false;

        try
        {
            var op = command switch
            {
                MediaCommand.TogglePlayPause => session.TryTogglePlayPauseAsync(),
                MediaCommand.Next => session.TrySkipNextAsync(),
                MediaCommand.Previous => session.TrySkipPreviousAsync(),
                _ => throw new ArgumentOutOfRangeException(nameof(command)),
            };
            return await op.AsTask(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // La aplicación de origen puede haberse cerrado entre tanto.
            logger.LogWarning(ex, "No se pudo ejecutar {Command}", command);
            return false;
        }
    }

    private void OnSessionsChanged(GsmtcManager sender, SessionsChangedEventArgs args) =>
        _ = RefreshAsync(rehook: true);

    private void OnCurrentSessionChanged(GsmtcManager sender, CurrentSessionChangedEventArgs args) =>
        _ = RefreshAsync(rehook: false);

    private async Task RefreshAsync(bool rehook)
    {
        if (_manager is null || _disposed)
            return;

        await _refreshGate.WaitAsync().ConfigureAwait(false);
        try
        {
            var sessions = _manager.GetSessions().ToList();
            if (rehook)
                Rehook(sessions);

            var infos = new List<MediaSessionInfo>(sessions.Count);
            var byId = new Dictionary<string, GsmtcSession>(StringComparer.Ordinal);
            foreach (var session in sessions)
            {
                var id = UniqueId(session.SourceAppUserModelId, byId);
                byId[id] = session;
                if (await ReadAsync(id, session).ConfigureAwait(false) is { } info)
                    infos.Add(info);
            }

            string? currentId = null;
            var current = _manager.GetCurrentSession();
            if (current is not null)
                currentId = byId.FirstOrDefault(kv => ReferenceEquals(kv.Value, current)).Key
                    ?? byId.FirstOrDefault(kv => kv.Value.SourceAppUserModelId == current.SourceAppUserModelId).Key;

            lock (_gate)
            {
                _byId = byId;
                _snapshot = new MediaSnapshot(infos, currentId);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Error al leer las sesiones multimedia");
        }
        finally
        {
            _refreshGate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task<MediaSessionInfo?> ReadAsync(string id, GsmtcSession session)
    {
        try
        {
            var playback = session.GetPlaybackInfo();
            var controls = playback?.Controls;
            var timeline = session.GetTimelineProperties();

            string? title = null, artist = null;
            try
            {
                var props = await session.TryGetMediaPropertiesAsync().AsTask().ConfigureAwait(false);
                title = NullIfEmpty(props?.Title);
                artist = NullIfEmpty(props?.Artist) ?? NullIfEmpty(props?.AlbumArtist);
            }
            catch (Exception ex)
            {
                // Algunas apps no exponen metadatos: la sesión se muestra igualmente.
                logger.LogDebug(ex, "Sesión sin metadatos");
            }

            TimeSpan? duration = null, position = null;
            DateTimeOffset? updatedAt = null;
            if (timeline is not null && timeline.EndTime > timeline.StartTime)
            {
                duration = timeline.EndTime - timeline.StartTime;
                position = timeline.Position - timeline.StartTime;
                updatedAt = timeline.LastUpdatedTime;
            }

            return new MediaSessionInfo(
                id,
                session.SourceAppUserModelId,
                title,
                artist,
                MapState(playback?.PlaybackStatus),
                new MediaCapabilities(
                    CanPlayPause: controls is not null && (controls.IsPlayPauseToggleEnabled || controls.IsPlayEnabled || controls.IsPauseEnabled),
                    CanNext: controls?.IsNextEnabled == true,
                    CanPrevious: controls?.IsPreviousEnabled == true),
                position,
                duration,
                updatedAt);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "No se pudo leer una sesión multimedia");
            return null;
        }
    }

    private void Rehook(List<GsmtcSession> sessions)
    {
        foreach (var old in _hooked)
        {
            old.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            old.PlaybackInfoChanged -= OnPlaybackInfoChanged;
            old.TimelinePropertiesChanged -= OnTimelineChanged;
        }
        foreach (var session in sessions)
        {
            session.MediaPropertiesChanged += OnMediaPropertiesChanged;
            session.PlaybackInfoChanged += OnPlaybackInfoChanged;
            session.TimelinePropertiesChanged += OnTimelineChanged;
        }
        _hooked = sessions;
    }

    private void OnMediaPropertiesChanged(GsmtcSession s, MediaPropertiesChangedEventArgs e) => _ = RefreshAsync(false);
    private void OnPlaybackInfoChanged(GsmtcSession s, PlaybackInfoChangedEventArgs e) => _ = RefreshAsync(false);
    private void OnTimelineChanged(GsmtcSession s, TimelinePropertiesChangedEventArgs e) => _ = RefreshAsync(false);

    private static string UniqueId(string aumid, Dictionary<string, GsmtcSession> taken)
    {
        // Una misma app puede tener varias sesiones (p. ej. pestañas de navegador).
        var id = aumid;
        for (var n = 2; taken.ContainsKey(id); n++)
            id = $"{aumid}#{n}";
        return id;
    }

    private static MediaPlaybackState MapState(GsmtcStatus? status) => status switch
    {
        GsmtcStatus.Playing => MediaPlaybackState.Playing,
        GsmtcStatus.Paused => MediaPlaybackState.Paused,
        GsmtcStatus.Stopped or GsmtcStatus.Closed => MediaPlaybackState.Stopped,
        _ => MediaPlaybackState.Unknown,
    };

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public ValueTask DisposeAsync()
    {
        _disposed = true;
        if (_manager is not null)
        {
            _manager.SessionsChanged -= OnSessionsChanged;
            _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
        }
        Rehook([]);
        return ValueTask.CompletedTask;
    }
}
