using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DynamiCloud.Core.Input;
using DynamiCloud.Core.Island;
using DynamiCloud.Core.Settings;
using DynamiCloud.Infrastructure.Startup;
using DynamiCloud.Modules.Media;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.App.ViewModels;

/// <summary>Lo que el panel necesita del resto de la aplicación.</summary>
/// <param name="RunningModules">Módulos con los que arrancó la aplicación (para avisar de que hace falta reiniciar).</param>
public sealed record SettingsPanelContext(
    string Version,
    string DataFolder,
    ModuleSettings RunningModules,
    Func<IReadOnlyList<DisplayInfo>> Displays,
    Func<Task> CheckUpdates,
    Action<string> OpenFolder,
    Func<IReadOnlyList<string>>? MediaApps = null);

/// <summary>Elemento de una lista desplegable.</summary>
public sealed record Choice<T>(T Value, string Label)
{
    /// <summary>Lo que leen los lectores de pantalla en la lista.</summary>
    public override string ToString() => Label;
}

/// <summary>
/// Panel de configuración (SPECIFICATION.md §11). Cada cambio se guarda al momento y el resto
/// de la aplicación lo aplica al recibir <see cref="ISettingsStore.Changed"/>; no hay botón Guardar.
/// Los cambios hechos desde fuera (menú, atajos) se reflejan si el panel está abierto.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    public static readonly IReadOnlyList<Choice<string>> Positions =
    [
        new("TopCenter", "Arriba, centrada"),
        new("TopLeft", "Arriba a la izquierda"),
        new("TopRight", "Arriba a la derecha"),
    ];

    private static readonly (string Id, string Name)[] ModuleNames =
    [
        ("media", "Multimedia"),
        ("volume", "Volumen"),
        ("battery", "Batería"),
        ("timer", "Temporizador y cronómetro"),
        ("clock", "Reloj"),
    ];

    private static readonly int[] IntervalHours = [6, 12, 24, 72, 168];

    private readonly ISettingsStore _store;
    private readonly AutoStart _autoStart;
    private readonly SettingsPanelContext _context;
    private readonly ILogger<SettingsViewModel> _logger;
    private readonly Action<Action> _post;
    private bool _loading;

    public SettingsViewModel(ISettingsStore store, AutoStart autoStart, SettingsPanelContext context,
        ILogger<SettingsViewModel> logger, Action<Action>? post = null)
    {
        _store = store;
        _autoStart = autoStart;
        _context = context;
        _logger = logger;
        _post = post ?? (a => System.Windows.Application.Current.Dispatcher.BeginInvoke(a));

        foreach (var (id, name) in ModuleNames)
            Modules.Add(new ModuleToggle(this, id, name, clockIsLive: id == "clock"));
        Shortcuts.Add(new ShortcutBinding(this, "toggleExpand", "Expandir o contraer la isla"));
        Shortcuts.Add(new ShortcutBinding(this, "toggleHidden", "Ocultar o mostrar la isla"));
        Shortcuts.Add(new ShortcutBinding(this, "doNotDisturb", "Activar o desactivar No molestar"));

        Load(store.Current);
        store.Changed += OnStoreChanged;
    }

    public string Version => _context.Version;
    public string DataFolder => _context.DataFolder;

    public ObservableCollection<Choice<string>> Displays { get; } = [];
    public ObservableCollection<Choice<int>> CheckIntervals { get; } = [];
    public ObservableCollection<ModuleToggle> Modules { get; } = [];
    public ObservableCollection<ShortcutBinding> Shortcuts { get; } = [];
    public ObservableCollection<Choice<string>> PreferredApps { get; } = [];
    public ObservableCollection<MediaAppToggle> MediaApps { get; } = [];

    /// <summary>Se está capturando un atajo: los atajos globales deben pausarse para que lleguen las teclas.</summary>
    public event Action<bool>? ShortcutCaptureChanged;

    // ---------------------------------------------------------------- General

    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private string? _startWithWindowsError;
    [ObservableProperty] private bool _alwaysOnTop;
    [ObservableProperty] private bool _hideOnFullscreen;
    [ObservableProperty] private bool _doNotDisturb;

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_loading)
            return;
        try
        {
            _autoStart.SetEnabled(value);
            StartWithWindowsError = null;
            Save(s => s with { Behavior = s.Behavior with { StartWithWindows = value } });
            _logger.LogInformation("Inicio con Windows {State} desde el panel", value ? "activado" : "desactivado");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            _logger.LogError(ex, "No se pudo cambiar el inicio con Windows");
            StartWithWindowsError = "Windows no permitió cambiarlo.";
            _post(() => Load(_store.Current)); // volver al estado real
        }
    }

    partial void OnAlwaysOnTopChanged(bool value) =>
        Save(s => s with { Behavior = s.Behavior with { AlwaysOnTop = value } });

    partial void OnHideOnFullscreenChanged(bool value) =>
        Save(s => s with { Behavior = s.Behavior with { HideOnFullscreen = value } });

    partial void OnDoNotDisturbChanged(bool value) =>
        Save(s => s with { Behavior = s.Behavior with { DoNotDisturb = value } });

    // ---------------------------------------------------------------- Apariencia y animaciones

    [ObservableProperty] private string _position = "TopCenter";
    [ObservableProperty] private double _opacity = 1;
    [ObservableProperty] private double _topMargin = 8;
    [ObservableProperty] private bool _animationsEnabled = true;
    [ObservableProperty] private bool _reducedMotion;

    partial void OnPositionChanged(string value) =>
        Save(s => s with { Appearance = s.Appearance with { Position = value } });

    partial void OnOpacityChanged(double value) =>
        Save(s => s with { Appearance = s.Appearance with { Opacity = Math.Round(value, 2) } });

    partial void OnTopMarginChanged(double value) =>
        Save(s => s with { Appearance = s.Appearance with { TopMargin = Math.Round(value) } });

    partial void OnAnimationsEnabledChanged(bool value) =>
        Save(s => s with { Animations = s.Animations with { Enabled = value } });

    partial void OnReducedMotionChanged(bool value) =>
        Save(s => s with { Animations = s.Animations with { ReducedMotion = value } });

    // ---------------------------------------------------------------- Pantallas

    [ObservableProperty] private string _display = "primary";

    partial void OnDisplayChanged(string value)
    {
        if (!string.IsNullOrEmpty(value))
            Save(s => s with { Appearance = s.Appearance with { Display = value } });
    }

    [RelayCommand]
    private void RefreshDisplays() => LoadDisplays(_store.Current.Appearance.Display);

    private void LoadDisplays(string preference)
    {
        var choices = new List<Choice<string>> { new("primary", "Pantalla principal de Windows") };
        foreach (var d in _context.Displays().OrderBy(d => d.WorkArea.Left).ThenBy(d => d.WorkArea.Top))
            choices.Add(new(d.DeviceName, DescribeDisplay(d)));
        // Pantalla guardada pero desconectada: se muestra para no perder la elección.
        if (!choices.Any(c => string.Equals(c.Value, preference, StringComparison.OrdinalIgnoreCase)))
            choices.Add(new(preference, $"{DisplayNumber(preference)} (desconectada)"));
        Replace(Displays, choices);
        Display = choices.First(c => string.Equals(c.Value, preference, StringComparison.OrdinalIgnoreCase)).Value;
        OnPropertyChanged(nameof(Display)); // la lista pudo vaciar la selección aunque el valor no cambie
    }

    /// <summary>
    /// Sustituye las opciones solo si cambian: vaciar la lista deja la selección de la vista
    /// en blanco, y cada cambio guardado vuelve a cargar el panel.
    /// </summary>
    private static void Replace<T>(ObservableCollection<Choice<T>> target, IReadOnlyList<Choice<T>> items)
    {
        if (target.SequenceEqual(items))
            return;
        target.Clear();
        foreach (var item in items)
            target.Add(item);
    }

    /// <summary>"Pantalla 2 · vertical", "Pantalla 1 · principal".</summary>
    public static string DescribeDisplay(DisplayInfo display)
    {
        var parts = new List<string> { DisplayNumber(display.DeviceName) };
        if (display.IsPrimary)
            parts.Add("principal");
        var area = display.WorkArea;
        if (area.Bottom - area.Top > area.Right - area.Left)
            parts.Add("vertical");
        return string.Join(" · ", parts);
    }

    private static string DisplayNumber(string deviceName)
    {
        var digits = new string(deviceName.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
        return digits.Length > 0 ? $"Pantalla {digits}" : deviceName;
    }

    // ---------------------------------------------------------------- Módulos

    /// <summary>Hay módulos cambiados que solo se aplican al reiniciar DynamiCloud.</summary>
    [ObservableProperty] private bool _modulesNeedRestart;

    internal void SetModule(string id, bool enabled)
    {
        Save(s => s with { Modules = s.Modules.With(id, enabled) });
        UpdateRestartNotice();
    }

    private void UpdateRestartNotice() =>
        ModulesNeedRestart = Modules.Any(m => !m.ClockIsLive && m.IsEnabled != _context.RunningModules.IsEnabled(m.Id));

    // ---------------------------------------------------------------- Multimedia

    /// <summary>Aplicación fijada (AUMID) o "" para seguir a Windows.</summary>
    [ObservableProperty] private string _preferredApp = "";

    /// <summary>Todavía no se ha visto ninguna aplicación con sesión multimedia.</summary>
    [ObservableProperty] private bool _noMediaApps;

    partial void OnPreferredAppChanged(string value)
    {
        if (value is not null)
            Save(s => s with { Media = s.Media with { PreferredApp = value } });
    }

    internal void SetIgnored(string app, bool ignored) =>
        Save(s => s with { Media = s.Media.WithIgnored(app, ignored) });

    [RelayCommand]
    private void RefreshMediaApps() => LoadMedia(_store.Current.Media);

    private void LoadMedia(MediaSettings media)
    {
        var apps = (_context.MediaApps?.Invoke() ?? [])
            .Concat(media.IgnoredApps)
            .Append(media.PreferredApp)
            .Where(a => a.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(MediaModule.FriendlyAppName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        Replace(PreferredApps, [new("", "Ninguna: seguir a Windows"),
            .. apps.Where(a => !media.IsIgnored(a)).Select(a => new Choice<string>(a, MediaModule.FriendlyAppName(a)))]);
        PreferredApp = media.PreferredApp;
        OnPropertyChanged(nameof(PreferredApp));

        if (!MediaApps.Select(m => m.App).SequenceEqual(apps))
        {
            MediaApps.Clear();
            foreach (var app in apps)
                MediaApps.Add(new MediaAppToggle(this, app, MediaModule.FriendlyAppName(app)));
        }
        foreach (var toggle in MediaApps)
            toggle.Load(media.IsIgnored(toggle.App));
        NoMediaApps = apps.Count == 0;
    }

    // ---------------------------------------------------------------- Atajos

    [ObservableProperty] private bool _shortcutsEnabled = true;

    partial void OnShortcutsEnabledChanged(bool value) =>
        Save(s => s with { Shortcuts = s.Shortcuts with { Enabled = value } });

    /// <summary>
    /// Asigna una combinación (texto vacío la desactiva). Rechaza las no válidas y las que ya
    /// usa otra acción; en ese caso deja el error en la fila y no guarda.
    /// </summary>
    public bool AssignShortcut(ShortcutBinding row, string? text)
    {
        var value = "";
        if (!string.IsNullOrWhiteSpace(text))
        {
            if (!Hotkey.TryParse(text, out var hotkey))
            {
                row.Error = "Combinación no válida: usa Ctrl, Alt, Shift o Win con una letra, un número, F1–F24 o Espacio.";
                return false;
            }
            value = hotkey.ToString();
            var other = Shortcuts.FirstOrDefault(r => r != row && r.Text == value);
            if (other is not null)
            {
                row.Error = $"Ya se usa para «{other.Label}».";
                return false;
            }
        }

        row.Error = null;
        Save(s => s with { Shortcuts = WithShortcut(s.Shortcuts, row.Id, value) });
        row.SetText(value);
        return true;
    }

    [RelayCommand]
    private void ResetShortcuts()
    {
        foreach (var row in Shortcuts)
            row.Error = null;
        Save(s => s with { Shortcuts = new ShortcutSettings { Enabled = s.Shortcuts.Enabled } });
        Load(_store.Current);
    }

    public void SetCapturing(bool capturing) => ShortcutCaptureChanged?.Invoke(capturing);

    private static ShortcutSettings WithShortcut(ShortcutSettings s, string id, string value) => id switch
    {
        "toggleExpand" => s with { ToggleExpand = value },
        "toggleHidden" => s with { ToggleHidden = value },
        "doNotDisturb" => s with { DoNotDisturb = value },
        _ => s,
    };

    private static string ShortcutText(ShortcutSettings s, string id) => id switch
    {
        "toggleExpand" => s.ToggleExpand,
        "toggleHidden" => s.ToggleHidden,
        "doNotDisturb" => s.DoNotDisturb,
        _ => "",
    };

    // ---------------------------------------------------------------- Actualizaciones

    [ObservableProperty] private bool _autoCheckUpdates;
    [ObservableProperty] private int _checkIntervalHours = 24;
    [ObservableProperty] private string _lastCheckLabel = "";

    partial void OnAutoCheckUpdatesChanged(bool value) =>
        Save(s => s with { Updates = s.Updates with { AutoCheck = value } });

    partial void OnCheckIntervalHoursChanged(int value)
    {
        if (value > 0)
            Save(s => s with { Updates = s.Updates with { CheckIntervalHours = value } });
    }

    [RelayCommand]
    private Task CheckNow() => _context.CheckUpdates();

    private void LoadIntervals(int current)
    {
        Replace(CheckIntervals, IntervalHours.Append(current).Distinct().Order()
            .Select(hours => new Choice<int>(hours, DescribeInterval(hours))).ToList());
        CheckIntervalHours = current;
        OnPropertyChanged(nameof(CheckIntervalHours));
    }

    public static string DescribeInterval(int hours) => hours switch
    {
        24 => "Una vez al día",
        168 => "Una vez a la semana",
        _ when hours % 24 == 0 => $"Cada {hours / 24} días",
        1 => "Cada hora",
        _ => $"Cada {hours} horas",
    };

    // ---------------------------------------------------------------- Acerca de

    [RelayCommand]
    private void OpenDataFolder() => _context.OpenFolder(_context.DataFolder);

    // ---------------------------------------------------------------- Sincronización

    private void Save(Func<AppSettings, AppSettings> change)
    {
        if (!_loading)
            _store.Update(change);
    }

    private void OnStoreChanged(object? sender, AppSettings settings) => _post(() => Load(settings));

    private void Load(AppSettings s)
    {
        _loading = true;
        try
        {
            StartWithWindows = ReadAutoStart(s.Behavior.StartWithWindows);
            AlwaysOnTop = s.Behavior.AlwaysOnTop;
            HideOnFullscreen = s.Behavior.HideOnFullscreen;
            DoNotDisturb = s.Behavior.DoNotDisturb;

            Position = s.Appearance.Position;
            Opacity = s.Appearance.Opacity;
            TopMargin = s.Appearance.TopMargin;
            AnimationsEnabled = s.Animations.Enabled;
            ReducedMotion = s.Animations.ReducedMotion;
            LoadDisplays(s.Appearance.Display);

            foreach (var module in Modules)
                module.Load(s.Modules.IsEnabled(module.Id));
            UpdateRestartNotice();

            LoadMedia(s.Media);

            ShortcutsEnabled = s.Shortcuts.Enabled;
            foreach (var row in Shortcuts)
                row.SetText(ShortcutText(s.Shortcuts, row.Id));

            AutoCheckUpdates = s.Updates.AutoCheck;
            LoadIntervals(s.Updates.CheckIntervalHours);
            LastCheckLabel = s.Updates.LastCheck is { } last
                ? "Última comprobación: " + last.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
                : "Todavía no se ha comprobado";
        }
        finally
        {
            _loading = false;
        }
    }

    private bool ReadAutoStart(bool fallback)
    {
        try
        {
            return _autoStart.IsEnabled; // el registro manda: puede cambiarse desde fuera
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            return fallback;
        }
    }

    public void Dispose() => _store.Changed -= OnStoreChanged;
}

/// <summary>Casilla de un módulo en el panel.</summary>
public sealed partial class ModuleToggle(SettingsViewModel owner, string id, string name, bool clockIsLive) : ObservableObject
{
    private bool _loading;

    public string Id { get; } = id;
    public string Name { get; } = name;

    /// <summary>El reloj se muestra u oculta al momento; los demás módulos, al reiniciar.</summary>
    public bool ClockIsLive { get; } = clockIsLive;

    [ObservableProperty] private bool _isEnabled;

    partial void OnIsEnabledChanged(bool value)
    {
        if (!_loading)
            owner.SetModule(Id, value);
    }

    internal void Load(bool enabled)
    {
        _loading = true;
        IsEnabled = enabled;
        _loading = false;
    }
}

/// <summary>Casilla "Ignorar" de una aplicación multimedia.</summary>
public sealed partial class MediaAppToggle(SettingsViewModel owner, string app, string name) : ObservableObject
{
    private bool _loading;

    /// <summary>AUMID de la aplicación.</summary>
    public string App { get; } = app;
    public string Name { get; } = name;

    [ObservableProperty] private bool _isIgnored;

    partial void OnIsIgnoredChanged(bool value)
    {
        if (!_loading)
            owner.SetIgnored(App, value);
    }

    internal void Load(bool ignored)
    {
        _loading = true;
        IsIgnored = ignored;
        _loading = false;
    }
}

/// <summary>Fila de un atajo: acción, combinación actual y error de la última edición.</summary>
public sealed partial class ShortcutBinding(SettingsViewModel owner, string id, string label) : ObservableObject
{
    public string Id { get; } = id;
    public string Label { get; } = label;

    [ObservableProperty] private string _text = "";
    [ObservableProperty] private string? _error;

    /// <summary>Texto que se muestra: la combinación o "Sin atajo".</summary>
    public string Display => Text.Length == 0 ? "Sin atajo" : Text;

    partial void OnTextChanged(string value) => OnPropertyChanged(nameof(Display));

    internal void SetText(string value) => Text = value;

    public bool Assign(string? text) => owner.AssignShortcut(this, text);
}
