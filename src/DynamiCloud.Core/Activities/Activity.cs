namespace DynamiCloud.Core.Activities;

/// <summary>Color de acento de una actividad. Nunca sustituye el fondo negro.</summary>
public enum ActivityAccent
{
    White,
    Green,
    Blue,
    Red,
    Orange,
}

/// <summary>
/// Contenido presentable de una actividad, independiente de la interfaz.
/// </summary>
/// <param name="Title">Texto principal.</param>
/// <param name="Subtitle">Texto secundario opcional (artista, detalle).</param>
/// <param name="Glyph">Carácter de icono (Segoe Fluent Icons) opcional.</param>
/// <param name="Accent">Color de acento del icono.</param>
/// <param name="Progress">Progreso 0..1; <c>null</c> si no hay valor fiable.</param>
/// <param name="Trailing">Texto corto al final (tiempo, porcentaje).</param>
public sealed record ActivityContent(
    string Title,
    string? Subtitle = null,
    string? Glyph = null,
    ActivityAccent Accent = ActivityAccent.White,
    double? Progress = null,
    string? Trailing = null);

/// <summary>
/// Actividad publicada por un módulo. Una actividad con la misma <see cref="Key"/>
/// sustituye a la anterior, lo que agrupa eventos repetitivos (p. ej. volumen).
/// </summary>
/// <param name="Key">Identificador estable de la actividad.</param>
/// <param name="ModuleId">Módulo que la publica.</param>
/// <param name="Priority">Prioridad; ver <see cref="EventPriorities"/>.</param>
/// <param name="IsPersistent">Persistente (permanece) o transitoria (evento breve).</param>
/// <param name="Duration">Tiempo visible; obligatorio en las transitorias.</param>
/// <param name="Content">Contenido a mostrar.</param>
public sealed record Activity(
    string Key,
    string ModuleId,
    int Priority,
    bool IsPersistent,
    TimeSpan? Duration,
    ActivityContent Content);

/// <summary>Actividad registrada, con su momento de publicación y expiración.</summary>
public sealed record ActiveActivity(Activity Activity, DateTimeOffset PostedAt, DateTimeOffset? ExpiresAt)
{
    public string Key => Activity.Key;
    public int Priority => Activity.Priority;
    public bool IsPersistent => Activity.IsPersistent;
    public ActivityContent Content => Activity.Content;
}
