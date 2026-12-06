using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using DynamiCloud.App.Demo;
using DynamiCloud.App.ViewModels;
using DynamiCloud.Application;
using DynamiCloud.Application.Activities;
using DynamiCloud.Application.Island;
using DynamiCloud.Application.Modules;
using DynamiCloud.Application.Updates;
using DynamiCloud.App.Interop;
using DynamiCloud.App.Services;
using DynamiCloud.Core.Input;
using DynamiCloud.Core.Island;
using DynamiCloud.Core.Modules;
using DynamiCloud.Core.Settings;
using DynamiCloud.Infrastructure;
using DynamiCloud.Infrastructure.Logging;
using DynamiCloud.Infrastructure.Startup;
using DynamiCloud.Modules.Timer;
using DynamiCloud.Modules;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.App;

/// <summary>
/// Raíz de composición: registra dependencias, arranca los módulos y muestra la isla.
/// El punto de entrada está en <see cref="Program"/>.
/// </summary>
public partial class App : System.Windows.Application
{
    private ServiceProvider? _services;
    private ILogger<App>? _logger;
    private TrayIcon? _tray;
    private ExitSignal? _exitSignal;
    private FullscreenWatcher? _fullscreen;
    private GlobalHotkeys? _hotkeys;
    private bool _hotkeysPaused;
    private ShortcutSettings? _appliedShortcuts;
    private SettingsWindow? _settingsWindow;
    private SettingsPanelContext? _settingsContext;
    private EventHandler? _displayChanged;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Desarrollo: "--verbose" registra también mensajes de depuración.
        var verbose = e.Args.Contains("--verbose");
        var paths = new AppPaths();
        var fileLogger = LoggingSetup.CreateLogger(paths, verbose);

        var services = new ServiceCollection();
        services.AddLogging(b => b.AddDynamiCloudFileLogging(fileLogger, verbose));
        services.AddDynamiCloudCore();
        services.AddDynamiCloudInfrastructure(paths);

        // Módulos de sistema y módulo de demostración (eventos difíciles de provocar a mano).
        services.AddDynamiCloudModules();
        services.AddSingleton<DemoModule>();
        services.AddSingleton<IDynamiCloudModule>(sp => sp.GetRequiredService<DemoModule>());

        services.AddSingleton(_ => new AutoStart());
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IslandViewModel>();
        services.AddTransient(sp => new SettingsViewModel(
            sp.GetRequiredService<ISettingsStore>(),
            sp.GetRequiredService<AutoStart>(),
            _settingsContext ?? throw new InvalidOperationException("Panel sin contexto"),
            sp.GetRequiredService<ILogger<SettingsViewModel>>()));
        services.AddSingleton<MainWindow>();

        _services = services.BuildServiceProvider();
        _logger = _services.GetRequiredService<ILogger<App>>();
        _logger.LogInformation("DynamiCloud {Version} iniciado", typeof(App).Assembly.GetName().Version?.ToString(3));

