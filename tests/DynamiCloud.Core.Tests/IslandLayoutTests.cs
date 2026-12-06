using DynamiCloud.Core.Island;

namespace DynamiCloud.Core.Tests;

public class IslandLayoutTests
{
    [Theory]
    [InlineData(IslandState.Idle, 130, 30)]
    [InlineData(IslandState.Active, 220, 36)]
    [InlineData(IslandState.Expanded, 340, 160)]
    [InlineData(IslandState.Temporary, 280, 42)]
    [InlineData(IslandState.Alert, 280, 48)]
    public void Sizes_match_specification(IslandState state, double width, double height)
    {
        Assert.Equal(new IslandSize(width, height), IslandLayout.SizeFor(state));
    }

    [Fact]
    public void Every_state_fits_inside_max_size()
    {
        foreach (var state in Enum.GetValues<IslandState>())
        {
            var size = IslandLayout.SizeFor(state);
            Assert.True(size.Width <= IslandLayout.Max.Width, $"{state} width");
            Assert.True(size.Height <= IslandLayout.Max.Height, $"{state} height");
        }
    }

    [Theory]
    [InlineData(30, 15)]
    [InlineData(48, 24)]
    [InlineData(160, IslandLayout.MaxCornerRadius)]
    [InlineData(0, 0)]
    public void Corner_radius_is_capsule_then_capped(double height, double expected)
    {
        Assert.Equal(expected, IslandLayout.CornerRadiusFor(height));
    }

    [Fact]
    public void Motion_durations_follow_specification()
    {
        Assert.Equal(400, IslandMotion.DurationFor(IslandState.Idle, IslandState.Expanded).TotalMilliseconds);
        Assert.Equal(350, IslandMotion.DurationFor(IslandState.Expanded, IslandState.Active).TotalMilliseconds);
        Assert.Equal(300, IslandMotion.DurationFor(IslandState.Idle, IslandState.Active).TotalMilliseconds);
        Assert.Equal(280, IslandMotion.DurationFor(IslandState.Active, IslandState.Alert).TotalMilliseconds);
    }
}
