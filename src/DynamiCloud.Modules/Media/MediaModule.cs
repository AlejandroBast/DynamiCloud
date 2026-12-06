using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Modules;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Modules.Media;

/// <summary>
/// Motor multimedia universal (RF-01). Elige una sesión, la publica como actividad
/// persistente y ejecuta las acciones del usuario solo sobre esa sesión.
/// Selector básico: con varias sesiones, la acción "Cambiar de sesión" fija la siguiente;
/// la elección se mantiene hasta que esa sesión se detiene o desaparece.
/// Privacidad: los títulos no se registran.
/// </summary>
public sealed class MediaModule(
    IMediaSessionSource source,
    IEventBus bus,
    TimeProvider time,
    ILogger<MediaModule> logger) : IDynamiCloudModule, IAsyncDisposable
{
    public const string ActivityKey = "media";
    public const string ActionPrevious = "media.previous";
    public const string ActionPlayPause = "media.playpause";
    public const string ActionNext = "media.next";
    public const string ActionSwitchSession = "media.switch";

    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    private readonly Lock _gate = new();
    private IDisposable? _actionSubscription;
    private ITimer? _ticker;
    private string? _shownSessionId;
    private string? _pinnedSessionId;
    private bool _posted;

    public string Id => "media";
    public string Name => "Multimedia";

    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;

    public async Task StartAsync(CancellationToken ct)
    {
        source.Changed += OnSourceChanged;
        _actionSubscription = bus.Subscribe<ActivityActionInvoked>(OnActionInvoked);
        await source.StartAsync(ct).ConfigureAwait(false);
        Publish();
    }

    public Task StopAsync(CancellationToken ct)
    {
        source.Changed -= OnSourceChanged;
        _actionSubscription?.Dispose();
        lock (_gate)
        {
            _ticker?.Dispose();
            _ticker = null;
            if (_posted)
                bus.Publish(new ActivityCleared(ActivityKey));
            _posted = false;
        }
        return Task.CompletedTask;
    }

    /// <summary>Sesión mostrada ahora (la que reciben las acciones).</summary>
    public string? ShownSessionId
    {
        get { lock (_gate) return _shownSessionId; }
    }

    /// <summary>Sesión elegida por el usuario, si la hay.</summary>
    public string? PinnedSessionId
    {
        get { lock (_gate) return _pinnedSessionId; }
    }

    /// <summary>Sesiones que pueden mostrarse (no detenidas), en el orden del sistema.</summary>
    public static IReadOnlyList<MediaSessionInfo> EligibleSessions(MediaSnapshot snapshot) =>
        snapshot.Sessions.Where(s => s.State != MediaPlaybackState.Stopped).ToList();

    /// <summary>
    /// Selección: la sesión fijada por el usuario si sigue disponible; si no, la actual
    /// del sistema; si no, la primera que se está reproduciendo; si no, la primera con título.
    /// </summary>
    public static MediaSessionInfo? SelectSession(MediaSnapshot snapshot, string? pinnedSessionId = null)
    {
        var sessions = EligibleSessions(snapshot);
        return (pinnedSessionId is null ? null : sessions.FirstOrDefault(s => s.Id == pinnedSessionId))
            ?? sessions.FirstOrDefault(s => s.Id == snapshot.CurrentSessionId)
            ?? sessions.FirstOrDefault(s => s.State == MediaPlaybackState.Playing)
            ?? sessions.FirstOrDefault(s => s.Title is not null);
    }

    /// <summary>Sesión que sigue a <paramref name="currentId"/> en orden circular, o null si solo hay una.</summary>
    public static MediaSessionInfo? NextSession(IReadOnlyList<MediaSessionInfo> sessions, string currentId)
    {
        if (sessions.Count < 2)
            return null;
        var index = 0;
        for (var i = 0; i < sessions.Count; i++)
            if (sessions[i].Id == currentId)
                index = i;
        return sessions[(index + 1) % sessions.Count];
    }

    /// <summary>Muestra la siguiente sesión disponible y la fija como elección del usuario.</summary>
    public void SwitchSession()
    {
        lock (_gate)
        {
            if (_shownSessionId is null)
                return;
            var next = NextSession(EligibleSessions(source.GetSnapshot()), _shownSessionId);
            if (next is null)
                return;
            _pinnedSessionId = next.Id;
            logger.LogInformation("Sesión multimedia elegida por el usuario: {App}", FriendlyAppName(next.SourceApp));
        }
        Publish();
    }

    /// <summary>
    /// Posición estimada: el origen solo informa de vez en cuando, así que mientras
    /// se reproduce se interpola desde la última actualización.
    /// </summary>
    public static TimeSpan? EstimatePosition(MediaSessionInfo session, DateTimeOffset now)
    {
        if (session.Position is not { } position || session.Duration is not { } duration)
            return null;

        if (session.State == MediaPlaybackState.Playing && session.PositionUpdatedAt is { } updated && now > updated)
            position += now - updated;

        return position < TimeSpan.Zero ? TimeSpan.Zero : position > duration ? duration : position;
    }

    /// <param name="nextSession">Siguiente sesión disponible; si existe se ofrece "Cambiar de sesión".</param>
    public static ActivityContent BuildContent(MediaSessionInfo session, DateTimeOffset now, MediaSessionInfo? nextSession = null)
    {
        var playing = session.State == MediaPlaybackState.Playing;
        var position = EstimatePosition(session, now);
        double? progress = position is { } p && session.Duration is { } d && d > TimeSpan.Zero ? p / d : null;

        var actions = new List<ActivityAction>(3);
        if (session.Capabilities.CanPrevious)
            actions.Add(new ActivityAction(ActionPrevious, "", "Anterior"));
        if (session.Capabilities.CanPlayPause)
            actions.Add(playing
                ? new ActivityAction(ActionPlayPause, "", "Pausar", IsPrimary: true)
                : new ActivityAction(ActionPlayPause, "", "Reproducir", IsPrimary: true));
        if (session.Capabilities.CanNext)
            actions.Add(new ActivityAction(ActionNext, "", "Siguiente"));
        if (nextSession is not null)
            actions.Add(new ActivityAction(ActionSwitchSession, "",
                $"Cambiar a {FriendlyAppName(nextSession.SourceApp)}"));

        var app = FriendlyAppName(session.SourceApp);
        var subtitle = session.Title is null ? null : session.Artist ?? app;
        // Con varias sesiones se indica de qué aplicación es la que se ve.
        if (nextSession is not null && subtitle is not null && subtitle != app)
            subtitle = $"{subtitle} · {app}";
        return new ActivityContent(
            Title: session.Title ?? app,
            Subtitle: subtitle,
            Glyph: playing ? "" : "",
            Accent: playing ? ActivityAccent.Green : ActivityAccent.White,
            Progress: progress,
            Trailing: position is { } pos ? Format(pos) : null,
            Actions: actions.Count > 0 ? new ActivityActions(actions) : null);
    }

    /// <summary>Nombre legible a partir del AUMID ("Spotify.exe" → "Spotify").</summary>
    public static string FriendlyAppName(string aumid)
    {
        var name = aumid;
        var bang = name.IndexOf('!');
        if (bang > 0)
            name = name[..bang];
        name = name.Split('\\', '/').Last();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];
        // Paquetes de la Tienda: "Editor.Nombre_hash" → "Nombre".
        var underscore = name.IndexOf('_');
        if (underscore > 0)
            name = name[..underscore];
        var dot = name.LastIndexOf('.');
        if (dot >= 0 && dot < name.Length - 1)
            name = name[(dot + 1)..];
        return name switch
        {
            "" => "Multimedia",
            "MSEdge" => "Microsoft Edge",
            "ZuneMusic" => "Reproductor multimedia",
            _ => name,
        };
    }

    private static string Format(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{(int)t.TotalMinutes}:{t.Seconds:00}";

    private void OnSourceChanged(object? sender, EventArgs e) => Publish();

    private void Publish()
    {
        lock (_gate)
        {
            var snapshot = source.GetSnapshot();
            var eligible = EligibleSessions(snapshot);

            // La elección del usuario caduca cuando su sesión se detiene o se cierra.
            if (_pinnedSessionId is not null && eligible.All(s => s.Id != _pinnedSessionId))
                _pinnedSessionId = null;

            var session = SelectSession(snapshot, _pinnedSessionId);
            if (session is null)
            {
                _shownSessionId = null;
                StopTicker();
                if (_posted)
                {
                    bus.Publish(new ActivityCleared(ActivityKey));
                    _posted = false;
                }
                return;
            }

            if (session.Id != _shownSessionId)
                logger.LogDebug("Sesión multimedia seleccionada: {App}", FriendlyAppName(session.SourceApp));
            _shownSessionId = session.Id;

            bus.Publish(new ActivityPosted(new Activity(
                ActivityKey, Id, EventPriorities.Media, IsPersistent: true, Duration: null,
                BuildContent(session, time.GetUtcNow(), NextSession(eligible, session.Id)))));
            _posted = true;

            // El progreso solo avanza mientras se reproduce y hay duración fiable.
            if (session.State == MediaPlaybackState.Playing && session.Duration is not null)
                _ticker ??= time.CreateTimer(_ => Publish(), null, TickInterval, TickInterval);
            else
                StopTicker();
        }
    }

    private void StopTicker()
    {
        _ticker?.Dispose();
        _ticker = null;
    }

    private void OnActionInvoked(ActivityActionInvoked e)
    {
        if (e.Key != ActivityKey)
            return;
        if (e.ActionId == ActionSwitchSession)
        {
            SwitchSession();
            return;
        }

        var command = e.ActionId switch
        {
            ActionPlayPause => MediaCommand.TogglePlayPause,
            ActionNext => MediaCommand.Next,
            ActionPrevious => MediaCommand.Previous,
            _ => (MediaCommand?)null,
        };
        var sessionId = ShownSessionId;
        if (command is null || sessionId is null)
            return;

        // Siempre sobre la sesión mostrada, nunca sobre otra (criterio de aceptación §5).
        _ = source.ExecuteAsync(sessionId, command.Value, CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync(CancellationToken.None).ConfigureAwait(false);
        await source.DisposeAsync().ConfigureAwait(false);
    }
}
