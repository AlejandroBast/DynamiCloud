using DynamiCloud.App.ViewModels;
using DynamiCloud.Core.Settings;
using DynamiCloud.Modules.Media;

namespace DynamiCloud.App.Tests;

public class MediaMenuTests
{
    private static MediaSessionChoice Choice(string id, string app, string name, string? title, bool playing = false, bool shown = false) =>
        new(id, app, name, title, playing, shown);

    [Fact]
    public void No_sessions_no_entries() =>
        Assert.Empty(MediaMenu.Build([], new MediaSettings()));

    [Fact]
    public void One_session_only_offers_to_fix_its_app()
    {
        var entries = MediaMenu.Build([Choice("s", "Spotify.exe", "Spotify", "Tema", shown: true)], new MediaSettings());

        var fix = Assert.Single(entries);
        Assert.Equal("Fijar Spotify", fix.Header);
        Assert.False(fix.IsChecked);
        Assert.Equal("Spotify.exe", fix.FixApp);
    }

    [Fact]
    public void Several_sessions_are_listed_with_the_shown_one_checked()
    {
        var entries = MediaMenu.Build(
        [
            Choice("s", "Spotify.exe", "Spotify", "Tema", shown: true),
            Choice("e", "MSEdge", "Microsoft Edge", null, playing: true),
        ], new MediaSettings { PreferredApp = "spotify.exe" });

        Assert.Equal(["Spotify · Tema", "▶ Microsoft Edge", "Fijar Spotify"], entries.Select(e => e.Header));
        Assert.Equal([true, false, true], entries.Select(e => e.IsChecked));
        Assert.Equal(["s", "e", null], entries.Select(e => e.SessionId));
    }

    [Fact]
    public void Long_titles_are_shortened_and_underscores_kept()
    {
        var title = "un_titulo " + new string('x', 60);
        var entries = MediaMenu.Build(
        [
            Choice("a", "A.exe", "A", title, shown: true),
            Choice("b", "B.exe", "B", "b"),
        ], new MediaSettings());

        var header = entries[0].Header;
        Assert.StartsWith("A · un__titulo", header); // "_" doble: WPF lo muestra como uno
        Assert.EndsWith("…", header);
        Assert.True(header.Length < 50);
    }
}
