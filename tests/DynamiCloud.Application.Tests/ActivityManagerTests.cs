using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using static DynamiCloud.Application.Tests.TestData;

namespace DynamiCloud.Application.Tests;

public class ActivityManagerTests
{
    [Fact]
    public void Same_key_replaces_previous_activity()
    {
        using var h = new CoreHarness();
        h.Post(Persistent("media", EventPriorities.Media, "A"));
        h.Post(Persistent("media", EventPriorities.Media, "B"));

        var only = Assert.Single(h.Activities.Snapshot());
        Assert.Equal("B", only.Content.Title);
    }

    [Fact]
    public void Transient_expires_after_its_duration()
    {
        using var h = new CoreHarness();
        h.Post(Transient("volume", EventPriorities.Volume, TimeSpan.FromSeconds(2)));

        h.Time.Advance(TimeSpan.FromSeconds(1.9));
        Assert.Single(h.Activities.Snapshot());

        h.Time.Advance(TimeSpan.FromSeconds(0.2));
        Assert.Empty(h.Activities.Snapshot());
    }

    [Fact]
    public void Transient_without_duration_uses_default()
    {
        using var h = new CoreHarness();
        h.Post(Transient("x", EventPriorities.Notification));

        h.Time.Advance(EventPriorities.DefaultTransientDuration - TimeSpan.FromMilliseconds(1));
        Assert.Single(h.Activities.Snapshot());
        h.Time.Advance(TimeSpan.FromMilliseconds(2));
        Assert.Empty(h.Activities.Snapshot());
    }

    [Fact]
    public void Reposting_restarts_expiration()
    {
        using var h = new CoreHarness();
        h.Post(Transient("volume", EventPriorities.Volume, TimeSpan.FromSeconds(2)));
        h.Time.Advance(TimeSpan.FromSeconds(1.5));
        h.Post(Transient("volume", EventPriorities.Volume, TimeSpan.FromSeconds(2)));

        h.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Single(h.Activities.Snapshot());

        h.Time.Advance(TimeSpan.FromSeconds(1.1));
        Assert.Empty(h.Activities.Snapshot());
    }

    [Fact]
    public void Persistent_never_expires_without_duration()
    {
        using var h = new CoreHarness();
        h.Post(Persistent("media", EventPriorities.Media));
        h.Time.Advance(TimeSpan.FromHours(1));
        Assert.Single(h.Activities.Snapshot());
    }

    [Fact]
    public void Clear_removes_and_publishes_change()
    {
        using var h = new CoreHarness();
        var changes = new List<ActivitiesChanged>();
        h.Bus.Subscribe<ActivitiesChanged>(changes.Add);

        h.Post(Persistent("media", EventPriorities.Media));
        h.Bus.Publish(new ActivityCleared("media"));
        h.Bus.Publish(new ActivityCleared("missing"));

        Assert.Equal(2, changes.Count);
        Assert.Empty(changes[^1].Active);
    }
}
