using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

namespace DynamiCloud.Infrastructure.Logging;

/// <summary>
/// Registros locales y rotativos con Serilog. Privacidad: no se registran títulos
/// multimedia ni contenido de notificaciones; solo estados y errores.
/// </summary>
public static class LoggingSetup
{
    public const string FilePrefix = "dynamicloud-";

    public static Serilog.ILogger CreateLogger(AppPaths paths, bool verbose)
    {
        Directory.CreateDirectory(paths.LogsDirectory);
        return new LoggerConfiguration()
            .MinimumLevel.Is(verbose ? LogEventLevel.Debug : LogEventLevel.Information)
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(paths.LogsDirectory, FilePrefix + ".log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                fileSizeLimitBytes: 5 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                shared: false,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    /// <summary>Sustituye los proveedores de registro por Serilog.</summary>
    public static ILoggingBuilder AddDynamiCloudFileLogging(this ILoggingBuilder builder, Serilog.ILogger logger, bool verbose)
    {
        builder.ClearProviders();
        builder.SetMinimumLevel(verbose ? LogLevel.Debug : LogLevel.Information);
        builder.AddSerilog(logger, dispose: true);
        return builder;
    }
}