        // Un fallo inesperado se registra; la isla sigue funcionando si es posible.
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _logger.LogCritical(args.ExceptionObject as Exception, "Excepción no controlada");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _logger.LogError(args.Exception, "Tarea con excepción no observada");
            args.SetObserved();
        };

        // El desinstalador pide el cierre por esta vía.
        _exitSignal = ExitSignal.Listen(() => Dispatcher.BeginInvoke(() =>
        {
            _logger.LogInformation("Cierre solicitado por el desinstalador");
            Shutdown();
        }));

        // Suscribir los gestores al bus antes de que los módulos publiquen.
        _services.GetRequiredService<ActivityManager>();
        var stateManager = _services.GetRequiredService<StateManager>();

        var settings = ApplyStartupSettings(stateManager);
        RegisterSettingsPanel(settings.Modules);

        var window = _services.GetRequiredService<MainWindow>();
        window.Closed += (_, _) => Shutdown();
        window.Show();

        StartFullscreenDetection(window, stateManager);
        StartHotkeys(window);

        try
        {
            var viewModel = _services.GetRequiredService<IslandViewModel>();
            _tray = new TrayIcon(() => viewModel.ActivateCommand.Execute(null), window.ShowMenuAtCursor);
        }
        catch (Exception ex)
        {
            // Sin bandeja la isla sigue siendo utilizable desde su propio menú.
            _logger.LogError(ex, "No se pudo crear el icono de la bandeja");
        }

        // El reloj siempre se inicia: se muestra u oculta en caliente desde el menú.
        await _services.GetRequiredService<ModuleManager>().StartAllAsync(CancellationToken.None,
            id => id == ClockModule.ModuleId || settings.Modules.IsEnabled(id));

        // Comprobación automática con retraso: nunca compite con el arranque.
        _services.GetRequiredService<AutoUpdateScheduler>().Start();
    }

    /// <summary>
    /// Oculta la isla mientras haya una aplicación a pantalla completa en su monitor
    /// (RF-13, <c>behavior.hideOnFullscreen</c>). Las alertas siguen mostrándose.
    /// </summary>
    private void StartFullscreenDetection(MainWindow window, StateManager stateManager)
    {
        var store = _services!.GetRequiredService<ISettingsStore>();
        try
        {
            var watcher = new FullscreenWatcher(new WindowInteropHelper(window).Handle);
            _fullscreen = watcher;
            _logger!.LogDebug("Detección de pantalla completa: ganchos {Active}", watcher.HooksActive);

            void Apply() => stateManager.SetHidden(HideReason.Fullscreen,
                store.Current.Behavior.HideOnFullscreen && watcher.IsFullscreen);

            watcher.Changed += fullscreen =>
            {
                _logger!.LogDebug("Pantalla completa: {Fullscreen}", fullscreen);
                Apply();
            };
            // Tras cambiar de monitor, la pantalla completa se mide en el nuevo.
            store.Changed += (_, _) => Dispatcher.BeginInvoke(() =>
            {
                watcher.Refresh();
                Apply();
            });
            _displayChanged = (_, _) => Dispatcher.BeginInvoke(watcher.Refresh);
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += _displayChanged;
            Apply();
        }
        catch (Exception ex)
        {
            // Sin detección la isla sigue funcionando; simplemente no se oculta sola.
            _logger!.LogError(ex, "No se pudo iniciar la detección de pantalla completa");
        }
    }

    /// <summary>
    /// Atajos globales (RF-15): expandir, ocultar y No molestar. Se vuelven a registrar
    /// cuando cambian en las preferencias y se pausan mientras el panel captura una combinación.
    /// </summary>
    private void StartHotkeys(MainWindow window)
    {
        var store = _services!.GetRequiredService<ISettingsStore>();
        try
        {
            _hotkeys = new GlobalHotkeys(new WindowInteropHelper(window).Handle);
            store.Changed += (_, _) => Dispatcher.BeginInvoke(() => ApplyHotkeys(force: false));
            ApplyHotkeys(force: true);
        }
        catch (Exception ex)
        {
            _logger!.LogError(ex, "No se pudieron registrar los atajos globales");
        }
    }

    private void ApplyHotkeys(bool force)
    {
        if (_hotkeys is null || _hotkeysPaused)
            return;
        var services = _services!;
        var shortcuts = services.GetRequiredService<ISettingsStore>().Current.Shortcuts;
        if (!force && shortcuts == _appliedShortcuts)
            return;
        _appliedShortcuts = shortcuts;

        var viewModel = services.GetRequiredService<IslandViewModel>();
        var bindings = new List<(Hotkey, Action)>();
        void Bind(string text, Action action)
        {
            if (Hotkey.TryParse(text, out var hotkey))
                bindings.Add((hotkey, action));
        }
        if (shortcuts.Enabled)
        {
            Bind(shortcuts.ToggleExpand, () => viewModel.ActivateCommand.Execute(null));
            Bind(shortcuts.ToggleHidden, () => viewModel.ToggleHiddenCommand.Execute(null));
            Bind(shortcuts.DoNotDisturb, () => viewModel.ToggleDoNotDisturbCommand.Execute(null));
        }

        var failed = _hotkeys.Register(bindings);
        foreach (var hotkey in failed)
            _logger!.LogWarning("Atajo {Hotkey} no disponible: lo usa otra aplicación", hotkey);
        _logger!.LogInformation("Atajos globales registrados: {Count}", bindings.Count - failed.Count);
    }

    private void PauseHotkeys(bool paused)
    {
        if (_hotkeysPaused == paused)
            return;
        _hotkeysPaused = paused;
        if (paused)
            _hotkeys?.UnregisterAll();
        else
            ApplyHotkeys(force: true);
    }

    /// <summary>Abre el panel de configuración (o lo trae al frente si ya está abierto).</summary>
    public void OpenSettings()
    {
        if (_settingsWindow is { } open)
        {
            if (open.WindowState == WindowState.Minimized)
                open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }

        var viewModel = _services!.GetRequiredService<SettingsViewModel>();
        viewModel.ShortcutCaptureChanged += PauseHotkeys;
        var window = new SettingsWindow(viewModel);
        window.Closed += (_, _) =>
        {
            viewModel.ShortcutCaptureChanged -= PauseHotkeys;
            PauseHotkeys(false);
            _settingsWindow = null;
        };
        _settingsWindow = window;
        window.Show();
        window.Activate();
        _logger!.LogInformation("Panel de configuración abierto");
    }

    /// <summary>Datos del panel de configuración; los módulos son los que arrancan ahora.</summary>
    private void RegisterSettingsPanel(ModuleSettings runningModules)
    {
        var services = _services!;
        var paths = services.GetRequiredService<AppPaths>();
        var updates = services.GetRequiredService<UpdateCoordinator>();
        _settingsContext = new SettingsPanelContext(
            updates.CurrentVersion,
            paths.DataRoot,
            runningModules,
            Displays.GetAll,
            () => updates.CheckAsync(),
            folder => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{folder}\"")),
            () => services.GetRequiredService<DynamiCloud.Modules.Media.MediaModule>().SeenApps);
    }

    /// <summary>Aplica las preferencias guardadas antes de mostrar la isla.</summary>
    private AppSettings ApplyStartupSettings(StateManager stateManager)
    {
        var services = _services!;
        var store = services.GetRequiredService<ISettingsStore>();

        // El registro de Windows manda sobre el inicio automático: el usuario puede
        // quitarlo desde fuera (p. ej. con otra herramienta) y la preferencia lo refleja.
        try
        {
            var registered = services.GetRequiredService<AutoStart>().IsEnabled;
            store.Update(s => s with { Behavior = s.Behavior with { StartWithWindows = registered } });
        }
        catch (Exception ex)
        {
            _logger!.LogWarning(ex, "No se pudo leer el inicio automático");
        }

        var settings = store.Current;
        stateManager.SetDoNotDisturb(settings.Behavior.DoNotDisturb);
        services.GetRequiredService<ClockModule>().SetEnabled(settings.Modules.Clock);
        return settings;

    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger?.LogError(e.Exception, "Error en el hilo de interfaz");
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _exitSignal?.Dispose();
        if (_displayChanged is not null)
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= _displayChanged;
        _fullscreen?.Dispose();
        _hotkeys?.Dispose();
        if (_services is not null)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            try
            {
                _services.GetRequiredService<ModuleManager>().StopAllAsync(cts.Token).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
                // Cierre ordenado con límite de tiempo: no bloquear la salida.
            }
            _logger?.LogInformation("DynamiCloud cerrado");
            _services.Dispose();
        }
        base.OnExit(e);
    }
}
