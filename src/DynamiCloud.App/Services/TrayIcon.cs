using System.Windows;
using Forms = System.Windows.Forms;

namespace DynamiCloud.App.Services;

/// <summary>
/// Icono en la bandeja del sistema (RF-16). Clic izquierdo: activar la isla.
/// Clic derecho: el mismo menú oscuro de la isla, en la posición del cursor.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly System.Drawing.Icon _image;

    public TrayIcon(Action activate, Action showMenu)
    {
        var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/dynamicloud.ico"))
            ?? throw new InvalidOperationException("Falta el recurso dynamicloud.ico");
        using (resource.Stream)
            _image = new System.Drawing.Icon(resource.Stream, Forms.SystemInformation.SmallIconSize);

        _icon = new Forms.NotifyIcon
        {
            Icon = _image,
            Text = "DynamiCloud",
            Visible = true,
        };
        _icon.MouseUp += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                activate();
            else if (e.Button == Forms.MouseButtons.Right)
                showMenu();
        };
    }

    public void Dispose()
    {
        // Ocultar antes de liberar evita el icono "fantasma" hasta pasar el ratón por encima.
        _icon.Visible = false;
        _icon.Dispose();
        _image.Dispose();
    }
}
