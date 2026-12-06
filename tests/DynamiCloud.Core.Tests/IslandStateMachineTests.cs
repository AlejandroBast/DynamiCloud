using DynamiCloud.Core.Island;

namespace DynamiCloud.Core.Tests;

public class IslandStateMachineTests
{
    [Fact]
    public void Starts_idle()
    {
        var sm = new IslandStateMachine();
        Assert.Equal(IslandState.Idle, sm.Current);
    }

    [Fact]
    public void Expand_and_collapse_return_to_base()
    {
        var sm = new IslandStateMachine();
        sm.SetBase(IslandState.Active);
        sm.Expand();
        Assert.Equal(IslandState.Expanded, sm.Current);
        sm.Collapse();
        Assert.Equal(IslandState.Active, sm.Current);
    }

    [Fact]
    public void Transient_overlays_and_restores_previous_state()
    {
        var sm = new IslandStateMachine();
        sm.SetBase(IslandState.Active);
        sm.Expand();

        Assert.True(sm.ShowTransient(IslandState.Temporary));
        Assert.Equal(IslandState.Temporary, sm.Current);

        sm.DismissTransient();
        Assert.Equal(IslandState.Expanded, sm.Current);
    }

    [Fact]
    public void Base_change_during_transient_applies_after_dismiss()
    {
        var sm = new IslandStateMachine();
        sm.ShowTransient(IslandState.Temporary);
        sm.SetBase(IslandState.Split);
        Assert.Equal(IslandState.Temporary, sm.Current);

        sm.DismissTransient();
        Assert.Equal(IslandState.Split, sm.Current);
    }

    [Fact]
    public void Temporary_does_not_replace_alert()
    {
        var sm = new IslandStateMachine();
        sm.ShowTransient(IslandState.Alert);
        Assert.False(sm.ShowTransient(IslandState.Temporary));
        Assert.Equal(IslandState.Alert, sm.Current);
    }

    [Fact]
    public void Hidden_suppresses_temporary_but_not_alert()
    {
        var sm = new IslandStateMachine();
        sm.SetBase(IslandState.Hidden);

        sm.ShowTransient(IslandState.Temporary);
        Assert.Equal(IslandState.Hidden, sm.Current);

        sm.ShowTransient(IslandState.Alert);
        Assert.Equal(IslandState.Alert, sm.Current);
    }

    [Fact]
    public void Cannot_expand_while_hidden()
    {
        var sm = new IslandStateMachine();
        sm.SetBase(IslandState.Hidden);
        sm.Expand();
        Assert.False(sm.IsExpanded);
        Assert.Equal(IslandState.Hidden, sm.Current);
    }

    [Fact]
    public void Raises_event_only_when_visible_state_changes()
    {
        var sm = new IslandStateMachine();
        var events = new List<IslandStateChangedEventArgs>();
        sm.StateChanged += (_, e) => events.Add(e);

        sm.SetBase(IslandState.Idle);
        sm.SetBase(IslandState.Active);
        sm.SetBase(IslandState.Active);

        var e = Assert.Single(events);
        Assert.Equal(IslandState.Idle, e.Previous);
        Assert.Equal(IslandState.Active, e.Current);
    }

    [Theory]
    [InlineData(IslandState.Expanded)]
    [InlineData(IslandState.Temporary)]
    [InlineData(IslandState.Alert)]
    public void SetBase_rejects_non_base_states(IslandState state)
    {
        var sm = new IslandStateMachine();
        Assert.Throws<ArgumentException>(() => sm.SetBase(state));
    }

    [Fact]
    public void ShowTransient_rejects_non_transient_states()
    {
        var sm = new IslandStateMachine();
        Assert.Throws<ArgumentException>(() => sm.ShowTransient(IslandState.Active));
    }
}
