using System.Diagnostics;
using System.Runtime.Versioning;

namespace DynamiCloud.Infrastructure;

/// <summary>
/// Petición entre procesos para cerrar la instancia abierta. La usa el desinstalador:
/// Velopack no cierra la app, y con sus archivos en uso no podría borrar la carpeta.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ExitSignal : IDisposable
{
    public const string DefaultName = "DynamiCloud.Exit";

    private readonly EventWaitHandle _event;
    private readonly RegisteredWaitHandle _registration;

    private ExitSignal(EventWaitHandle handle, Action onExitRequested)
    {
        _event = handle;
        _registration = ThreadPool.RegisterWaitForSingleObject(
            handle, (_, _) => onExitRequested(), null, Timeout.Infinite, executeOnlyOnce: true);
    }

    /// <summary>La instancia principal escucha; <paramref name="onExitRequested"/> se llama desde otro hilo.</summary>
    public static ExitSignal Listen(Action onExitRequested, string name = DefaultName) =>
        new(new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + name), onExitRequested);

    /// <summary>Pide el cierre. Devuelve false si no hay ninguna instancia escuchando.</summary>
    public static bool Request(string name = DefaultName)
    {
        if (!EventWaitHandle.TryOpenExisting(@"Local\" + name, out var handle))
            return false;
        using (handle)
            handle.Set();
        return true;
    }

    /// <summary>Pide el cierre y espera a que terminen los demás procesos con el mismo nombre.</summary>
    public static bool RequestAndWait(TimeSpan timeout, string name = DefaultName)
    {
        if (!Request(name))
            return true;
        var self = Environment.ProcessId;
        var deadline = Stopwatch.StartNew();
        var others = Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName).Where(p => p.Id != self);
        foreach (var process in others)
        {
            using (process)
            {
                var left = timeout - deadline.Elapsed;
                if (left <= TimeSpan.Zero || !process.WaitForExit(left))
                    return false;
            }
        }
        return true;
    }

    public void Dispose()
    {
        _registration.Unregister(null);
        _event.Dispose();
    }
}
