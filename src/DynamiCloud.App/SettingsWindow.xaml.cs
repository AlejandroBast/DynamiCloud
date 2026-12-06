using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DynamiCloud.App.ViewModels;

namespace DynamiCloud.App;

/// <summary>
/// Panel de configuración. Ventana normal (con foco y en la barra de tareas), a diferencia de la isla.
/// La lógica vive en <see cref="SettingsViewModel"/>; aquí solo se capturan las combinaciones de teclas.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Closed += (_, _) =>
        {
            viewModel.SetCapturing(false);
            viewModel.Dispose();
        };
    }

    /// <summary>Abre la sección indicada por su cabecera (p. ej. "Atajos").</summary>
    public void ShowSection(string header)
    {
        foreach (TabItem tab in Sections.Items)
        {
            if (Equals(tab.Header, header))
                tab.IsSelected = true;
        }
    }

    // ---------------------------------------------------------------- Captura de atajos

    // Mientras un campo de atajo tiene el foco, los atajos globales se pausan: si no,
    // Windows se quedaría la combinación y nunca llegaría a esta ventana.
    private void ShortcutBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        _viewModel.SetCapturing(true);

    private void ShortcutBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        _viewModel.SetCapturing(false);

    private void ShortcutBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ShortcutBinding row })
            return;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;

        // Tab y Mayús+Tab siguen moviendo el foco.
        if (key == Key.Tab && (modifiers & ~ModifierKeys.Shift) == 0)
            return;
        e.Handled = true;

        switch (ShortcutCapture.Describe(key, modifiers))
        {
            case ShortcutCapture.Result.Waiting:
                return; // solo modificadores: esperar a la tecla
            case ShortcutCapture.Result.Clear:
                row.Assign("");
                return;
            case ShortcutCapture.Result.Unsupported:
                row.Error = "Esa tecla no se puede usar: elige una letra, un número, F1–F24 o Espacio.";
                return;
            case ShortcutCapture.Result.Combination combination:
                row.Assign(combination.Text);
                return;
        }
    }
}

/// <summary>Traduce una pulsación de WPF al texto de <see cref="Core.Input.Hotkey"/>.</summary>
public static class ShortcutCapture
{
    public abstract record Result
    {
        public sealed record Waiting : Result;
        public sealed record Clear : Result;
        public sealed record Unsupported : Result;
        public sealed record Combination(string Text) : Result;
    }

    public static Result Describe(Key key, ModifierKeys modifiers)
    {
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return new Result.Waiting();

        if (modifiers == ModifierKeys.None && key is Key.Back or Key.Delete)
            return new Result.Clear();

        var name = KeyName(key);
        if (name is null)
            return new Result.Unsupported();

        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(name);
        // Sin modificadores también se devuelve: la validación explica por qué no vale.
        return new Result.Combination(string.Join("+", parts));
    }

    private static string? KeyName(Key key) => key switch
    {
        >= Key.A and <= Key.Z => key.ToString(),
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        >= Key.F1 and <= Key.F24 => key.ToString(),
        Key.Space => "Space",
        _ => null,
    };
}
