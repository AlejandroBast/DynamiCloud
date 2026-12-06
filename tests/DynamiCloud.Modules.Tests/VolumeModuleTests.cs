using DynamiCloud.Application.Events;
using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Modules.Volume;
using Microsoft.Extensions.Logging.Abstractions;

namespace DynamiCloud.Modules.Tests;

public class VolumeModuleTests
{
    private sealed class FakeAudio : IAudioEndpointSource
    {
        public event EventHandler<AudioState>? VolumeChanged;
        public event EventHandler<AudioState>? DeviceChanged;
        public AudioState? Current { get; set; } = new(0.5f, false, "Altavoces");

        public Task StartAsync(CancellationToken ct) => Task.CompletedTask;
        public void Volume(AudioState s) { Current = s; VolumeChanged?.Invoke(this, s); }
        public void Device(AudioState s) { Current = s; DeviceChanged?.Invoke(this, s); }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private readonly FakeAudio _audio = new();
    private readonly EventBus _bus = new(NullLogger<EventBus>.Instance);
    private readonly List<Activity> _posted = [];
    private readonly VolumeModule _module;

    public VolumeModuleTests()
    {
        _bus.Subscribe<ActivityPosted>(e => _posted.Add(e.Activity));
        _module = new VolumeModule(_audio, _bus, NullLogger<VolumeModule>.Instance);
    }

    [Fact]
    public async Task Initial_state_is_not_announced()
    {
        await _module.StartAsync(CancellationToken.None);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task Volume_change_posts_grouped_transient()
    {
        await _module.StartAsync(CancellationToken.None);
        _audio.Volume(new AudioState(0.6f, false, "Altavoces"));
        _audio.Volume(new AudioState(0.7f, false, "Altavoces"));

        Assert.Equal(2, _posted.Count);
        Assert.All(_posted, a => Assert.Equal(VolumeModule.ActivityKey, a.Key));
        var last = _posted[^1];
        Assert.False(last.IsPersistent);
        Assert.Equal(EventPriorities.Volume, last.Priority);
        Assert.Equal("70%", last.Content.Trailing);
        Assert.Equal(0.7, last.Content.Progress!.Value, 3);
    }

    [Fact]
    public async Task Changes_that_do_not_alter_percent_or_mute_are_ignored()
    {
        await _module.StartAsync(CancellationToken.None);
        _audio.Volume(new AudioState(0.501f, false, "Altavoces"));
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task Mute_shows_muted_without_progress()
    {
        await _module.StartAsync(CancellationToken.None);
        _audio.Volume(new AudioState(0.5f, true, "Altavoces"));

        var content = Assert.Single(_posted).Content;
        Assert.Equal("Silenciado", content.Title);
        Assert.Null(content.Progress);
    }

    [Fact]
    public async Task Device_change_shows_device_name()
    {
        await _module.StartAsync(CancellationToken.None);
        _audio.Device(new AudioState(0.3f, false, "Auriculares"));

        var activity = Assert.Single(_posted);
        Assert.Equal("Auriculares", activity.Content.Title);
        Assert.Equal(VolumeModule.DeviceDisplay, activity.Duration);
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(20, "")]
    [InlineData(50, "")]
    [InlineData(100, "")]
    public void Glyph_follows_level(int percent, string glyph)
    {
        Assert.Equal(glyph, VolumeModule.GlyphFor(percent));
    }
}
