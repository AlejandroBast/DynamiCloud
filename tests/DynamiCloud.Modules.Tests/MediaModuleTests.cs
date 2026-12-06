using DynamiCloud.Application.Events;
using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Modules.Media;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace DynamiCloud.Modules.Tests;

public class MediaModuleTests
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

    private static MediaSessionInfo Session(string id, MediaPlaybackState state, string? title = "Tema",
        MediaCapabilities? caps = null, TimeSpan? position = null, TimeSpan? duration = null, DateTimeOffset? updated = null) =>
        new(id, id + ".exe", title, "Artista", state, caps ?? AllControls, position, duration, updated);

    private readonly FakeSource _source = new();
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-12-06T10:00:00Z"));
    private readonly EventBus _bus = new(NullLogger<EventBus>.Instance);
    private readonly List<object> _events = [];
    private readonly MediaModule _module;

    public MediaModuleTests()
    {
        _bus.Subscribe<ActivityPosted>(_events.Add);
        _bus.Subscribe<ActivityCleared>(_events.Add);
        _module = new MediaModule(_source, _bus, _time, NullLogger<MediaModule>.Instance);
    }

    private ActivityContent LastContent() =>
        _events.OfType<ActivityPosted>().Last().Activity.Content;

    [Fact]
    public void Prefers_system_current_session_then_playing()
    {
        var a = Session("a", MediaPlaybackState.Paused);
        var b = Session("b", MediaPlaybackState.Playing);

        Assert.Same(a, MediaModule.SelectSession(new MediaSnapshot([a, b], "a")));
        Assert.Same(b, MediaModule.SelectSession(new MediaSnapshot([a, b], null)));
        Assert.Null(MediaModule.SelectSession(new MediaSnapshot([Session("c", MediaPlaybackState.Stopped)], "c")));
    }

    [Fact]
    public void Position_is_interpolated_only_while_playing_and_clamped()
    {
        var t0 = DateTimeOffset.Parse("2026-12-06T10:00:00Z");
        var playing = Session("a", MediaPlaybackState.Playing, position: TimeSpan.FromSeconds(10),
            duration: TimeSpan.FromSeconds(60), updated: t0);

        Assert.Equal(TimeSpan.FromSeconds(15), MediaModule.EstimatePosition(playing, t0.AddSeconds(5)));
        Assert.Equal(TimeSpan.FromSeconds(60), MediaModule.EstimatePosition(playing, t0.AddMinutes(5)));

        var paused = playing with { State = MediaPlaybackState.Paused };
        Assert.Equal(TimeSpan.FromSeconds(10), MediaModule.EstimatePosition(paused, t0.AddSeconds(5)));
    }

    [Fact]
    public void Without_duration_there_is_no_progress()
    {
        var content = MediaModule.BuildContent(Session("a", MediaPlaybackState.Playing), DateTimeOffset.UtcNow);
        Assert.Null(content.Progress);
        Assert.Null(content.Trailing);
    }

    [Fact]
    public void Only_supported_actions_are_offered()
    {
        var caps = new MediaCapabilities(CanPlayPause: true, CanNext: false, CanPrevious: false);
        var content = MediaModule.BuildContent(Session("a", MediaPlaybackState.Playing, caps: caps), DateTimeOffset.UtcNow);

        var action = Assert.Single(content.Actions!.Items);
        Assert.Equal(MediaModule.ActionPlayPause, action.Id);
        Assert.Equal("Pausar", action.Label);
    }

    [Fact]
    public void Missing_title_shows_app_name_without_inventing_metadata()
    {
        var content = MediaModule.BuildContent(Session("Spotify", MediaPlaybackState.Playing, title: null), DateTimeOffset.UtcNow);
        Assert.Equal("Spotify", content.Title);
        Assert.Null(content.Subtitle);
    }

    [Theory]
    [InlineData("Spotify.exe", "Spotify")]
    [InlineData("MSEdge", "Microsoft Edge")]
    [InlineData("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic", "Reproductor multimedia")]
    [InlineData("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "SpotifyMusic")]
    [InlineData("", "Multimedia")]
    public void Friendly_app_names(string aumid, string expected)
    {
        Assert.Equal(expected, MediaModule.FriendlyAppName(aumid));
    }

    [Fact]
    public async Task Publishes_and_clears_activity_as_sessions_come_and_go()
    {
        await _module.StartAsync(CancellationToken.None);
        Assert.Empty(_events);

        _source.Set(new MediaSnapshot([Session("a", MediaPlaybackState.Playing)], "a"));
        Assert.Equal("Tema", LastContent().Title);

        _source.Set(MediaSnapshot.Empty);
        Assert.IsType<ActivityCleared>(_events.Last());
    }

    [Fact]
    public async Task Actions_go_to_the_shown_session_only()
    {
        await _module.StartAsync(CancellationToken.None);
        var shown = Session("shown", MediaPlaybackState.Playing);
        var other = Session("other", MediaPlaybackState.Playing);
        _source.Set(new MediaSnapshot([other, shown], "shown"));

        _bus.Publish(new ActivityActionInvoked(MediaModule.ActivityKey, MediaModule.ActionNext));
        _bus.Publish(new ActivityActionInvoked("otra-actividad", MediaModule.ActionNext));

        var executed = Assert.Single(_source.Executed);
        Assert.Equal(("shown", MediaCommand.Next), executed);
    }

    [Fact]
    public async Task Progress_ticks_while_playing()
    {
        await _module.StartAsync(CancellationToken.None);
        _source.Set(new MediaSnapshot([Session("a", MediaPlaybackState.Playing,
            position: TimeSpan.Zero, duration: TimeSpan.FromSeconds(100), updated: _time.GetUtcNow())], "a"));
        var before = _events.Count;

        _time.Advance(TimeSpan.FromSeconds(3));

        Assert.True(_events.Count >= before + 3);
        Assert.Equal("0:03", LastContent().Trailing);
    }

    private static IEnumerable<string> ActionIds(ActivityContent content) =>
        content.Actions?.Items.Select(a => a.Id) ?? [];

    [Fact]
    public async Task Single_session_offers_no_switch()
    {
        await _module.StartAsync(CancellationToken.None);
        _source.Set(new MediaSnapshot([Session("a", MediaPlaybackState.Playing)], "a"));

        Assert.DoesNotContain(MediaModule.ActionSwitchSession, ActionIds(LastContent()));
        Assert.Equal("Artista", LastContent().Subtitle);
    }

    [Fact]
    public async Task Several_sessions_offer_switch_and_name_the_app()
    {
        await _module.StartAsync(CancellationToken.None);
        _source.Set(new MediaSnapshot(
            [Session("Spotify", MediaPlaybackState.Playing), Session("Brave", MediaPlaybackState.Paused)], "Spotify"));

        var content = LastContent();
        var action = content.Actions!.Items.Single(a => a.Id == MediaModule.ActionSwitchSession);
        Assert.Equal("Cambiar a Brave", action.Label);
        Assert.Equal("Artista · Spotify", content.Subtitle);
    }

    [Fact]
    public async Task Switch_pins_the_next_session_and_actions_follow_it()
    {
        await _module.StartAsync(CancellationToken.None);
        var a = Session("a", MediaPlaybackState.Playing);
        var b = Session("b", MediaPlaybackState.Paused);
        _source.Set(new MediaSnapshot([a, b], "a"));

        _bus.Publish(new ActivityActionInvoked(MediaModule.ActivityKey, MediaModule.ActionSwitchSession));
        Assert.Equal("b", _module.ShownSessionId);
        Assert.Equal("b", _module.PinnedSessionId);

        // Aunque el sistema siga marcando "a" como actual, se respeta la elección.
        _source.Set(new MediaSnapshot([a, b with { Title = "Otro tema" }], "a"));
        Assert.Equal("Otro tema", LastContent().Title);

        _bus.Publish(new ActivityActionInvoked(MediaModule.ActivityKey, MediaModule.ActionPlayPause));
        Assert.Equal(("b", MediaCommand.TogglePlayPause), Assert.Single(_source.Executed));

        // Circular: de "b" vuelve a "a".
        _module.SwitchSession();
        Assert.Equal("a", _module.ShownSessionId);
    }

    [Fact]
    public async Task Pin_expires_when_its_session_stops()
    {
        await _module.StartAsync(CancellationToken.None);
        var a = Session("a", MediaPlaybackState.Playing);
        var b = Session("b", MediaPlaybackState.Playing);
        _source.Set(new MediaSnapshot([a, b], "a"));
        _module.SwitchSession();
        Assert.Equal("b", _module.ShownSessionId);

        _source.Set(new MediaSnapshot([a, b with { State = MediaPlaybackState.Stopped }], "a"));
        Assert.Null(_module.PinnedSessionId);
        Assert.Equal("a", _module.ShownSessionId);

        // Si "b" vuelve, no se recupera la elección antigua: manda el sistema.
        _source.Set(new MediaSnapshot([a, b], "a"));
        Assert.Equal("a", _module.ShownSessionId);
    }

    [Fact]
    public void Next_session_is_circular_and_null_with_one()
    {
        var a = Session("a", MediaPlaybackState.Playing);
        var b = Session("b", MediaPlaybackState.Paused);
        var c = Session("c", MediaPlaybackState.Paused);

        Assert.Same(b, MediaModule.NextSession([a, b, c], "a"));
        Assert.Same(a, MediaModule.NextSession([a, b, c], "c"));
        Assert.Null(MediaModule.NextSession([a], "a"));
    }

    [Fact]
    public void Pinned_session_wins_over_system_current()
    {
        var a = Session("a", MediaPlaybackState.Playing);
        var b = Session("b", MediaPlaybackState.Paused);
        Assert.Same(b, MediaModule.SelectSession(new MediaSnapshot([a, b], "a"), "b"));
        Assert.Same(a, MediaModule.SelectSession(new MediaSnapshot([a, b], "a"), "gone"));
    }

    [Fact]
    public void Equal_actions_compare_by_value()
    {
        var a = new ActivityActions([new ActivityAction("x", "g", "l")]);
        var b = new ActivityActions([new ActivityAction("x", "g", "l")]);
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }
}
