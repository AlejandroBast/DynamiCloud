namespace DynamiCloud.Core.Island;

/// <summary>Rectángulo en píxeles físicos (izquierda, arriba, derecha, abajo).</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}

/// <summary>
/// Decide si una ventana ocupa su monitor completo (RF-13). Se usa el monitor entero,
/// no el área de trabajo: una ventana maximizada deja ver la barra de tareas y no cuenta.
/// </summary>
public static class FullscreenRule
{
    /// <summary>Margen en píxeles para bordes invisibles y redondeos.</summary>
    public const int Tolerance = 2;

    /// <summary>Clases de ventana del escritorio y del shell, que cubren el monitor sin ser apps.</summary>
    public static readonly IReadOnlySet<string> ShellClasses =
        new HashSet<string>(StringComparer.Ordinal) { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

    public static bool Covers(PixelRect window, PixelRect monitor) =>
        window.Left <= monitor.Left + Tolerance
        && window.Top <= monitor.Top + Tolerance
        && window.Right >= monitor.Right - Tolerance
        && window.Bottom >= monitor.Bottom - Tolerance;

    public static bool IsFullscreen(PixelRect window, PixelRect monitor, string windowClass) =>
        !ShellClasses.Contains(windowClass) && monitor.Width > 0 && monitor.Height > 0 && Covers(window, monitor);
}
