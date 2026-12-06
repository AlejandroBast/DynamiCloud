using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Island;

namespace DynamiCloud.Core.Events;

/// <summary>Un módulo publica o actualiza una actividad.</summary>
public sealed record ActivityPosted(Activity Activity);

/// <summary>Un módulo (o el usuario) retira una actividad.</summary>
public sealed record ActivityCleared(string Key);

/// <summary>El usuario ha pulsado una acción de una actividad.</summary>
public sealed record ActivityActionInvoked(string Key, string ActionId);

/// <summary>El conjunto de actividades vigentes ha cambiado.</summary>
public sealed record ActivitiesChanged(IReadOnlyList<ActiveActivity> Active);

/// <summary>
/// Lo que la isla debe mostrar ahora.
/// </summary>
/// <param name="State">Estado visual.</param>
/// <param name="Primary">Actividad persistente principal.</param>
/// <param name="Secondary">Segunda actividad persistente (estado dividido).</param>
/// <param name="Transient">Evento transitorio visible, si lo hay.</param>
public sealed record IslandPresentationChanged(
    IslandState State,
    ActiveActivity? Primary,
    ActiveActivity? Secondary,
    ActiveActivity? Transient);
