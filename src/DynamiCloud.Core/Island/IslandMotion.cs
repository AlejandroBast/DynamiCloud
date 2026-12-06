namespace DynamiCloud.Core.Island;

/// <summary>
/// Duraciones de animación propuestas (SPECIFICATION.md §3, Animaciones).
/// </summary>
public static class IslandMotion
{
    public static readonly TimeSpan Expand = TimeSpan.FromMilliseconds(400);
    public static readonly TimeSpan Collapse = TimeSpan.FromMilliseconds(350);
    public static readonly TimeSpan Activity = TimeSpan.FromMilliseconds(300);
    public static readonly TimeSpan Notification = TimeSpan.FromMilliseconds(280);
    public static readonly TimeSpan Hover = TimeSpan.FromMilliseconds(150);

    /// <summary>Tiempo que un evento temporal permanece visible.</summary>
    public static readonly TimeSpan TemporaryDisplay = TimeSpan.FromSeconds(3);

    /// <summary>Tiempo que una alerta permanece visible si no se descarta.</summary>
    public static readonly TimeSpan AlertDisplay = TimeSpan.FromSeconds(5);

    /// <summary>Elige la duración de la transición entre dos estados.</summary>
    public static TimeSpan DurationFor(IslandState from, IslandState to)
    {
        if (to.IsTransient())
            return Notification;
        if (to == IslandState.Expanded)
            return Expand;
        if (from == IslandState.Expanded)
            return Collapse;

        var fromSize = IslandLayout.SizeFor(from);
        var toSize = IslandLayout.SizeFor(to);
        return toSize.Width * toSize.Height >= fromSize.Width * fromSize.Height ? Activity : Collapse;
    }

    public static TimeSpan DisplayTimeFor(IslandState transient) => transient switch
    {
        IslandState.Temporary => TemporaryDisplay,
        IslandState.Alert => AlertDisplay,
        _ => throw new ArgumentException($"{transient} no es un estado transitorio.", nameof(transient)),
    };
}
