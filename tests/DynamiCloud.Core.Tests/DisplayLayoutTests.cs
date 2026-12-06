using DynamiCloud.Core.Island;
using DynamiCloud.Core.Settings;

namespace DynamiCloud.Core.Tests;

public class DisplayLayoutTests
{
    // Como el equipo de desarrollo: principal 1080p y un vertical a la izquierda.
    private static readonly DisplayInfo Main = new(@"\.\DISPLAY1", true, new PixelRect(0, 0, 1920, 1032), 1.0);
    private static readonly DisplayInfo Side = new(@"\.\DISPLAY2", false, new PixelRect(-1080, -464, 0, 1408), 1.0);
    private static readonly DisplayInfo[] Both = [Main, Side];

    [Fact]
    public void Default_is_the_primary_monitor() =>
        Assert.Same(Main, DisplayLayout.Choose(Both, DisplayLayout.Primary));

    [Fact]
    public void Chooses_the_saved_device_case_insensitively() =>
        Assert.Same(Side, DisplayLayout.Choose(Both, @"\.\display2"));

    [Fact]
    public void Disconnected_monitor_falls_back_to_primary() =>
        Assert.Same(Main, DisplayLayout.Choose([Main], @"\.\DISPLAY2"));

    [Fact]
    public void No_displays_gives_null() =>
        Assert.Null(DisplayLayout.Choose([], null));

    [Fact]
    public void Next_cycles_left_to_right()
    {
        Assert.Same(Main, DisplayLayout.Next(Both, Side));
        Assert.Same(Side, DisplayLayout.Next(Both, Main));
        Assert.Null(DisplayLayout.Next([Main], Main));
    }

    [Fact]
    public void Primary_is_saved_as_primary_others_by_name()
    {
        Assert.Equal(DisplayLayout.Primary, DisplayLayout.PreferenceFor(Main));
        Assert.Equal(@"\.\DISPLAY2", DisplayLayout.PreferenceFor(Side));
    }

    [Theory]
    [InlineData("TopCenter", 770)]
    [InlineData("TopLeft", 12)]
    [InlineData("TopRight", 1528)]
    public void Origin_on_primary(string position, int expectedX) =>
        Assert.Equal((expectedX, 0), DisplayLayout.WindowOrigin(Main, 380, position, 12));

    [Fact]
    public void Origin_uses_the_monitor_scale_and_negative_coordinates()
    {
        var scaled = Side with { Scale = 1.5 };
        // 380 DIP a 150 % = 570 px; centrado en 1080 px de ancho desde -1080.
        Assert.Equal((-1080 + (1080 - 570) / 2, -464), DisplayLayout.WindowOrigin(scaled, 380, "TopCenter", 12));
    }

    [Fact]
    public void Blank_display_setting_is_normalized_to_primary() =>
        Assert.Equal("primary", (new AppearanceSettings { Display = "  " }).Normalize().Display);
}
