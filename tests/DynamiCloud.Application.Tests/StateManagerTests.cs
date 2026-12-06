using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Island;
using static DynamiCloud.Application.Tests.TestData;

namespace DynamiCloud.Application.Tests;

public class StateManagerTests
{
    [Fact]
    public void Base_state_follows_persistent_activities()
    {
        using var h = new CoreHarness();
        Assert.Equal(IslandState.Idle, h.State.Current.State);

        h.Post(Persistent("media", EventPriorities.Media));
        Assert.Equal(IslandState.Active, h.State.Current.State);

        h.Post(Persistent("timer", EventPriorities.Timer));
        Assert.Equal(IslandState.Split, h.State.Current.State);
        Assert.Equal("timer", h.State.Current.Primary?.Key);
        Assert.Equal("media", h.State.Current.Secondary?.Key);
    }

    [Fact]
    public void Transient_shows_then_returns_to_previous_state_on_expiry()
    {
        using var h = new CoreHarness();
        h.Post(Persistent("media", EventPriorities.Media));
        h.Post(Transient("volume", EventPriorities.Volume, TimeSpan.FromSeconds(2)));

        Assert.Equal(IslandState.Temporary, h.State.Current.State);
        Assert.Equal("volume", h.State.Current.Transient?.Key);

        h.Time.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(IslandState.Active, h.State.Current.State);
        Assert.Null(h.State.Current.Transient);
    }

    [Fact]
    public void High_priority_transient_is_an_alert()
    {
        using var h = new CoreHarness();
        h.Post(Transient("battery", EventPriorities.CriticalBattery, TimeSpan.FromSeconds(5)));
        Assert.Equal(IslandState.Alert, h.State.Current.State);
    }

    [Fact]
    public void Activate_expands_and_collapses_primary()
    {
        using var h = new CoreHarness();
        h.State.Activate();
        Assert.Equal(IslandState.Idle, h.State.Current.State); // nada que expandir

        h.Post(Persistent("media", EventPriorities.Media));
        h.State.Activate();
        Assert.Equal(IslandState.Expanded, h.State.Current.State);
        h.State.Activate();
        Assert.Equal(IslandState.Active, h.State.Current.State);
    }

    [Fact]
    public void Activate_on_transient_dismisses_it()
    {
        using var h = new CoreHarness();
        h.Post(Persistent("media", EventPriorities.Media));
        h.Post(Transient("volume", EventPriorities.Volume, TimeSpan.FromSeconds(5)));

        h.State.Activate();

        Assert.Equal(IslandState.Active, h.State.Current.State);
        Assert.DoesNotContain(h.Activities.Snapshot(), a => a.Key == "volume");
    }

    [Fact]
    public void Expanded_collapses_when_primary_disappears()
    {
        using var h = new CoreHarness();
        h.Post(Persistent("media", EventPriorities.Media));
        h.State.Activate();
        h.Activities.Clear("media");

        Assert.Equal(IslandState.Idle, h.State.Current.State);

        h.Post(Persistent("media", EventPriorities.Media));
        Assert.Equal(IslandState.Active, h.State.Current.State);
    }

    [Fact]
    public void Hidden_lets_only_alerts_through()
    {
        using var h = new CoreHarness();
        h.Post(Persistent("media", EventPriorities.Media));
        h.State.SetHidden(true);
        Assert.Equal(IslandState.Hidden, h.State.Current.State);

        h.Post(Transient("volume", EventPriorities.Volume));
        Assert.Equal(IslandState.Hidden, h.State.Current.State);
        Assert.Null(h.State.Current.Transient);

        h.Post(Transient("battery", EventPriorities.CriticalBattery));
        Assert.Equal(IslandState.Alert, h.State.Current.State);

        h.State.SetHidden(false);
        h.Activities.Clear("battery");
        Assert.Equal(IslandState.Temporary, h.State.Current.State);
    }

    [Fact]
    public void Hide_reasons_combine_until_all_are_cleared()
    {
        using var h = new CoreHarness();
        h.Post(Persistent("media", EventPriorities.Media));

        h.State.SetHidden(HideReason.Fullscreen, true);
        h.State.SetHidden(HideReason.User, true);
        h.State.SetHidden(HideReason.User, false); // "Ocultar 3 s" termina durante el juego
        Assert.Equal(IslandState.Hidden, h.State.Current.State);
        Assert.Equal(HideReason.Fullscreen, h.State.HiddenBy);

        h.State.SetHidden(HideReason.Fullscreen, false);
        Assert.Equal(IslandState.Active, h.State.Current.State);
        Assert.False(h.State.IsHidden);
    }

    [Fact]
    public void Toggle_user_hidden_keeps_other_reasons()
    {
        using var h = new CoreHarness();
        h.Post(Persistent("media", EventPriorities.Media));
        h.State.SetHidden(HideReason.Fullscreen, true);

        Assert.True(h.State.ToggleUserHidden());
        Assert.Equal(HideReason.Fullscreen | HideReason.User, h.State.HiddenBy);

        Assert.False(h.State.ToggleUserHidden());
        Assert.Equal(HideReason.Fullscreen, h.State.HiddenBy);

        h.State.SetHidden(HideReason.Fullscreen, false);
        Assert.Equal(IslandState.Active, h.State.Current.State);
    }

    [Fact]
    public void Alerts_show_over_fullscreen()
    {
        using var h = new CoreHarness();
        h.State.SetHidden(HideReason.Fullscreen, true);
        h.Post(Transient("alarm", EventPriorities.Alarm));
        Assert.Equal(IslandState.Alert, h.State.Current.State);
    }

    [Fact]
    public void Do_not_disturb_suppresses_temporary_events()
    {
        using var h = new CoreHarness();
        h.State.SetDoNotDisturb(true);
        h.Post(Transient("volume", EventPriorities.Volume));
        Assert.Equal(IslandState.Idle, h.State.Current.State);
    }

    [Fact]
    public void Publishes_only_when_presentation_changes()
    {
        using var h = new CoreHarness();
        h.Post(Persistent("media", EventPriorities.Media, "A"));
        h.Post(Persistent("media", EventPriorities.Media, "A"));
        h.Post(Persistent("media", EventPriorities.Media, "B"));

        // A -> Active, mismo contenido sin cambio, B cambia contenido.
        Assert.Equal(2, h.Presentations.Count);
        Assert.Equal("B", h.Presentations[^1].Primary?.Content.Title);
    }
}
