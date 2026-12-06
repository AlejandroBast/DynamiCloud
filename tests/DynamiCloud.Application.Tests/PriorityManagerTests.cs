using DynamiCloud.Application.Island;
using DynamiCloud.Core.Activities;
using static DynamiCloud.Application.Tests.TestData;

namespace DynamiCloud.Application.Tests;

public class PriorityManagerTests
{
    [Fact]
    public void Empty_input_selects_nothing()
    {
        Assert.Equal(IslandSelection.Empty, PriorityManager.Select([], doNotDisturb: false));
    }

    [Fact]
    public void Highest_persistent_is_primary_and_next_is_secondary()
    {
        var clock = Active(Persistent("clock", EventPriorities.Clock));
        var media = Active(Persistent("media", EventPriorities.Media));
        var timer = Active(Persistent("timer", EventPriorities.Timer));

        var s = PriorityManager.Select([clock, media, timer], false);

        Assert.Same(timer, s.Primary);
        Assert.Same(media, s.Secondary);
        Assert.Null(s.Transient);
    }

    [Fact]
    public void Ties_prefer_most_recent()
    {
        var older = Active(Persistent("a", EventPriorities.Media), DateTimeOffset.UnixEpoch);
        var newer = Active(Persistent("b", EventPriorities.Media), DateTimeOffset.UnixEpoch.AddSeconds(1));

        Assert.Same(newer, PriorityManager.Select([older, newer], false).Primary);
    }

    [Fact]
    public void Highest_transient_wins_and_alert_is_flagged()
    {
        var volume = Active(Transient("volume", EventPriorities.Volume));
        var battery = Active(Transient("battery", EventPriorities.CriticalBattery));

        var s = PriorityManager.Select([volume, battery], false);

        Assert.Same(battery, s.Transient);
        Assert.True(s.TransientIsAlert);
    }

    [Fact]
    public void Do_not_disturb_hides_non_alert_transients()
    {
        var volume = Active(Transient("volume", EventPriorities.Volume));
        Assert.Null(PriorityManager.Select([volume], doNotDisturb: true).Transient);

        var alarm = Active(Transient("alarm", EventPriorities.Alarm));
        Assert.Same(alarm, PriorityManager.Select([volume, alarm], doNotDisturb: true).Transient);
    }
}
