using System.Runtime.InteropServices;
using System.Windows.Interop;
using DynamiCloud.Core.Input;

namespace DynamiCloud.App.Interop;

/// <summary>
/// Atajos de teclado globales (RF-15) con RegisterHotKey sobre la ventana de la isla.
/// Windows los entrega como WM_HOTKEY aunque la isla no tenga el foco (nunca lo tiene).
/// Si otra aplicación ya usa una combinación, el registro falla y se informa; no se reintenta.
/// Usar desde el hilo de interfaz.
/// </summary>
internal sealed partial class GlobalHotkeys : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_NOREPEAT = 0x4000; // mantener pulsado no repite la acción

    private readonly nint _hwnd;
    private readonly HwndSource _source;
    private readonly Dictionary<int, Action> _actions = [];
    private int _nextId = 1;

    public GlobalHotkeys(nint hwnd)
    {
        _hwnd = hwnd;
        _source = HwndSource.FromHwnd(hwnd) ?? throw new InvalidOperationException("Ventana sin HwndSource");
        _source.AddHook(WndProc);
    }

    /// <summary>
    /// Sustituye todos los atajos. Devuelve los que no se pudieron registrar
    /// (en uso por otra aplicación o reservados por Windows).
    /// </summary>
    public IReadOnlyList<Hotkey> Register(IEnumerable<(Hotkey Hotkey, Action Action)> bindings)
    {
        UnregisterAll();
        var failed = new List<Hotkey>();
        foreach (var (hotkey, action) in bindings)
        {
            var id = _nextId++;
            if (RegisterHotKey(_hwnd, id, (uint)hotkey.Modifiers | MOD_NOREPEAT, (uint)hotkey.VirtualKey))
                _actions[id] = action;
            else
                failed.Add(hotkey);
        }
        return failed;
    }

    public void UnregisterAll()
    {
        foreach (var id in _actions.Keys)
            UnregisterHotKey(_hwnd, id);
        _actions.Clear();
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && _actions.TryGetValue((int)wParam, out var action))
        {
            handled = true;
            action();
        }
        return 0;
    }

    public void Dispose()
    {
        UnregisterAll();
        _source.RemoveHook(WndProc);
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint virtualKey);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(nint hwnd, int id);
}
