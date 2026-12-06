namespace DynamiCloud.Core.Updates;

public enum UpdateCheckStatus
{
    /// <summary>La aplicación no está instalada (p. ej. compilación de desarrollo).</summary>
    NotSupported,
    UpToDate,
    Available,
    Failed,
}

/// <param name="Status">Resultado de la comprobación.</param>
/// <param name="Version">Versión disponible, si la hay.</param>
/// <param name="Error">Descripción breve del fallo, sin datos personales.</param>
public sealed record UpdateCheckResult(UpdateCheckStatus Status, string? Version = null, string? Error = null);

/// <summary>
/// Acceso al mecanismo instalado de actualización (SPECIFICATION.md §10).
/// El módulo nunca sobrescribe binarios activos: delega en el instalador.
/// </summary>
public interface IUpdateService
{
    /// <summary>Indica si la aplicación se ejecuta desde una instalación capaz de actualizarse.</summary>
    bool IsSupported { get; }

    string CurrentVersion { get; }

    Task<UpdateCheckResult> CheckAsync(CancellationToken ct);

    /// <summary>Descarga y verifica la actualización encontrada en la última comprobación.</summary>
    /// <param name="progress">Porcentaje 0..100.</param>
    Task DownloadAsync(IProgress<int>? progress, CancellationToken ct);

    /// <summary>Cierra la aplicación, aplica la actualización descargada y la vuelve a abrir.</summary>
    void ApplyAndRestart();
}
