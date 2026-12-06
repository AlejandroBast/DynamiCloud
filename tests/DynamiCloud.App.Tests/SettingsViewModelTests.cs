using DynamiCloud.App.ViewModels;
using DynamiCloud.Core.Island;
using DynamiCloud.Core.Settings;
using DynamiCloud.Infrastructure.Startup;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32;

namespace DynamiCloud.App.Tests;

public sealed class SettingsViewModelTests : IDisposable
{
    // Clave propia del registro: las pruebas nunca tocan el inicio automático real.
    private readonly string _runKey = $@"Software\DynamiCloudTests\Run-{Guid.NewGuid():N}";
    private readonly MemorySettingsStore _store = new();
    private IReadOnlyList<DisplayInfo> _displays =
    [
        new(@"\\.\DISPLAY1", true, new PixelRect(0, 0, 1920, 1032), 1.0),
        new(@"\\.\DISPLAY2", false, new PixelRect(-1080, -464, 0, 1456), 1.0),
    ];
    private IReadOnlyList<string> _mediaApps = ["Spotify.exe", "MSEdge"];
    private int _checks;
    private string? _openedFolder;

    private SettingsViewModel Create(ModuleSettings? running = null) => new(
        _store,
        new AutoStart(_runKey, @"C:\DynamiCloud\DynamiCloud.exe"),
        new SettingsPanelContext("1.2.3", @"C:\Datos", running ?? new ModuleSettings(), () => _displays,
            () => { _checks++; return Task.CompletedTask; }, folder => _openedFolder = folder, () => _mediaApps),
        NullLogger<SettingsViewModel>.Instance,
        post: action => action());

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(@"Software\DynamiCloudTests", throwOnMissingSubKey: false);

    [Fact]
    public void Loads_current_settings()
    {
        _store.Update(s => s with
        {
            Behavior = s.Behavior with { DoNotDisturb = true, HideOnFullscreen = false },
            Appearance = s.Appearance with { Opacity = 0.8, Position = "TopRight" },
        });
        using var vm = Create();

        Assert.True(vm.DoNotDisturb);
        Assert.False(vm.HideOnFullscreen);
        Assert.Equal(0.8, vm.Opacity);
        Assert.Equal("TopRight", vm.Position);
        Assert.Equal("Ctrl+Alt+I", vm.Shortcuts[0].Text);
        Assert.Equal("1.2.3", vm.Version);
    }

    [Fact]
    public void Each_change_is_saved_immediately()
    {
        using var vm = Create();

        vm.DoNotDisturb = true;
        vm.AlwaysOnTop = false;
        vm.Opacity = 0.666;
        vm.TopMargin = 12.4;
        vm.ReducedMotion = true;
        vm.CheckIntervalHours = 168;

        var s = _store.Current;
        Assert.True(s.Behavior.DoNotDisturb);
        Assert.False(s.Behavior.AlwaysOnTop);
        Assert.Equal(0.67, s.Appearance.Opacity);
        Assert.Equal(12, s.Appearance.TopMargin);
        Assert.True(s.Animations.ReducedMotion);
        Assert.Equal(168, s.Updates.CheckIntervalHours);
    }

    [Fact]
    public void Changes_made_elsewhere_are_shown_without_saving_again()
    {
        using var vm = Create();
        var saves = _store.Saves;

        _store.Update(s => s with { Behavior = s.Behavior with { DoNotDisturb = true } }); // p. ej. el atajo

        Assert.True(vm.DoNotDisturb);
        Assert.Equal(saves + 1, _store.Saves);
    }

    [Fact]
    public void Start_with_windows_writes_the_registry()
    {
        using var vm = Create();

        vm.StartWithWindows = true;

        Assert.True(new AutoStart(_runKey, @"C:\DynamiCloud\DynamiCloud.exe").IsEnabled);
        Assert.True(_store.Current.Behavior.StartWithWindows);
        Assert.Null(vm.StartWithWindowsError);
    }

