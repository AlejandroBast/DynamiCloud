using System.Text;
using System.Text.Json;
using DynamiCloud.Core.Settings;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Infrastructure.Configuration;

/// <summary>
/// Preferencias en <c>settings.json</c> (SPECIFICATION.md §11).
/// <list type="bullet">
/// <item>Guardado atómico: se escribe un temporal, se vuelca a disco y se reemplaza el original,
/// así un corte a mitad de escritura no deja un archivo a medias.</item>
/// <item>Un archivo ilegible se aparta como <c>settings.invalid-*.json</c> y se usan los valores por defecto.</item>
/// <item>Los valores fuera de rango se corrigen y se reescriben.</item>
/// </list>
/// </summary>
public sealed class JsonSettingsStore : ISettingsStore
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        // Archivo local que el usuario puede editar a mano: "Ctrl+Alt+I" y no "Ctrl+Alt+I".
        // No se incrusta en HTML, así que no hace falta escapar +, <, > ni acentos.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _path;
    private readonly ILogger<JsonSettingsStore> _logger;
    private readonly Lock _gate = new();
    private AppSettings _current;

    public JsonSettingsStore(AppPaths paths, ILogger<JsonSettingsStore> logger)
    {
        _path = paths.SettingsFile;
        _logger = logger;
        _current = Load();
    }

    public AppSettings Current
    {
        get { lock (_gate) return _current; }
    }

    public event EventHandler<AppSettings>? Changed;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        AppSettings updated;
        lock (_gate)
        {
            updated = change(_current).Normalize();
            if (updated == _current)
                return;
            _current = updated;
            TrySave(updated);
        }
        Changed?.Invoke(this, updated);
    }

    private AppSettings Load()
    {
        if (!File.Exists(_path))
        {
            _logger.LogInformation("Sin configuración previa: se crean los valores por defecto");
            TrySave(AppSettings.Default);
            return AppSettings.Default;
        }

        AppSettings? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), JsonOptions);
            if (parsed is null)
                throw new JsonException("El documento está vacío o es null");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Configuración ilegible; se restauran los valores por defecto");
            SetAsideInvalidFile();
            TrySave(AppSettings.Default);
            return AppSettings.Default;
        }

        if (parsed.SchemaVersion > AppSettings.CurrentSchemaVersion)
        {
            // Archivo de una versión más nueva: se lee lo que se entiende y no se sobrescribe al cargar.
            _logger.LogWarning("Configuración con esquema {Version} más nuevo que {Current}", parsed.SchemaVersion,
                AppSettings.CurrentSchemaVersion);
            return parsed.Normalize();
        }

        var normalized = parsed.Normalize();
        if (normalized != parsed)
        {
            _logger.LogWarning("Configuración con valores no válidos; se han corregido");
            TrySave(normalized);
        }
        return normalized;
    }

    private void SetAsideInvalidFile()
    {
        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var target = Path.Combine(Path.GetDirectoryName(_path)!, $"settings.invalid-{stamp}.json");
            File.Move(_path, target, overwrite: true);
            _logger.LogInformation("Configuración anterior conservada en {File}", Path.GetFileName(target));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "No se pudo apartar la configuración no válida");
        }
    }

    private void TrySave(AppSettings settings)
    {
        try
        {
            Save(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sin disco no se pierde la sesión: las preferencias siguen en memoria.
            _logger.LogError(ex, "No se pudo guardar la configuración");
        }
    }

    private void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temp = _path + ".tmp";
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(settings, JsonOptions));
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temp, _path, overwrite: true);
    }
}
