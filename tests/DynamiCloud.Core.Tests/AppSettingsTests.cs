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

    [Fact]
    public void Media_settings_are_cleaned_and_compared_by_content()
    {
        var media = new MediaSettings { PreferredApp = " Spotify.exe ", IgnoredApps = ["MSEdge", " ", "msedge", "Chrome"] }.Normalize();

        Assert.Equal("Spotify.exe", media.PreferredApp);
        Assert.Equal(["Chrome", "MSEdge"], media.IgnoredApps);
        Assert.Equal(media, new MediaSettings { PreferredApp = "Spotify.exe", IgnoredApps = ["Chrome", "MSEdge"] });
        Assert.Equal(media.GetHashCode(), new MediaSettings { PreferredApp = "Spotify.exe", IgnoredApps = ["Chrome", "MSEdge"] }.GetHashCode());
        Assert.True(media.IsIgnored("msedge"));
        Assert.True(media.IsPreferred("SPOTIFY.EXE"));
    }

    [Fact]
    public void Ignoring_the_preferred_app_unfixes_it()
    {
        var media = new MediaSettings { PreferredApp = "Spotify.exe" }.WithIgnored("spotify.exe", true);

        Assert.Equal("", media.PreferredApp);
        Assert.Equal(["spotify.exe"], media.IgnoredApps);
        Assert.Empty(media.WithIgnored("SPOTIFY.EXE", false).IgnoredApps);
    }

    [Fact]
    public void Missing_media_section_gets_defaults()
    {
        var s = (AppSettings.Default with { Media = null! }).Normalize();
        Assert.Equal("", s.Media.PreferredApp);
        Assert.Empty(s.Media.IgnoredApps);
        Assert.Equal(AppSettings.Default, AppSettings.Default.Normalize());
    }
}
