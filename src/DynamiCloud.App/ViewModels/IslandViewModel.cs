using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DynamiCloud.App.Demo;
using DynamiCloud.App.Interop;
using DynamiCloud.App.Services;
using DynamiCloud.Application.Island;
using DynamiCloud.Application.Updates;
using DynamiCloud.Core.Activities;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Island;
using DynamiCloud.Core.Settings;
using DynamiCloud.Infrastructure.Startup;
using DynamiCloud.Modules.Media;
using DynamiCloud.Modules.Timer;
using Microsoft.Extensions.Logging;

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

    [ObservableProperty]
    private bool _isClockEnabled;

    [ObservableProperty]
    private bool _isStopwatchActive;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _autoCheckUpdates;

    [ObservableProperty]
    private bool _hideOnFullscreen;

    public IslandViewModel(IEventBus bus, StateManager state, DemoModule demo, TimerModule timer, ClockModule clock,
        UpdateCoordinator updates, IDialogService dialogs, ISettingsStore settings, AutoStart autoStart,
        ILogger<IslandViewModel> logger, MediaModule media)
    {
        _media = media;
        _settings = settings;
        _autoStart = autoStart;
        _logger = logger;
        _bus = bus;
        _stateManager = state;
        _demo = demo;
        _timer = timer;
        _clock = clock;
        _updates = updates;
        _dialogs = dialogs;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _subscription = bus.Subscribe<IslandPresentationChanged>(p => _dispatcher.BeginInvoke(() => Apply(p)));
        _updates.StateChanged += OnUpdateStateChanged;
        _doNotDisturb = settings.Current.Behavior.DoNotDisturb;
        _startWithWindows = settings.Current.Behavior.StartWithWindows;
        _autoCheckUpdates = settings.Current.Updates.AutoCheck;
        _hideOnFullscreen = settings.Current.Behavior.HideOnFullscreen;
        settings.Changed += OnSettingsChanged;
        Apply(state.Current);
    }

    /// <summary>
    /// Cambios hechos en el panel de configuración (o en cualquier otro sitio): se aplican
    /// al momento y el menú refleja el valor nuevo.
    /// </summary>
    private void OnSettingsChanged(object? sender, AppSettings s) =>
        _dispatcher.BeginInvoke(() =>
        {
            DoNotDisturb = s.Behavior.DoNotDisturb;
            _stateManager.SetDoNotDisturb(s.Behavior.DoNotDisturb);
            HideOnFullscreen = s.Behavior.HideOnFullscreen;
            AutoCheckUpdates = s.Updates.AutoCheck;
            StartWithWindows = s.Behavior.StartWithWindows;
            if (_clock.IsEnabled != s.Modules.Clock)
                _clock.SetEnabled(s.Modules.Clock);
            IsClockEnabled = _clock.IsEnabled;
        });

    private readonly ISettingsStore _settings;
    private readonly MediaModule _media;
    private readonly AutoStart _autoStart;
    private readonly ILogger<IslandViewModel> _logger;

    private readonly IEventBus _bus;
    private readonly TimerModule _timer;
    private readonly ClockModule _clock;
    private readonly UpdateCoordinator _updates;
    private readonly IDialogService _dialogs;

    /// <summary>Versión instalada, para el menú.</summary>
    public string VersionLabel => $"DynamiCloud {_updates.CurrentVersion}";

    private void OnUpdateStateChanged(object? sender, EventArgs e) =>
        _dispatcher.BeginInvoke(() =>
        {
            DownloadUpdateCommand.NotifyCanExecuteChanged();
            InstallUpdateCommand.NotifyCanExecuteChanged();
        });

    [RelayCommand]
    private Task CheckUpdates() => _updates.CheckAsync();

    [RelayCommand(CanExecute = nameof(CanDownloadUpdate))]
    private Task DownloadUpdate() => _updates.DownloadAsync();

    private bool CanDownloadUpdate() => _updates.CanDownload;

    [RelayCommand(CanExecute = nameof(CanInstallUpdate))]
    private void InstallUpdate()
    {
        // No cerrar ni reiniciar sin confirmación (SPECIFICATION.md §10).
        if (_dialogs.Confirm("Instalar actualización",
                $"DynamiCloud se cerrará, instalará la versión {_updates.AvailableVersion} y se volverá a abrir.\n¿Continuar?"))
            _updates.InstallAndRestart();
    }

    private bool CanInstallUpdate() => _updates.CanInstall;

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

    private ActivityViewModel? Map(ActiveActivity? a) =>
        a is null ? null : new ActivityViewModel(a.Content, actionId => _bus.Publish(new ActivityActionInvoked(a.Key, actionId)));

    /// <summary>
    /// Acción principal (clic en la bandeja, atajo). Si el usuario ocultó la isla,
    /// primero la vuelve a mostrar.
    /// </summary>
    [RelayCommand]
    private void Activate()
    {
        if (_stateManager.HiddenBy.HasFlag(HideReason.User))
            _stateManager.SetHidden(false);
        else
            _stateManager.Activate();
    }

    /// <summary>Oculta la isla hasta que se vuelva a pedir (RF-15).</summary>
    [RelayCommand]
    private void ToggleHidden()
    {
        var hidden = _stateManager.ToggleUserHidden();
        _logger.LogInformation("Isla {State} por el usuario", hidden ? "oculta" : "visible");
    }

    [RelayCommand]
    private void ToggleDoNotDisturb()
    {
        DoNotDisturb = !DoNotDisturb;
        _stateManager.SetDoNotDisturb(DoNotDisturb);
        var value = DoNotDisturb;
        _settings.Update(s => s with { Behavior = s.Behavior with { DoNotDisturb = value } });
    }

    /// <summary>Lleva la isla al siguiente monitor y lo recuerda (RF-12).</summary>
    [RelayCommand(CanExecute = nameof(HasSeveralDisplays))]
    private void MoveToNextDisplay()
    {
        var displays = Displays.GetAll();
        var current = DisplayLayout.Choose(displays, _settings.Current.Appearance.Display);
        if (current is null || DisplayLayout.Next(displays, current) is not { } next)
            return;
        var preference = DisplayLayout.PreferenceFor(next);
        _settings.Update(s => s with { Appearance = s.Appearance with { Display = preference } });
        _logger.LogInformation("Isla movida a {Display}", next.DeviceName);
    }

    private static bool HasSeveralDisplays() => Displays.GetAll().Count > 1;

    [RelayCommand]
    private void ToggleHideOnFullscreen()
    {
        HideOnFullscreen = !HideOnFullscreen;
        var value = HideOnFullscreen;
        _settings.Update(s => s with { Behavior = s.Behavior with { HideOnFullscreen = value } });
    }

    [RelayCommand]
    private void ToggleAutoCheckUpdates()
    {
        AutoCheckUpdates = !AutoCheckUpdates;
        var value = AutoCheckUpdates;
        _settings.Update(s => s with { Updates = s.Updates with { AutoCheck = value } });
    }

    [RelayCommand]
    private void ToggleStartWithWindows()
    {
        var enable = !_autoStart.IsEnabled;
        try
        {
            _autoStart.SetEnabled(enable);
            _settings.Update(s => s with { Behavior = s.Behavior with { StartWithWindows = enable } });
            _logger.LogInformation("Inicio con Windows {State}", enable ? "activado" : "desactivado");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            _logger.LogError(ex, "No se pudo cambiar el inicio con Windows");
        }
        StartWithWindows = _autoStart.IsEnabled;
        MoveToNextDisplayCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private async Task HideBriefly()
    {
        _stateManager.SetHidden(true);
        await Task.Delay(TimeSpan.FromSeconds(3));
        _stateManager.SetHidden(false);
    }

    [RelayCommand]
    private void StartTimer(string minutes) => _timer.StartTimer(TimeSpan.FromMinutes(int.Parse(minutes)));

    [RelayCommand]
    private void ToggleStopwatch()
    {
        if (_timer.IsStopwatchActive)
            _timer.ResetStopwatch();
        else
            _timer.StartStopwatch();
        IsStopwatchActive = _timer.IsStopwatchActive;
    }

    /// <summary>Sincroniza las marcas del menú con el estado real (p. ej. cronómetro detenido desde la isla).</summary>
    public void RefreshMenuState()
    {
        IsStopwatchActive = _timer.IsStopwatchActive;
        IsClockEnabled = _clock.IsEnabled;
        StartWithWindows = _autoStart.IsEnabled;
    }

    /// <summary>Entradas del menú para elegir o fijar la sesión multimedia (se piden al abrirlo).</summary>
    public IReadOnlyList<MediaMenuEntry> MediaMenuEntries() =>
        MediaMenu.Build(_media.GetSessions(), _settings.Current.Media);

    public void ExecuteMediaMenu(MediaMenuEntry entry)
    {
        if (entry.SessionId is { } id)
            _media.ChooseSession(id);
        else if (entry.FixApp is { } app)
        {
            var fix = !entry.IsChecked;
            _settings.Update(s => s with { Media = s.Media with { PreferredApp = fix ? app : "" } });
            _logger.LogInformation("Aplicación multimedia {State}: {App}", fix ? "fijada" : "sin fijar", MediaModule.FriendlyAppName(app));
        }
    }

    [RelayCommand]
    private void ToggleClock()
    {
        _clock.SetEnabled(!_clock.IsEnabled);
        IsClockEnabled = _clock.IsEnabled;
        var value = IsClockEnabled;
        _settings.Update(s => s with { Modules = s.Modules with { Clock = value } });
        StartWithWindows = _autoStart.IsEnabled;
    }

    [RelayCommand]
    private void DemoVolume() => _demo.ShowVolume();

    [RelayCommand]
    private void DemoBattery() => _demo.ShowBatteryAlert();

    public void Dispose()
    {
        _updates.StateChanged -= OnUpdateStateChanged;
        _settings.Changed -= OnSettingsChanged;
        _subscription.Dispose();
    }
}
