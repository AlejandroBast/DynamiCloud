using System.Runtime.Versioning;
using Microsoft.Win32;

namespace DynamiCloud.Infrastructure.Startup;

/// <summary>
/// Inicio automático con Windows (RF-11) mediante HKCU\...\Run: no requiere permisos de
/// administrador y Windows lo muestra en "Aplicaciones de arranque". Desactivado por defecto;
/// solo se activa por decisión del usuario.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class AutoStart
{
    public const string DefaultRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "DynamiCloud";

    private readonly string _runKey;
    private readonly string _command;

    /// <param name="runKey">Subclave de HKCU (otra distinta solo en pruebas).</param>
    /// <param name="executablePath">Ejecutable que se lanzará (por defecto, el del instalador).</param>
    public AutoStart(string runKey = DefaultRunKey, string? executablePath = null)
    {
        _runKey = runKey;
        _command = $"\"{executablePath ?? ResolveExecutable(Environment.ProcessPath!)}\"";
    }

    /// <summary>Línea de comandos que se registra.</summary>
    public string Command => _command;

    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(_runKey);
            return key?.GetValue(ValueName) is string value && value.Length > 0;
        }
    }

    /// <summary>Activa o desactiva el inicio. Al activar, actualiza la ruta si ha cambiado.</summary>
    public void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            using var key = Registry.CurrentUser.CreateSubKey(_runKey, writable: true);
            if (key.GetValue(ValueName) as string != _command)
                key.SetValue(ValueName, _command, RegistryValueKind.String);
        }
        else
        {
            Remove(_runKey);
        }
    }

    /// <summary>Elimina el registro (desinstalación). No falla si no existe.</summary>
    public static void Remove(string runKey = DefaultRunKey)
    {
        using var key = Registry.CurrentUser.OpenSubKey(runKey, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>
    /// Con Velopack el ejecutable real vive en <c>...\DynamiCloud\current\</c> y se sustituye en cada
    /// actualización; el lanzador estable está en la carpeta superior. Se prefiere ese si existe.
    /// </summary>
    public static string ResolveExecutable(string processPath)
    {
        var directory = Path.GetDirectoryName(processPath);
        if (directory is not null && string.Equals(Path.GetFileName(directory), "current", StringComparison.OrdinalIgnoreCase))
        {
            var launcher = Path.Combine(Path.GetDirectoryName(directory)!, Path.GetFileName(processPath));
            if (File.Exists(launcher))
                return launcher;
        }
        return processPath;
    }
}
