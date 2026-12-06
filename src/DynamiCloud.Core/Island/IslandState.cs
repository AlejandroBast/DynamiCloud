namespace DynamiCloud.Core.Island;

/// <summary>
/// Estados visuales de la isla (SPECIFICATION.md §3).
/// </summary>
public enum IslandState
{
    /// <summary>Isla mínima sin actividad.</summary>
    Idle,

    /// <summary>Resumen de una actividad persistente.</summary>
    Active,

    /// <summary>Información detallada y controles.</summary>
    Expanded,

    /// <summary>Evento breve; vuelve al estado anterior al expirar.</summary>
    Temporary,

    /// <summary>Dos actividades simultáneas.</summary>
    Split,

    /// <summary>Evento prioritario; vuelve al estado anterior al expirar o descartarse.</summary>
    Alert,

    /// <summary>Oculta por preferencias o pantalla completa.</summary>
    Hidden,
}

public static class IslandStateExtensions
{
    /// <summary>Estados que se muestran encima del estado base y luego se retiran.</summary>
    public static bool IsTransient(this IslandState state) =>
        state is IslandState.Temporary or IslandState.Alert;

    /// <summary>Estados base válidos para una actividad persistente.</summary>
    public static bool IsBase(this IslandState state) =>
        state is IslandState.Idle or IslandState.Active or IslandState.Split or IslandState.Hidden;
}
