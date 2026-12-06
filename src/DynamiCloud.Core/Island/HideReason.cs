namespace DynamiCloud.Core.Island;

/// <summary>
/// Motivos por los que la isla se oculta. Se combinan: la isla vuelve a verse
/// solo cuando no queda ninguno (p. ej. "Ocultar 3 s" no la muestra durante un juego).
/// Las alertas (prioridad ≥ 90) se muestran igualmente.
/// </summary>
[Flags]
public enum HideReason
{
    None = 0,
    /// <summary>El usuario la ocultó desde el menú.</summary>
    User = 1,
    /// <summary>Hay una aplicación a pantalla completa en su monitor (RF-13).</summary>
    Fullscreen = 2,
}
