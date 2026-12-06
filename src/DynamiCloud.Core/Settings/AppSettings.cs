using System.Text.RegularExpressions;
using DynamiCloud.Core.Input;

namespace DynamiCloud.Core.Settings;

/// <summary>
/// Preferencias persistentes (SPECIFICATION.md §11). Inmutables: se cambian con <c>with</c>
/// y se guardan completas. <see cref="Normalize"/> corrige valores fuera de rango.
/// </summary>
public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public AppearanceSettings Appearance { get; init; } = new();
    public AnimationSettings Animations { get; init; } = new();
    public BehaviorSettings Behavior { get; init; } = new();
    public ModuleSettings Modules { get; init; } = new();
    public UpdateSettings Updates { get; init; } = new();
    public ShortcutSettings Shortcuts { get; init; } = new();
    public MediaSettings Media { get; init; } = new();
    public PrivacySettings Privacy { get; init; } = new();

    public static AppSettings Default { get; } = new();

    /// <summary>
    /// Devuelve una copia válida: secciones ausentes con sus valores por defecto,
    /// números acotados y textos desconocidos sustituidos.
    /// </summary>
    public AppSettings Normalize() => this with
    {
        SchemaVersion = CurrentSchemaVersion,
        Appearance = (Appearance ?? new()).Normalize(),
        Animations = Animations ?? new(),
        Behavior = Behavior ?? new(),
        Modules = Modules ?? new(),
        Updates = (Updates ?? new()).Normalize(),
        Shortcuts = (Shortcuts ?? new()).Normalize(),
        Media = (Media ?? new()).Normalize(),
        Privacy = Privacy ?? new(),
    };
}

public sealed partial record AppearanceSettings
{
    public static readonly string[] Positions = ["TopCenter", "TopLeft", "TopRight"];

    public string Background { get; init; } = "#000000";
    public double Opacity { get; init; } = 1.0;
    public string Position { get; init; } = "TopCenter";

    /// <summary>Monitor de la isla: "primary" o el nombre del dispositivo (p. ej. \\.\DISPLAY2).</summary>
    public string Display { get; init; } = "primary";
    public double TopMargin { get; init; } = 8;
    public double IdleWidth { get; init; } = 130;
    public double IdleHeight { get; init; } = 30;

