namespace DynamiCloud.Infrastructure;

/// <summary>
/// Rutas de datos persistentes. Se separan de la carpeta del instalador
/// (%LOCALAPPDATA%\DynamiCloud, gestionada por Velopack y borrada al desinstalar)
/// para poder conservar preferencias y registros (SPECIFICATION.md §9).
/// </summary>
public sealed class AppPaths
{
    public AppPaths(string? dataRoot = null)
    {
        DataRoot = dataRoot
            ?? Environment.GetEnvironmentVariable("DYNAMICLOUD_DATA")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DynamiCloudData");
    }

    /// <summary>Raíz de datos: %LOCALAPPDATA%\DynamiCloudData (o DYNAMICLOUD_DATA).</summary>
    public string DataRoot { get; }

    public string LogsDirectory => Path.Combine(DataRoot, "logs");

    public string SettingsFile => Path.Combine(DataRoot, "settings.json");
}
