using DynamiCloud.Infrastructure;
using DynamiCloud.Infrastructure.Startup;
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
            // Una actualización descargada solo se instala con "Instalar y reiniciar" confirmado:
            // por defecto Velopack la aplicaría en el siguiente arranque (SPECIFICATION.md §10).
            .SetAutoApplyOnStartup(false)
            // Al desinstalar: quitar el inicio con Windows y cerrar la isla abierta para que
            // Velopack pueda borrar la carpeta (SPECIFICATION.md §9).
            .OnBeforeUninstallFastCallback(_ => OnUninstall())
            .Run();

        using var instance = SingleInstance.Acquire();
        if (!instance.IsFirst)
            return 0; // Ya hay una isla abierta en esta sesión.

        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }

    private static void OnUninstall()
    {
        // Los ganchos de Velopack tienen poco tiempo y no deben fallar la desinstalación.
        try
        {
            AutoStart.Remove();
        }
        catch
        {
        }
        try
        {
            ExitSignal.RequestAndWait(TimeSpan.FromSeconds(5));
        }
        catch
        {
        }
    }
}
