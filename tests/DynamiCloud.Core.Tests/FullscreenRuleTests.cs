using DynamiCloud.Core.Island;

namespace DynamiCloud.Core.Tests;

public class FullscreenRuleTests
{
    private static readonly PixelRect Monitor = new(0, 0, 1920, 1080);

    [Fact]
    public void Window_covering_the_monitor_is_fullscreen() =>
        Assert.True(FullscreenRule.IsFullscreen(Monitor, Monitor, "Chrome_WidgetWin_1"));

    [Fact]
    public void Invisible_borders_within_tolerance_count() =>
        Assert.True(FullscreenRule.IsFullscreen(new PixelRect(-1, -1, 1921, 1081), Monitor, "App"));

    [Fact]
    public void Maximized_window_leaves_the_taskbar_visible() =>
        Assert.False(FullscreenRule.IsFullscreen(new PixelRect(0, 0, 1920, 1032), Monitor, "App"));

    [Theory]
    [InlineData("Progman")]
    [InlineData("WorkerW")]
    [InlineData("Shell_TrayWnd")]
    public void Desktop_and_shell_never_count(string windowClass) =>
        Assert.False(FullscreenRule.IsFullscreen(Monitor, Monitor, windowClass));

    [Fact]
    public void Works_on_secondary_monitor_coordinates()
    {
        var second = new PixelRect(1920, -200, 4480, 1240);
        Assert.True(FullscreenRule.IsFullscreen(second, second, "Game"));
        Assert.False(FullscreenRule.IsFullscreen(Monitor, second, "Game"));
    }

    [Fact]
    public void Empty_monitor_is_ignored() =>
        Assert.False(FullscreenRule.IsFullscreen(Monitor, new PixelRect(0, 0, 0, 0), "App"));
}
