using System.Runtime.InteropServices;
using System.Text;
using DynamiCloud.Core.Island;

namespace DynamiCloud.App.Interop;

/// <summary>
/// Detecta si hay una aplicación a pantalla completa en el monitor de la isla (RF-13).
/// Sin sondeo: reevalúa cuando cambia la ventana en primer plano o su tamaño
/// (SetWinEventHook) y cuando cambia la configuración de pantallas.
/// Cuenta como pantalla completa una ventana que cubre su monitor entero y también
/// los modos que Windows marca como tales (juegos Direct3D exclusivos, presentaciones).
/// Debe crearse en el hilo de interfaz: los avisos llegan por su cola de mensajes.
/// </summary>
internal sealed partial class FullscreenWatcher : IDisposable
{
    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const int OBJID_WINDOW = 0;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
    private const int QUNS_PRESENTATION_MODE = 4;

    private readonly nint _islandWindow;
    private readonly int _ownProcessId = Environment.ProcessId;
    private readonly WinEventProc _callback; // referencia viva mientras dure el gancho
    private readonly nint _foregroundHook;
    private readonly nint _locationHook;

    public FullscreenWatcher(nint islandWindow)
    {
        _islandWindow = islandWindow;
        _callback = OnWinEvent;
        _foregroundHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, _callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        _locationHook = SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, 0, _callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        IsFullscreen = Evaluate();
    }

    public bool IsFullscreen { get; private set; }

    /// <summary>Si Windows aceptó los dos ganchos de eventos.</summary>
    public bool HooksActive => _foregroundHook != 0 && _locationHook != 0;

    /// <summary>Cambio de estado (en el hilo de interfaz).</summary>
    public event Action<bool>? Changed;

    /// <summary>Reevalúa a demanda (p. ej. tras mover la isla de monitor).</summary>
    public void Refresh()
    {
        var now = Evaluate();
        if (now == IsFullscreen)
            return;
        IsFullscreen = now;
        Changed?.Invoke(now);
    }

    private void OnWinEvent(nint hook, uint eventType, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        // Los cambios de posición llegan de cualquier objeto (incluido el cursor): solo
        // interesa la ventana en primer plano.
        if (eventType == EVENT_OBJECT_LOCATIONCHANGE && (idObject != OBJID_WINDOW || hwnd != GetForegroundWindow()))
            return;
        Refresh();
    }

    private bool Evaluate()
    {
        if (SHQueryUserNotificationState(out var state) == 0
            && state is QUNS_RUNNING_D3D_FULL_SCREEN or QUNS_PRESENTATION_MODE)
            return true;

        var foreground = GetForegroundWindow();
        if (foreground == 0 || foreground == _islandWindow)
            return false;
        GetWindowThreadProcessId(foreground, out var pid);
        if (pid == _ownProcessId)
            return false; // nuestros diálogos y menús

        // Solo importa el monitor donde está la isla.
        var monitor = MonitorFromWindow(foreground, MONITOR_DEFAULTTONEAREST);
        if (monitor != MonitorFromWindow(_islandWindow, MONITOR_DEFAULTTONEAREST))
            return false;

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfoW(monitor, ref info) || !GetWindowRect(foreground, out var rect))
            return false;

        return FullscreenRule.IsFullscreen(rect.ToPixelRect(), info.rcMonitor.ToPixelRect(), ClassName(foreground));
    }

    private static string ClassName(nint hwnd)
    {
        var buffer = new StringBuilder(256);
        return GetClassNameW(hwnd, buffer, buffer.Capacity) > 0 ? buffer.ToString() : "";
    }

    public void Dispose()
    {
        if (_foregroundHook != 0)
            UnhookWinEvent(_foregroundHook);
        if (_locationHook != 0)
            UnhookWinEvent(_locationHook);
    }

    // ---------------------------------------------------------------- Win32

    private delegate void WinEventProc(nint hook, uint eventType, nint hwnd, int idObject, int idChild, uint thread, uint time);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
        public readonly PixelRect ToPixelRect() => new(Left, Top, Right, Bottom);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    // Con delegado: DllImport (LibraryImport no admite delegados).
    [DllImport("user32.dll")]
    private static extern nint SetWinEventHook(uint eventMin, uint eventMax, nint hmod, WinEventProc callback,
        uint idProcess, uint idThread, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWinEvent(nint hook);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint hwnd, out int processId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint hwnd, out RECT rect);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint hwnd, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfoW(nint monitor, ref MONITORINFO info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(nint hwnd, StringBuilder className, int maxCount);

    [LibraryImport("shell32.dll")]
    private static partial int SHQueryUserNotificationState(out int state);
}
