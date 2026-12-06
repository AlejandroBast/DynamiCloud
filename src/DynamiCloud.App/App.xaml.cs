using System.Windows;
using System.Windows.Threading;
using DynamiCloud.App.Demo;
using DynamiCloud.App.ViewModels;
using DynamiCloud.Application;
using DynamiCloud.Application.Activities;
using DynamiCloud.Application.Island;
using DynamiCloud.Application.Modules;
using DynamiCloud.Core.Modules;
using DynamiCloud.Infrastructure;
using DynamiCloud.Infrastructure.Logging;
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

        // Módulos de sistema (multimedia) y módulo de demostración para estados aún sin módulo real.
        services.AddDynamiCloudModules();
        services.AddSingleton<DemoModule>();
        services.AddSingleton<IDynamiCloudModule>(sp => sp.GetRequiredService<DemoModule>());

        services.AddSingleton<Services.IDialogService, Services.DialogService>();
        services.AddSingleton<IslandViewModel>();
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

        // Suscribir los gestores al bus antes de que los módulos publiquen.
        _services.GetRequiredService<ActivityManager>();
        _services.GetRequiredService<StateManager>();

        var window = _services.GetRequiredService<MainWindow>();
        window.Closed += (_, _) => Shutdown();
        window.Show();

        await _services.GetRequiredService<ModuleManager>().StartAllAsync(CancellationToken.None);

        // Desarrollo: "--demo" arranca con música simulada; "--demo-split" añade el temporizador.
        var demo = _services.GetRequiredService<DemoModule>();
        if (e.Args.Contains("--demo") || e.Args.Contains("--demo-split"))
            demo.ToggleMedia();
        if (e.Args.Contains("--demo-split"))
            demo.ToggleTimer();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger?.LogError(e.Exception, "Error en el hilo de interfaz");
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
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
