using System.Text.Json;
using DynamiCloud.Core.Settings;
using DynamiCloud.Infrastructure;
using DynamiCloud.Infrastructure.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace DynamiCloud.Infrastructure.Tests;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "DynamiCloudTests", Guid.NewGuid().ToString("N"));
    private readonly AppPaths _paths;

    public JsonSettingsStoreTests() => _paths = new AppPaths(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private JsonSettingsStore Open() => new(_paths, NullLogger<JsonSettingsStore>.Instance);

    private void WriteFile(string json)
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(_paths.SettingsFile, json);
    }

    [Fact]
    public void First_run_creates_file_with_spec_defaults()
    {
        var store = Open();

        Assert.Equal(AppSettings.Default, store.Current);
        using var doc = JsonDocument.Parse(File.ReadAllText(_paths.SettingsFile));
        var root = doc.RootElement;
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.False(root.GetProperty("behavior").GetProperty("startWithWindows").GetBoolean());
        Assert.False(root.GetProperty("modules").GetProperty("clock").GetBoolean());
        Assert.Equal(24, root.GetProperty("updates").GetProperty("checkIntervalHours").GetInt32());
        Assert.False(root.GetProperty("privacy").GetProperty("telemetry").GetBoolean());
    }

    [Fact]
    public void Media_preferences_survive_a_restart()
    {
        Open().Update(s => s with { Media = new MediaSettings { PreferredApp = "Spotify.exe", IgnoredApps = ["MSEdge"] } });

        var reopened = Open();
        Assert.Equal("Spotify.exe", reopened.Current.Media.PreferredApp);
        Assert.Equal(["MSEdge"], reopened.Current.Media.IgnoredApps);

        // Guardar lo mismo no se considera un cambio (la lista se compara por contenido).
        var notified = 0;
        reopened.Changed += (_, _) => notified++;
        reopened.Update(s => s with { Media = new MediaSettings { PreferredApp = "Spotify.exe", IgnoredApps = ["MSEdge"] } });
        Assert.Equal(0, notified);
    }

    [Fact]
    public void Shortcuts_are_written_readable()
    {
        Open();
        var text = File.ReadAllText(_paths.SettingsFile);
        Assert.Contains("\"toggleExpand\": \"Ctrl+Alt+I\"", text);
    }

    [Fact]
    public void Update_persists_and_notifies()
    {
        var store = Open();
        AppSettings? notified = null;
        store.Changed += (_, s) => notified = s;

        store.Update(s => s with { Behavior = s.Behavior with { DoNotDisturb = true } });

        Assert.True(notified?.Behavior.DoNotDisturb);
        Assert.True(Open().Current.Behavior.DoNotDisturb);
        Assert.False(File.Exists(_paths.SettingsFile + ".tmp"));
    }

    [Fact]
    public void Update_without_changes_does_not_notify()
    {
        var store = Open();
        var count = 0;
        store.Changed += (_, _) => count++;

        store.Update(s => s with { Behavior = s.Behavior with { DoNotDisturb = false } });

        Assert.Equal(0, count);
    }

    [Fact]
    public void Corrupt_file_is_set_aside_and_defaults_restored()
    {
        WriteFile("{ esto no es json");

        var store = Open();

        Assert.Equal(AppSettings.Default, store.Current);
        Assert.Single(Directory.GetFiles(_root, "settings.invalid-*.json"));
        Assert.Equal(AppSettings.Default, Open().Current);
    }

    [Fact]
    public void Out_of_range_values_are_corrected_and_rewritten()
    {
        WriteFile("""
            {
              "schemaVersion": 1,
              "appearance": { "opacity": 7, "position": "Middle", "background": "red", "topMargin": -40 },
              "updates": { "checkIntervalHours": 0, "channel": "nightly" }
            }
            """);

        var store = Open();

        var a = store.Current.Appearance;
        Assert.Equal(1.0, a.Opacity);
        Assert.Equal("TopCenter", a.Position);
        Assert.Equal("#000000", a.Background);
        Assert.Equal(0, a.TopMargin);
        Assert.Equal(1, store.Current.Updates.CheckIntervalHours);
        Assert.Equal("stable", store.Current.Updates.Channel);
        Assert.Contains("\"opacity\": 1", File.ReadAllText(_paths.SettingsFile));
    }

    [Fact]
    public void Missing_sections_and_unknown_fields_are_tolerated()
    {
        WriteFile("""{ "behavior": { "doNotDisturb": true }, "futuro": 3, }""");

        var store = Open();

        Assert.True(store.Current.Behavior.DoNotDisturb);
        Assert.True(store.Current.Behavior.AlwaysOnTop);
        Assert.Equal(AppSettings.Default.Modules, store.Current.Modules);
    }

    [Fact]
    public void Newer_schema_is_read_but_not_overwritten_on_load()
    {
        const string json = """{ "schemaVersion": 99, "behavior": { "doNotDisturb": true } }""";
        WriteFile(json);

        var store = Open();

        Assert.True(store.Current.Behavior.DoNotDisturb);
        Assert.Equal(json, File.ReadAllText(_paths.SettingsFile));
    }
}