    public AppearanceSettings Normalize()
    {
        var d = new AppearanceSettings();
        return this with
        {
            Background = Background is not null && HexColor().IsMatch(Background) ? Background.ToUpperInvariant() : d.Background,
            // Una isla casi transparente no se ve ni se puede pulsar: mínimo 0,3.
            Opacity = Clamp(Opacity, 0.3, 1.0, d.Opacity),
            Position = Positions.FirstOrDefault(p => string.Equals(p, Position, StringComparison.OrdinalIgnoreCase)) ?? d.Position,
            Display = string.IsNullOrWhiteSpace(Display) ? d.Display : Display.Trim(),
            TopMargin = Clamp(TopMargin, 0, 200, d.TopMargin),
            IdleWidth = Clamp(IdleWidth, 80, 300, d.IdleWidth),
            IdleHeight = Clamp(IdleHeight, 20, 60, d.IdleHeight),
        };
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();

    internal static double Clamp(double value, double min, double max, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}

public sealed record AnimationSettings
{
    public bool Enabled { get; init; } = true;
    public bool ReducedMotion { get; init; }
}

public sealed record BehaviorSettings
{
    public bool StartWithWindows { get; init; }
    public bool AlwaysOnTop { get; init; } = true;
    public bool HideOnFullscreen { get; init; } = true;
    public bool DoNotDisturb { get; init; }
}

public sealed record ModuleSettings
{
    public bool Media { get; init; } = true;
    public bool Volume { get; init; } = true;
    public bool Battery { get; init; } = true;
    public bool Clock { get; init; }
    public bool Timer { get; init; } = true;
    public bool Notifications { get; init; }
    public bool SystemMonitor { get; init; }

    /// <summary>Si el módulo con ese id está activado. Los ids sin preferencia se consideran activos.</summary>
    public bool IsEnabled(string moduleId) => moduleId switch
    {
        "media" => Media,
        "volume" => Volume,
        "battery" => Battery,
        "clock" => Clock,
        "timer" => Timer,
        "notifications" => Notifications,
        "systemMonitor" => SystemMonitor,
        _ => true,
    };

    /// <summary>Copia con el módulo indicado activado o desactivado. Un id desconocido no cambia nada.</summary>
    public ModuleSettings With(string moduleId, bool enabled) => moduleId switch
    {
        "media" => this with { Media = enabled },
        "volume" => this with { Volume = enabled },
        "battery" => this with { Battery = enabled },
        "clock" => this with { Clock = enabled },
        "timer" => this with { Timer = enabled },
        "notifications" => this with { Notifications = enabled },
        "systemMonitor" => this with { SystemMonitor = enabled },
        _ => this,
    };
}

public sealed record UpdateSettings
{
    public static readonly string[] Channels = ["stable", "beta"];

    public bool AutoCheck { get; init; } = true;
    public int CheckIntervalHours { get; init; } = 24;
    public string Channel { get; init; } = "stable";
    public bool AutoInstall { get; init; }

    /// <summary>Última comprobación automática (UTC). Limita la frecuencia entre reinicios.</summary>
    public DateTimeOffset? LastCheck { get; init; }

    public UpdateSettings Normalize() => this with
    {
        // Como mucho una comprobación al día por defecto; nunca más de una por hora.
        CheckIntervalHours = Math.Clamp(CheckIntervalHours, 1, 24 * 30),
        Channel = Channels.FirstOrDefault(c => string.Equals(c, Channel, StringComparison.OrdinalIgnoreCase)) ?? "stable",
    };
}

/// <summary>
/// Atajos globales (RF-15). Un texto vacío desactiva ese atajo; uno no válido vuelve a su valor por defecto.
/// </summary>
public sealed record ShortcutSettings
{
    public const string DefaultToggleExpand = "Ctrl+Alt+I";
    public const string DefaultToggleHidden = "Ctrl+Alt+H";
    public const string DefaultDoNotDisturb = "Ctrl+Alt+D";

    public bool Enabled { get; init; } = true;

    /// <summary>Expandir o contraer la isla (o descartar el evento visible).</summary>
    public string ToggleExpand { get; init; } = DefaultToggleExpand;

    /// <summary>Ocultar o volver a mostrar la isla.</summary>
    public string ToggleHidden { get; init; } = DefaultToggleHidden;

    /// <summary>Activar o desactivar No molestar.</summary>
    public string DoNotDisturb { get; init; } = DefaultDoNotDisturb;

    public ShortcutSettings Normalize() => this with
    {
        ToggleExpand = Canonical(ToggleExpand, DefaultToggleExpand),
        ToggleHidden = Canonical(ToggleHidden, DefaultToggleHidden),
        DoNotDisturb = Canonical(DoNotDisturb, DefaultDoNotDisturb),
    };

    private static string Canonical(string? value, string fallback) =>
        value is null ? fallback
        : value.Trim().Length == 0 ? ""
        : Hotkey.TryParse(value, out var hotkey) ? hotkey.ToString()
        : fallback;
}

/// <summary>
/// Selección de sesiones multimedia. Las aplicaciones se identifican por su AUMID
/// (p. ej. "Spotify.exe" o "MSEdge"), el mismo que informa Windows.
/// </summary>
public sealed record MediaSettings
{
    /// <summary>Aplicación fijada: si tiene una sesión activa, se muestra esa. Vacío = seguir a Windows.</summary>
    public string PreferredApp { get; init; } = "";

    /// <summary>Aplicaciones cuyas sesiones nunca se muestran.</summary>
    public IReadOnlyList<string> IgnoredApps { get; init; } = [];

    public bool IsIgnored(string app) => IgnoredApps.Contains(app, StringComparer.OrdinalIgnoreCase);

    public bool IsPreferred(string app) =>
        PreferredApp.Length > 0 && string.Equals(PreferredApp, app, StringComparison.OrdinalIgnoreCase);

    /// <summary>Copia con la aplicación ignorada o no. Ignorar la preferida la deja de fijar.</summary>
    public MediaSettings WithIgnored(string app, bool ignored) => (this with
    {
        IgnoredApps = ignored ? [.. IgnoredApps, app] : IgnoredApps.Where(a => !string.Equals(a, app, StringComparison.OrdinalIgnoreCase)).ToArray(),
    }).Normalize();

    public MediaSettings Normalize()
    {
        var ignored = (IgnoredApps ?? [])
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Select(a => a.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var preferred = PreferredApp?.Trim() ?? "";
        if (ignored.Contains(preferred, StringComparer.OrdinalIgnoreCase))
            preferred = ""; // una aplicación no puede estar fijada e ignorada a la vez
        return this with { PreferredApp = preferred, IgnoredApps = ignored };
    }

    // La lista se compara por contenido: sin esto, cada guardado parecería un cambio.
    public bool Equals(MediaSettings? other) =>
        other is not null
        && string.Equals(PreferredApp, other.PreferredApp, StringComparison.Ordinal)
        && IgnoredApps.SequenceEqual(other.IgnoredApps, StringComparer.Ordinal);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(PreferredApp);
        foreach (var app in IgnoredApps)
            hash.Add(app);
        return hash.ToHashCode();
    }
}

public sealed record PrivacySettings
{
    public bool Telemetry { get; init; }
}
