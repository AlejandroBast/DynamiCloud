using System.Windows;
using DynamiCloud.App.Demo;
using DynamiCloud.App.ViewModels;
using DynamiCloud.Application;
using DynamiCloud.Application.Activities;
using DynamiCloud.Application.Island;
using DynamiCloud.Application.Modules;
using DynamiCloud.Core.Modules;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.App;

/// <summary>
/// Raíz de composición: registra dependencias, arranca los módulos y muestra la isla.
/// </summary>
public partial class App : System.Windows.Application
{
    private ServiceProvider? _services;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var services = new ServiceCollection();
        services.AddLogging(b => b.AddDebug().SetMinimumLevel(LogLevel.Debug));
        services.AddDynamiCloudCore();

        // Módulos. En v0.0.2 solo existe el módulo de demostración.
        services.AddSingleton<DemoModule>();
        services.AddSingleton<IDynamiCloudModule>(sp => sp.GetRequiredService<DemoModule>());

        services.AddSingleton<IslandViewModel>();
        services.AddSingleton<MainWindow>();

        _services = services.BuildServiceProvider();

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
            _services.Dispose();
        }
        base.OnExit(e);
    }
}