    [Fact]
    public void Shortcut_is_saved_in_canonical_form()
    {
        using var vm = Create();
        var expand = vm.Shortcuts.Single(r => r.Id == "toggleExpand");

        Assert.True(expand.Assign("alt+ctrl+k"));

        Assert.Equal("Ctrl+Alt+K", expand.Text);
        Assert.Equal("Ctrl+Alt+K", _store.Current.Shortcuts.ToggleExpand);
        Assert.Null(expand.Error);
    }

    [Fact]
    public void Invalid_or_repeated_shortcut_is_rejected_with_a_message()
    {
        using var vm = Create();
        var hidden = vm.Shortcuts.Single(r => r.Id == "toggleHidden");

        Assert.False(hidden.Assign("K"));                // sin modificador
        Assert.NotNull(hidden.Error);
        Assert.False(hidden.Assign("Ctrl+Alt+I"));       // ya es el de expandir
        Assert.Contains("Expandir", hidden.Error);
        Assert.Equal("Ctrl+Alt+H", _store.Current.Shortcuts.ToggleHidden);

        Assert.True(hidden.Assign("Ctrl+Alt+J"));
        Assert.Null(hidden.Error);
    }

    [Fact]
    public void Empty_shortcut_disables_it_and_reset_restores_defaults()
    {
        using var vm = Create();
        var dnd = vm.Shortcuts.Single(r => r.Id == "doNotDisturb");

        Assert.True(dnd.Assign(""));
        Assert.Equal("", _store.Current.Shortcuts.DoNotDisturb);
        Assert.Equal("Sin atajo", dnd.Display);

        vm.ResetShortcutsCommand.Execute(null);
        Assert.Equal(ShortcutSettings.DefaultDoNotDisturb, _store.Current.Shortcuts.DoNotDisturb);
        Assert.Equal(ShortcutSettings.DefaultDoNotDisturb, dnd.Text);
    }

    [Fact]
    public void Capture_state_is_announced()
    {
        using var vm = Create();
        var seen = new List<bool>();
        vm.ShortcutCaptureChanged += seen.Add;

        vm.SetCapturing(true);
        vm.SetCapturing(false);

        Assert.Equal([true, false], seen);
    }

    [Fact]
    public void Module_changes_ask_for_restart_except_the_clock()
    {
        using var vm = Create();
        var media = vm.Modules.Single(m => m.Id == "media");
        var clock = vm.Modules.Single(m => m.Id == "clock");

        clock.IsEnabled = true;
        Assert.True(_store.Current.Modules.Clock);
        Assert.False(vm.ModulesNeedRestart);

        media.IsEnabled = false;
        Assert.False(_store.Current.Modules.Media);
        Assert.True(vm.ModulesNeedRestart);

        media.IsEnabled = true; // vuelve a como arrancó
        Assert.False(vm.ModulesNeedRestart);
    }

    [Fact]
    public void Displays_are_listed_left_to_right_and_keep_a_disconnected_choice()
    {
        _store.Update(s => s with { Appearance = s.Appearance with { Display = @"\\.\DISPLAY3" } });
        using var vm = Create();

        Assert.Equal(
            ["Pantalla principal de Windows", "Pantalla 2 · vertical", "Pantalla 1 · principal", "Pantalla 3 (desconectada)"],
            vm.Displays.Select(d => d.Label));
        Assert.Equal(@"\\.\DISPLAY3", vm.Display);

        vm.Display = @"\\.\DISPLAY2";
        Assert.Equal(@"\\.\DISPLAY2", _store.Current.Appearance.Display);
    }

