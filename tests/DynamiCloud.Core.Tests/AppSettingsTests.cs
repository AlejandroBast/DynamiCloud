using DynamiCloud.Core.Settings;

namespace DynamiCloud.Core.Tests;

public class AppSettingsTests
{
    [Fact]
    public void Defaults_match_specification()
    {
        var s = AppSettings.Default;
        Assert.Equal(AppSettings.CurrentSchemaVersion, s.SchemaVersion);
        Assert.Equal("#000000", s.Appearance.Background);
        Assert.Equal(8, s.Appearance.TopMargin);
        Assert.False(s.Behavior.StartWithWindows);
        Assert.True(s.Behavior.AlwaysOnTop);
        Assert.False(s.Modules.Clock);
        Assert.True(s.Modules.Media);
        Assert.False(s.Updates.AutoInstall);
        Assert.False(s.Privacy.Telemetry);
    }

    [Fact]
    public void Defaults_are_already_normalized() =>
        Assert.Equal(AppSettings.Default, AppSettings.Default.Normalize());

    [Fact]
    public void Normalize_fills_null_sections()
    {
        var broken = AppSettings.Default with { Appearance = null!, Updates = null!, Modules = null! };
        Assert.Equal(AppSettings.Default, broken.Normalize());
    }

    [Theory]
    [InlineData(double.NaN, 1.0)]
    [InlineData(0.0, 0.3)]
    [InlineData(0.8, 0.8)]
    public void Opacity_is_clamped(double input, double expected) =>
        Assert.Equal(expected, (AppSettings.Default.Appearance with { Opacity = input }).Normalize().Opacity);

    [Fact]
    public void Background_is_uppercased_when_valid() =>
        Assert.Equal("#1A2B3C", (new AppearanceSettings { Background = "#1a2b3c" }).Normalize().Background);

    [Theory]
    [InlineData("media", true)]
    [InlineData("clock", false)]
    [InlineData("demo", true)]
    public void Module_lookup_by_id(string id, bool expected) =>
        Assert.Equal(expected, AppSettings.Default.Modules.IsEnabled(id));

    [Theory]
    [InlineData("media")]
    [InlineData("volume")]
    [InlineData("battery")]
    [InlineData("clock")]
    [InlineData("timer")]
    [InlineData("notifications")]
    [InlineData("systemMonitor")]
    public void Module_can_be_switched_by_id(string id)
    {
        var modules = AppSettings.Default.Modules;
        var on = modules.With(id, true);
        var off = modules.With(id, false);
        Assert.True(on.IsEnabled(id));
        Assert.False(off.IsEnabled(id));
    }

    [Fact]
    public void Unknown_module_id_changes_nothing() =>
        Assert.Equal(AppSettings.Default.Modules, AppSettings.Default.Modules.With("demo", false));
}
