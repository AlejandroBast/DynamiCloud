using DynamiCloud.Core.Settings;
using DynamiCloud.Modules.Media;

namespace DynamiCloud.App.ViewModels;

/// <summary>Elemento del menú de la isla para elegir o fijar la sesión multimedia.</summary>
/// <param name="SessionId">Al pulsarlo, mostrar esta sesión (selección manual).</param>
/// <param name="FixApp">Al pulsarlo, fijar esta aplicación (o dejar de fijarla si ya lo está).</param>
public sealed record MediaMenuEntry(string Header, bool IsChecked, string? SessionId = null, string? FixApp = null);

/// <summary>Contenido del menú multimedia, separado de WPF para poder probarlo.</summary>
public static class MediaMenu
{
    private const int MaxTitleLength = 40;

    /// <summary>
    /// Con varias sesiones, una entrada por sesión (marcada la que se ve). Con alguna sesión,
    /// "Fijar &lt;aplicación&gt;" para la que se ve.
    /// </summary>
    public static IReadOnlyList<MediaMenuEntry> Build(IReadOnlyList<MediaSessionChoice> sessions, MediaSettings preferences)
    {
        var entries = new List<MediaMenuEntry>();
        if (sessions.Count > 1)
        {
            foreach (var s in sessions)
                entries.Add(new MediaMenuEntry(Header(s), s.IsShown, SessionId: s.Id));
        }

        if (sessions.FirstOrDefault(s => s.IsShown) is { } shown)
            entries.Add(new MediaMenuEntry($"Fijar {Escape(shown.AppName)}", preferences.IsPreferred(shown.SourceApp),
                FixApp: shown.SourceApp));
        return entries;
    }

    private static string Header(MediaSessionChoice s)
    {
        var header = s.Title is null ? s.AppName : $"{s.AppName} · {Shorten(s.Title)}";
        return (s.IsPlaying ? "▶ " : "") + Escape(header);
    }

    private static string Shorten(string title) =>
        title.Length <= MaxTitleLength ? title : title[..(MaxTitleLength - 1)].TrimEnd() + "…";

    // En los menús de WPF "_" marca la tecla de acceso: se duplica para mostrarlo tal cual.
    private static string Escape(string text) => text.Replace("_", "__", StringComparison.Ordinal);
}