    [Fact]
    public void Saving_keeps_the_same_option_lists()
    {
        using var vm = Create();
        var displays = vm.Displays.ToList();
        var intervals = vm.CheckIntervals.ToList();
        var changes = 0;
        vm.Displays.CollectionChanged += (_, _) => changes++;
        vm.CheckIntervals.CollectionChanged += (_, _) => changes++;

        vm.DoNotDisturb = true; // guarda y recarga el panel

        Assert.Equal(0, changes);
        Assert.Equal(displays, vm.Displays);
        Assert.Equal(intervals, vm.CheckIntervals);
    }

    [Fact]
    public void Commands_reach_the_application()
    {
        using var vm = Create();

        vm.CheckNowCommand.Execute(null);
        vm.OpenDataFolderCommand.Execute(null);

        Assert.Equal(1, _checks);
        Assert.Equal(@"C:\Datos", _openedFolder);
    }

    [Fact]
    public void Closing_the_panel_stops_listening()
    {
        var vm = Create();
        vm.Dispose();

        _store.Update(s => s with { Behavior = s.Behavior with { DoNotDisturb = true } });

        Assert.False(vm.DoNotDisturb);
    }

    [Fact]
    public void Media_apps_can_be_fixed_and_ignored()
    {
        using var vm = Create();

        Assert.Equal(["Ninguna: seguir a Windows", "Microsoft Edge", "Spotify"], vm.PreferredApps.Select(c => c.Label));
        Assert.Equal(["Microsoft Edge", "Spotify"], vm.MediaApps.Select(m => m.Name));
        Assert.False(vm.NoMediaApps);

        vm.PreferredApp = "Spotify.exe";
        Assert.Equal("Spotify.exe", _store.Current.Media.PreferredApp);

        vm.MediaApps.Single(m => m.App == "MSEdge").IsIgnored = true;
        Assert.Equal(["MSEdge"], _store.Current.Media.IgnoredApps);
        Assert.DoesNotContain(vm.PreferredApps, c => c.Value == "MSEdge"); // una ignorada no se puede fijar

        // Ignorar la fijada la deja de fijar.
        vm.MediaApps.Single(m => m.App == "Spotify.exe").IsIgnored = true;
        Assert.Equal("", _store.Current.Media.PreferredApp);
        Assert.Equal("", vm.PreferredApp);
    }

    [Fact]
    public void Saved_media_apps_are_listed_even_if_not_seen_this_run()
    {
        _mediaApps = [];
        _store.Update(s => s with { Media = new MediaSettings { IgnoredApps = ["Chrome"] } });
        using var vm = Create();

        var chrome = Assert.Single(vm.MediaApps);
        Assert.True(chrome.IsIgnored);

        _mediaApps = [];
        _store.Update(s => s with { Media = new MediaSettings() });
        Assert.True(vm.NoMediaApps);
    }

    [Theory]
    [InlineData(1, "Cada hora")]
    [InlineData(6, "Cada 6 horas")]
    [InlineData(24, "Una vez al día")]
    [InlineData(72, "Cada 3 días")]
    [InlineData(168, "Una vez a la semana")]
    public void Intervals_have_readable_names(int hours, string expected) =>
        Assert.Equal(expected, SettingsViewModel.DescribeInterval(hours));

    [Fact]
    public void Custom_interval_is_listed()
    {
        _store.Update(s => s with { Updates = s.Updates with { CheckIntervalHours = 48 } });
        using var vm = Create();

        Assert.Contains(vm.CheckIntervals, c => c.Value == 48 && c.Label == "Cada 2 días");
        Assert.Equal(48, vm.CheckIntervalHours);
    }
}

/// <summary>Almacén en memoria con el mismo contrato que el real: normaliza y solo avisa si cambia.</summary>
internal sealed class MemorySettingsStore : ISettingsStore
{
    public AppSettings Current { get; private set; } = AppSettings.Default;
    public int Saves { get; private set; }
    public event EventHandler<AppSettings>? Changed;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        var next = change(Current).Normalize();
        if (next == Current)
            return;
        Current = next;
        Saves++;
        Changed?.Invoke(this, next);
    }
}
