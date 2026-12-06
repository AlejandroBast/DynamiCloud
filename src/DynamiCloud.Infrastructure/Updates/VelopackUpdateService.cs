using DynamiCloud.Core.Updates;
using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Sources;

namespace DynamiCloud.Infrastructure.Updates;

/// <summary>
/// Actualizaciones mediante Velopack. Origen por defecto: GitHub Releases del repositorio oficial.
/// Para pruebas locales, DYNAMICLOUD_UPDATE_SOURCE puede apuntar a una carpeta con paquetes de vpk.
/// </summary>
public sealed class VelopackUpdateService : IUpdateService
{
    public const string RepositoryUrl = "https://github.com/AlejandroBast/DynamiCloud";

    private readonly ILogger<VelopackUpdateService> _logger;
    private readonly UpdateManager _manager;
    private UpdateInfo? _pending;
    private bool _downloaded;

    public VelopackUpdateService(ILogger<VelopackUpdateService> logger)
    {
        _logger = logger;
        _manager = new UpdateManager(CreateSource());
    }

    public bool IsSupported => _manager.IsInstalled;

    public string CurrentVersion =>
        _manager.CurrentVersion?.ToString()
        // Sin instalar (desarrollo): la versión del ejecutable, no la de esta biblioteca.
        ?? (System.Reflection.Assembly.GetEntryAssembly() ?? typeof(VelopackUpdateService).Assembly).GetName().Version?.ToString(3)
        ?? "0.0.0";

    public async Task<UpdateCheckResult> CheckAsync(CancellationToken ct)
    {
        if (!IsSupported)
            return new UpdateCheckResult(UpdateCheckStatus.NotSupported);

        try
        {
            ct.ThrowIfCancellationRequested();
            var info = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);

            // Nunca degradar automáticamente (SPECIFICATION.md §10).
            if (info is null || info.IsDowngrade)
            {
                _pending = null;
                return new UpdateCheckResult(UpdateCheckStatus.UpToDate);
            }

            _pending = info;
            _downloaded = false;
            var version = info.TargetFullRelease.Version.ToString();
            _logger.LogInformation("Actualización disponible: {Version}", version);
            return new UpdateCheckResult(UpdateCheckStatus.Available, version);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo comprobar si hay actualizaciones");
            return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: ex.GetType().Name);
        }
    }

    public async Task DownloadAsync(IProgress<int>? progress, CancellationToken ct)
    {
        var pending = _pending ?? throw new InvalidOperationException("No hay ninguna actualización pendiente.");

        // Velopack descarga desde el origen configurado y verifica la suma SHA-256 del paquete.
        await _manager.DownloadUpdatesAsync(pending, p => progress?.Report(p), ct).ConfigureAwait(false);
        _downloaded = true;
        _logger.LogInformation("Actualización {Version} descargada y verificada", pending.TargetFullRelease.Version);
    }

    public void ApplyAndRestart()
    {
        if (_pending is null || !_downloaded)
            throw new InvalidOperationException("La actualización no está descargada.");

        _logger.LogInformation("Aplicando actualización {Version}", _pending.TargetFullRelease.Version);
        // El proceso auxiliar de Velopack sustituye los binarios cuando esta instancia termina.
        _manager.ApplyUpdatesAndRestart(_pending.TargetFullRelease);
    }

    private static IUpdateSource CreateSource()
    {
        var local = Environment.GetEnvironmentVariable("DYNAMICLOUD_UPDATE_SOURCE");
        if (!string.IsNullOrWhiteSpace(local) && Directory.Exists(local))
            return new SimpleFileSource(new DirectoryInfo(local));

        return new GithubSource(RepositoryUrl, accessToken: null, prerelease: false);
    }
}
