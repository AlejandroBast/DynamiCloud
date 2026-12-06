namespace DynamiCloud.Core.Island;

/// <summary>Monitor conectado: nombre de dispositivo (\.\DISPLAY2), área de trabajo en píxeles físicos y escala (1,25 = 125 %).</summary>
public sealed record DisplayInfo(string DeviceName, bool IsPrimary, PixelRect WorkArea, double Scale);

/// <summary>
/// Monitor de la isla y su posición (RF-12). La preferencia guarda el nombre del dispositivo
/// o <see cref="Primary"/>; si ese monitor no está conectado se usa el principal, sin olvidar
/// la preferencia, así la isla vuelve a su sitio al reconectarlo.
/// </summary>
public static class DisplayLayout
{
    public const string Primary = "primary";

    public static DisplayInfo? Choose(IReadOnlyList<DisplayInfo> displays, string? preferred)
    {
        if (!string.IsNullOrWhiteSpace(preferred) && !string.Equals(preferred, Primary, StringComparison.OrdinalIgnoreCase))
        {
            var match = displays.FirstOrDefault(d => string.Equals(d.DeviceName, preferred, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;
        }
        return displays.FirstOrDefault(d => d.IsPrimary) ?? displays.FirstOrDefault();
    }

    /// <summary>Monitor siguiente de izquierda a derecha (y de arriba abajo), en ciclo.</summary>
    public static DisplayInfo? Next(IReadOnlyList<DisplayInfo> displays, DisplayInfo current)
    {
        if (displays.Count < 2)
            return null;
        var ordered = displays.OrderBy(d => d.WorkArea.Left).ThenBy(d => d.WorkArea.Top).ToList();
        var index = ordered.FindIndex(d => d.DeviceName == current.DeviceName);
        return ordered[(index + 1) % ordered.Count];
    }

    /// <summary>Valor que se guarda en la configuración para ese monitor.</summary>
    public static string PreferenceFor(DisplayInfo display) => display.IsPrimary ? Primary : display.DeviceName;

    /// <summary>
    /// Esquina superior izquierda de la ventana, en píxeles físicos, para que la isla quede
    /// arriba al centro, a la izquierda o a la derecha del área de trabajo.
    /// </summary>
    public static (int X, int Y) WindowOrigin(DisplayInfo display, double windowWidthDip, string position, double sideMarginDip)
    {
        var area = display.WorkArea;
        var width = (int)Math.Round(windowWidthDip * display.Scale);
        var margin = (int)Math.Round(sideMarginDip * display.Scale);
        var x = position switch
        {
            "TopLeft" => area.Left + margin,
            "TopRight" => area.Right - width - margin,
            _ => area.Left + (area.Width - width) / 2,
        };
        return (x, area.Top);
    }
}
