using DynamiCloud.Core.Activities;

namespace DynamiCloud.Application.Island;

/// <summary>Resultado de la selección: qué mostrar en la isla.</summary>
public sealed record IslandSelection(ActiveActivity? Transient, ActiveActivity? Primary, ActiveActivity? Secondary)
{
    public static readonly IslandSelection Empty = new(null, null, null);

    /// <summary>El transitorio se presenta como alerta si su prioridad alcanza el umbral.</summary>
    public bool TransientIsAlert => Transient?.Priority >= EventPriorities.AlertThreshold;
}

/// <summary>
/// Elige qué actividades ocupan la isla según prioridad (SPECIFICATION.md §7).
/// Función pura: no guarda estado.
/// </summary>
public static class PriorityManager
{
    public static IslandSelection Select(IReadOnlyCollection<ActiveActivity> active, bool doNotDisturb)
    {
        ArgumentNullException.ThrowIfNull(active);

        // Mayor prioridad primero; a igualdad, la más reciente.
        var ordered = active
            .OrderByDescending(a => a.Priority)
            .ThenByDescending(a => a.PostedAt)
            .ToList();

        var transient = ordered.FirstOrDefault(a =>
            !a.IsPersistent && (!doNotDisturb || a.Priority >= EventPriorities.AlertThreshold));

        var persistent = ordered.Where(a => a.IsPersistent).Take(2).ToList();

        return new IslandSelection(
            transient,
            persistent.ElementAtOrDefault(0),
            persistent.ElementAtOrDefault(1));
    }
}
