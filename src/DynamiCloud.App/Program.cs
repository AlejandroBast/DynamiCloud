using DynamiCloud.Infrastructure;
using Velopack;

namespace DynamiCloud.App;

/// <summary>
/// Punto de entrada. Velopack debe ejecutarse antes que cualquier otra cosa: atiende
/// los ganchos de instalación, actualización y desinstalación y termina el proceso si procede.
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        VelopackApp.Build()
            .SetArgs(args)
            .Run();

        using var instance = SingleInstance.Acquire();
        if (!instance.IsFirst)
            return 0; // Ya hay una isla abierta en esta sesión.

        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }
}
