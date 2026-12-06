using DynamiCloud.App.Interop;

namespace DynamiCloud.App.Services;

/// <summary>Confirmaciones al usuario; separado del ViewModel para poder sustituirlo.</summary>
public interface IDialogService
{
    bool Confirm(string title, string message);
}

/// <summary>
/// Cuadro de confirmación nativo. La isla no se activa nunca (WS_EX_NOACTIVATE), así que un
/// MessageBox normal aparecía sin foco, detrás de otras ventanas e invisible para UI Automation.
/// Se pide primer plano y "siempre encima", y "No" es el botón por defecto: Intro o Esc
/// nunca confirman una acción que cierra la aplicación.
/// </summary>
public sealed class DialogService : IDialogService
{
    public bool Confirm(string title, string message) =>
        NativeMethods.MessageBox(0, message, title,
            NativeMethods.MB_YESNO | NativeMethods.MB_ICONQUESTION | NativeMethods.MB_DEFBUTTON2
            | NativeMethods.MB_SETFOREGROUND | NativeMethods.MB_TOPMOST) == NativeMethods.IDYES;
}
