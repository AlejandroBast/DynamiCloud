using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Island;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Application.Island;

/// <summary>
/// Traduce las actividades vigentes en un estado visual de la isla y publica
/// <see cref="IslandPresentationChanged"/>. También recibe las acciones del usuario
/// (expandir, descartar, ocultar, no molestar).
/// Flujo: EventBus → PriorityManager → StateManager → ViewModel.
/// </summary>
public sealed class StateManager : IDisposable
{
    private readonly IEventBus _bus;
    private readonly ILogger<StateManager> _logger;
    private readonly IslandStateMachine _machine = new();
    private readonly Lock _gate = new();
    private readonly IDisposable _subscription;

    private IReadOnlyList<ActiveActivity> _active = [];
    private IslandSelection _selection = IslandSelection.Empty;
    private HideReason _hidden;
    private bool _doNotDisturb;

    public StateManager(IEventBus bus, ILogger<StateManager> logger)
    {
        _bus = bus;
        _logger = logger;
        _subscription = bus.Subscribe<ActivitiesChanged>(e => Update(() => _active = e.Active));
        Current = new IslandPresentationChanged(IslandState.Idle, null, null, null);
    }

    /// <summary>Última presentación publicada.</summary>
    public IslandPresentationChanged Current { get; private set; }

    public bool IsHidden { get { lock (_gate) return _hidden != HideReason.None; } }

    public HideReason HiddenBy { get { lock (_gate) return _hidden; } }

    public bool DoNotDisturb { get { lock (_gate) return _doNotDisturb; } }

    /// <summary>
    /// Acción principal sobre la isla: descarta un evento transitorio visible
    /// o, si no lo hay, expande/contrae la actividad principal.
    /// </summary>
    public void Activate()
    {
        string? dismissKey = null;
        Update(() =>
        {
            if (_machine.Current.IsTransient() && _selection.Transient is { } transient)
                dismissKey = transient.Key;
            else if (_machine.IsExpanded)
                _machine.Collapse();
            else if (_selection.Primary is not null)
                _machine.Expand();
        });

        // Fuera del cerrojo: provoca ActivitiesChanged, que vuelve a entrar en Update.
        if (dismissKey is not null)
            _bus.Publish(new ActivityCleared(dismissKey));
    }

    public void Collapse() => Update(() => _machine.Collapse());

    /// <summary>Ocultación pedida por el usuario.</summary>
    public void SetHidden(bool hidden) => SetHidden(HideReason.User, hidden);

    /// <summary>Alterna la ocultación pedida por el usuario. Devuelve si queda oculta por él.</summary>
    public bool ToggleUserHidden()
    {
        var hidden = false;
        Update(() =>
        {
            _hidden ^= HideReason.User;
            hidden = _hidden.HasFlag(HideReason.User);
        });
        return hidden;
    }

    /// <summary>Activa o retira un motivo de ocultación; los demás se conservan.</summary>
    public void SetHidden(HideReason reason, bool hidden) =>
        Update(() => _hidden = hidden ? _hidden | reason : _hidden & ~reason);

    public void SetDoNotDisturb(bool enabled) => Update(() => _doNotDisturb = enabled);

    private void Update(Action mutate)
    {
        IslandPresentationChanged? changed = null;
        lock (_gate)
        {
            mutate();
            _selection = PriorityManager.Select(_active, _doNotDisturb);

            var baseState = _hidden != HideReason.None ? IslandState.Hidden
                : _selection.Primary is null ? IslandState.Idle
                : _selection.Secondary is null ? IslandState.Active
                : IslandState.Split;

            // Sin actividad principal no hay nada que expandir.
            if (_selection.Primary is null)
                _machine.Collapse();
            _machine.SetBase(baseState);

            _machine.DismissTransient();
            if (_selection.Transient is not null)
                _machine.ShowTransient(_selection.TransientIsAlert ? IslandState.Alert : IslandState.Temporary);

            var next = new IslandPresentationChanged(
                _machine.Current, _selection.Primary, _selection.Secondary,
                _machine.Current.IsTransient() ? _selection.Transient : null);

            if (next != Current)
            {
                if (next.State != Current.State)
                    _logger.LogDebug("Isla: {Previous} -> {State}", Current.State, next.State);
                Current = next;
                changed = next;
            }

            // Se publica dentro del cerrojo para mantener el orden de las presentaciones.
            if (changed is not null)
                _bus.Publish(changed);
        }
    }

    public void Dispose() => _subscription.Dispose();
}
