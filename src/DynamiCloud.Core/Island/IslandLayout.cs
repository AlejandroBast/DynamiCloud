namespace DynamiCloud.Core.Island;

/// <summary>Tamaño de la isla en DIP.</summary>
public readonly record struct IslandSize(double Width, double Height);

/// <summary>
/// Dimensiones y geometría de la isla por estado (SPECIFICATION.md §3).
/// </summary>
public static class IslandLayout
{
    /// <summary>Margen superior respecto al área de trabajo.</summary>
    public const double TopMargin = 8;

    /// <summary>Radio máximo de las esquinas cuando la isla crece en altura.</summary>
    public const double MaxCornerRadius = 28;

    public static readonly IslandSize Idle = new(130, 30);
    public static readonly IslandSize Active = new(220, 36);
    public static readonly IslandSize Expanded = new(340, 160);
    public static readonly IslandSize Temporary = new(280, 42);
    public static readonly IslandSize Split = new(260, 36);
    public static readonly IslandSize Alert = new(280, 48);

    /// <summary>Tamaño máximo que puede ocupar la isla; define el área de la ventana.</summary>
    public static IslandSize Max => Expanded;

    public static IslandSize SizeFor(IslandState state) => state switch
    {
        IslandState.Idle => Idle,
        IslandState.Active => Active,
        IslandState.Expanded => Expanded,
        IslandState.Temporary => Temporary,
        IslandState.Split => Split,
        IslandState.Alert => Alert,
        // Oculta: conserva la silueta mínima mientras se desvanece.
        IslandState.Hidden => Idle,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };

    /// <summary>
    /// Radio adaptativo: cápsula completa en alturas compactas, limitado en estados altos.
    /// Es continuo respecto a la altura para que la animación no salte.
    /// </summary>
    public static double CornerRadiusFor(double height) =>
        height <= 0 ? 0 : Math.Min(height / 2, MaxCornerRadius);
}
