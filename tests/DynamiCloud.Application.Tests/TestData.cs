using DynamiCloud.Application.Activities;
using DynamiCloud.Application.Events;
using DynamiCloud.Application.Island;
using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace DynamiCloud.Application.Tests;

internal static class TestData
{
    public static Activity Persistent(string key, int priority, string title = "x") =>
        new(key, "test", priority, IsPersistent: true, Duration: null, new ActivityContent(title));

    public static Activity Transient(string key, int priority, TimeSpan? duration = null, string title = "x") =>
        new(key, "test", priority, IsPersistent: false, duration, new ActivityContent(title));

    public static ActiveActivity Active(Activity activity, DateTimeOffset? postedAt = null) =>
        new(activity, postedAt ?? DateTimeOffset.UnixEpoch, null);
}

/// <summary>Núcleo completo sobre un reloj simulado.</summary>
internal sealed class CoreHarness : IDisposable
{
    public FakeTimeProvider Time { get; } = new();
    public EventBus Bus { get; } = new(NullLogger<EventBus>.Instance);
    public ActivityManager Activities { get; }
    public StateManager State { get; }
    public List<IslandPresentationChanged> Presentations { get; } = [];

    public CoreHarness()
    {
        Activities = new ActivityManager(Bus, Time, NullLogger<ActivityManager>.Instance);
        State = new StateManager(Bus, NullLogger<StateManager>.Instance);
        Bus.Subscribe<IslandPresentationChanged>(Presentations.Add);
    }

    public void Post(Activity activity) => Bus.Publish(new ActivityPosted(activity));

    public void Dispose()
    {
        State.Dispose();
        Activities.Dispose();
    }
}
