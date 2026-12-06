namespace DynamiCloud.Core.Island;

public sealed class IslandStateChangedEventArgs(IslandState previous, IslandState current) : EventArgs
{
    public IslandState Previous { get; } = previous;
    public IslandState Current { get; } = current;
}

/// <summary>
/// Calcula el estado visible de la isla a partir de tres capas:
/// estado base (Idle/Active/Split/Hidden), expansión solicitada por el usuario
/// y un evento transitorio opcional (Temporary/Alert) que se superpone y luego se retira.
/// Versión mínima para el prototipo v0.0.1; el PriorityManager completo llega en v0.0.2.
/// </summary>
public sealed class IslandStateMachine
{
    private IslandState _base = IslandState.Idle;
    private bool _expanded;
    private IslandState? _transient;

    public event EventHandler<IslandStateChangedEventArgs>? StateChanged;

    public IslandState Current { get; private set; } = IslandState.Idle;

    public IslandState Base => _base;

    public bool IsExpanded => _expanded;

    public IslandState? Transient => _transient;

    /// <summary>Cambia el estado base (Idle, Active, Split o Hidden).</summary>
    public void SetBase(IslandState state)
    {
        if (!state.IsBase())
            throw new ArgumentException($"{state} no es un estado base.", nameof(state));

        _base = state;
        if (state == IslandState.Hidden)
            _expanded = false;
        Recompute();
    }

    public void Expand()
    {
        if (_base == IslandState.Hidden)
            return;
        _expanded = true;
        Recompute();
    }

    public void Collapse()
    {
        _expanded = false;
        Recompute();
    }

    public void ToggleExpanded()
    {
        if (_expanded)
            Collapse();
        else
            Expand();
    }

    /// <summary>
    /// Muestra un evento transitorio. Un Temporary no sustituye a una Alert activa.
    /// </summary>
    /// <returns><c>true</c> si el evento pasó a ser visible.</returns>
    public bool ShowTransient(IslandState state)
    {
        if (!state.IsTransient())
            throw new ArgumentException($"{state} no es un estado transitorio.", nameof(state));

        if (_transient == IslandState.Alert && state == IslandState.Temporary)
            return false;

        _transient = state;
        Recompute();
        return true;
    }

    /// <summary>Retira el evento transitorio y vuelve al estado anterior.</summary>
    public void DismissTransient()
    {
        if (_transient is null)
            return;
        _transient = null;
        Recompute();
    }

    private void Recompute()
    {
        IslandState next;
        if (_transient is { } transient && (_base != IslandState.Hidden || transient == IslandState.Alert))
            next = transient;
        else if (_base == IslandState.Hidden)
            next = IslandState.Hidden;
        else if (_expanded)
            next = IslandState.Expanded;
        else
            next = _base;

        if (next == Current)
            return;

        var previous = Current;
        Current = next;
        StateChanged?.Invoke(this, new IslandStateChangedEventArgs(previous, next));
    }
}
