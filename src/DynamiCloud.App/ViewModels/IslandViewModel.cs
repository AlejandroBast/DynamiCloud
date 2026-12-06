using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DynamiCloud.App.Demo;
using DynamiCloud.Application.Island;
using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Island;

namespace DynamiCloud.App.ViewModels;

/// <summary>
/// Estado de la isla para la vista. Recibe <see cref="IslandPresentationChanged"/> del bus
/// (desde cualquier hilo) y lo aplica en el hilo de interfaz.
/// </summary>
public sealed partial class IslandViewModel : ObservableObject, IDisposable
{
    private readonly StateManager _stateManager;
    private readonly DemoModule _demo;
    private readonly Dispatcher _dispatcher;
    private readonly IDisposable _subscription;

    [ObservableProperty]
    private IslandState _state = IslandState.Idle;

    // Los paneles conservan el último contenido mostrado para que el fundido
    // de salida no se quede en blanco cuando la actividad desaparece.
    [ObservableProperty]
    private ActivityViewModel? _primary;

    [ObservableProperty]
    private ActivityViewModel? _secondary;

    [ObservableProperty]
    private ActivityViewModel? _transient;

    [ObservableProperty]
    private bool _doNotDisturb;

    public IslandViewModel(IEventBus bus, StateManager state, DemoModule demo)
    {
        _stateManager = state;
        _demo = demo;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _subscription = bus.Subscribe<IslandPresentationChanged>(p => _dispatcher.BeginInvoke(() => Apply(p)));
        Apply(state.Current);
    }

    private void Apply(IslandPresentationChanged p)
    {
        if (Map(p.Primary) is { } primary)
            Primary = primary;
        if (Map(p.Secondary) is { } secondary)
            Secondary = secondary;
        if (Map(p.Transient) is { } transient)
            Transient = transient;
        State = p.State;
    }

    private static ActivityViewModel? Map(ActiveActivity? a) => a is null ? null : new ActivityViewModel(a.Content);

    [RelayCommand]
    private void Activate() => _stateManager.Activate();

    [RelayCommand]
    private void ToggleDoNotDisturb()
    {
        DoNotDisturb = !DoNotDisturb;
        _stateManager.SetDoNotDisturb(DoNotDisturb);
    }

    [RelayCommand]
    private async Task HideBriefly()
    {
        _stateManager.SetHidden(true);
        await Task.Delay(TimeSpan.FromSeconds(3));
        _stateManager.SetHidden(false);
    }

    [RelayCommand]
    private void DemoMedia() => _demo.ToggleMedia();

    [RelayCommand]
    private void DemoTimer() => _demo.ToggleTimer();

    [RelayCommand]
    private void DemoVolume() => _demo.ShowVolume();

    [RelayCommand]
    private void DemoBattery() => _demo.ShowBatteryAlert();

    public void Dispose() => _subscription.Dispose();
}
