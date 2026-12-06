using DynamiCloud.Application.Events;
using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Settings;
using DynamiCloud.Modules.Media;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace DynamiCloud.Modules.Tests;

/// <summary>Selección avanzada: aplicación fijada, aplicaciones ignoradas y elección manual.</summary>
public class MediaSelectionTests
{
    private static readonly MediaCapabilities AllControls = new(true, true, true);

    private sealed class FakeSource : IMediaSessionSource
    {
        public MediaSnapshot Snapshot { get; set; } = MediaSnapshot.Empty;
        public List<(string Session, MediaCommand Command)> Executed { get; } = [];
        public event EventHandler? Changed;

        public void Set(MediaSnapshot snapshot)
        {
            Snapshot = snapshot;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public Task StartAsync(CancellationToken ct) => Task.CompletedTask;
        public MediaSnapshot GetSnapshot() => Snapshot;

        public Task<bool> ExecuteAsync(string sessionId, MediaCommand command, CancellationToken ct)
        {
            Executed.Add((sessionId, command));
            return Task.FromResult(true);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class MemoryStore : ISettingsStore
    {
        public AppSettings Current { get; private set; } = AppSettings.Default;
        public event EventHandler<AppSettings>? Changed;

        public void Update(Func<AppSettings, AppSettings> change)
        {
            var next = change(Current).Normalize();
            if (next == Current)
                return;
            Current = next;
            Changed?.Invoke(this, next);
        }

        public void SetMedia(MediaSettings media) => Update(s => s with { Media = media });
    }

    private static MediaSessionInfo Session(string id, MediaPlaybackState state, string? app = null) =>
        new(id, app ?? id + ".exe", "Tema " + id, "Artista", state, AllControls);

    private static readonly MediaSessionInfo Spotify = Session("spotify", MediaPlaybackState.Paused, "Spotify.exe");
    private static readonly MediaSessionInfo Edge = Session("edge", MediaPlaybackState.Playing, "MSEdge");
    private static readonly MediaSessionInfo Vlc = Session("vlc", MediaPlaybackState.Playing, "VLC.exe");

    private readonly FakeSource _source = new();
    private readonly MemoryStore _store = new();
    private readonly EventBus _bus = new(NullLogger<EventBus>.Instance);
    private readonly List<ActivityPosted> _posted = [];
    private readonly List<ActivityCleared> _cleared = [];
    private readonly MediaModule _module;

    public MediaSelectionTests()
    {
        _bus.Subscribe<ActivityPosted>(_posted.Add);
        _bus.Subscribe<ActivityCleared>(_cleared.Add);
        _module = new MediaModule(_source, _bus, new FakeTimeProvider(DateTimeOffset.Parse("2026-12-06T10:00:00Z")),
            NullLogger<MediaModule>.Instance, _store);
    }

    private async Task StartWith(params MediaSessionInfo[] sessions)
    {
        _source.Snapshot = new MediaSnapshot(sessions, sessions.FirstOrDefault()?.Id);
        await _module.StartAsync(CancellationToken.None);
    }

    // ---------------------------------------------------------------- Reglas puras

    [Fact]
    public void Preferred_app_wins_over_system_current()
    {
        var prefs = new MediaSettings { PreferredApp = "spotify.EXE" }; // sin distinguir mayúsculas
        var snapshot = new MediaSnapshot([Edge, Spotify], Edge.Id);

        Assert.Same(Spotify, MediaModule.SelectSession(snapshot, preferences: prefs));
    }

    [Fact]
    public void Among_sessions_of_the_preferred_app_the_playing_one_wins()
    {
        var paused = Session("tab1", MediaPlaybackState.Paused, "MSEdge");
        var playing = Session("tab2", MediaPlaybackState.Playing, "MSEdge");
        var prefs = new MediaSettings { PreferredApp = "MSEdge" };

        Assert.Same(playing, MediaModule.SelectSession(new MediaSnapshot([paused, playing, Vlc], Vlc.Id), preferences: prefs));
    }

    [Fact]
    public void Preferred_app_without_session_falls_back_to_automatic()
    {
        var prefs = new MediaSettings { PreferredApp = "Spotify.exe" };
        Assert.Same(Vlc, MediaModule.SelectSession(new MediaSnapshot([Edge, Vlc], Vlc.Id), preferences: prefs));
    }

    [Fact]
    public void Manual_choice_wins_over_preferred_app()
    {
        var prefs = new MediaSettings { PreferredApp = "Spotify.exe" };
        Assert.Same(Vlc, MediaModule.SelectSession(new MediaSnapshot([Spotify, Vlc], Spotify.Id), Vlc.Id, prefs));
    }

    [Fact]
    public void Ignored_apps_are_never_shown_nor_offered()
    {
        var prefs = new MediaSettings { IgnoredApps = ["msedge"] };
        var snapshot = new MediaSnapshot([Edge, Spotify], Edge.Id);

        Assert.Same(Spotify, MediaModule.SelectSession(snapshot, preferences: prefs));
        Assert.Same(Spotify, MediaModule.SelectSession(snapshot, Edge.Id, prefs)); // ni siquiera elegida a mano
        Assert.Equal([Spotify], MediaModule.EligibleSessions(snapshot, prefs));
        Assert.Null(MediaModule.SelectSession(new MediaSnapshot([Edge], Edge.Id), preferences: prefs));
    }

    // ---------------------------------------------------------------- Módulo

    [Fact]
    public async Task Lists_sessions_with_the_shown_one_marked()
    {
        await StartWith(Spotify, Edge);

        var sessions = _module.GetSessions();

        Assert.Equal(["spotify", "edge"], sessions.Select(s => s.Id));
        Assert.Equal(["Spotify", "Microsoft Edge"], sessions.Select(s => s.AppName));
        Assert.True(sessions[0].IsShown);
        Assert.False(sessions[1].IsShown);
        Assert.True(sessions[1].IsPlaying);
        Assert.Equal("Tema spotify", sessions[0].Title);
    }

    [Fact]
    public async Task Choosing_a_session_shows_it_and_actions_follow()
    {
        await StartWith(Spotify, Edge);

        _module.ChooseSession("edge");
        _bus.Publish(new ActivityActionInvoked(MediaModule.ActivityKey, MediaModule.ActionPlayPause));

        Assert.Equal("edge", _module.ShownSessionId);
        Assert.Equal("Tema edge", _posted.Last().Activity.Content.Title);
        Assert.Equal([("edge", MediaCommand.TogglePlayPause)], _source.Executed);
    }

    [Fact]
    public async Task Choosing_an_unknown_or_ignored_session_does_nothing()
    {
        _store.SetMedia(new MediaSettings { IgnoredApps = ["MSEdge"] });
        await StartWith(Spotify, Edge);

        _module.ChooseSession("edge");
        _module.ChooseSession("nope");

        Assert.Equal("spotify", _module.ShownSessionId);
        Assert.Null(_module.PinnedSessionId);
    }

    [Fact]
    public async Task Fixing_an_app_takes_effect_immediately_and_replaces_the_manual_choice()
    {
        await StartWith(Spotify, Edge, Vlc);
        _module.ChooseSession("vlc");

        _store.SetMedia(new MediaSettings { PreferredApp = "MSEdge" });

        Assert.Null(_module.PinnedSessionId);
        Assert.Equal("edge", _module.ShownSessionId);
        Assert.Equal("Tema edge", _posted.Last().Activity.Content.Title);
    }

    [Fact]
    public async Task Ignoring_the_shown_app_switches_to_another_or_clears()
    {
        await StartWith(Spotify);

        _store.SetMedia(new MediaSettings { IgnoredApps = ["Spotify.exe"] });

        Assert.Null(_module.ShownSessionId);
        Assert.Single(_cleared);
    }

    [Fact]
    public async Task Switch_skips_ignored_apps()
    {
        _store.SetMedia(new MediaSettings { IgnoredApps = ["MSEdge"] });
        await StartWith(Spotify, Edge, Vlc);

        _module.SwitchSession();

        Assert.Equal("vlc", _module.ShownSessionId);
    }

    [Fact]
    public async Task Unrelated_setting_changes_do_not_republish()
    {
        await StartWith(Spotify);
        var before = _posted.Count;

        _store.Update(s => s with { Behavior = s.Behavior with { DoNotDisturb = true } });

        Assert.Equal(before, _posted.Count);
    }

    [Fact]
    public async Task Remembers_apps_seen_for_the_settings_panel()
    {
        await StartWith(Spotify);
        _source.Set(new MediaSnapshot([Vlc], Vlc.Id));
        _source.Set(MediaSnapshot.Empty);

        Assert.Equal(["Spotify.exe", "VLC.exe"], _module.SeenApps);
    }
}
