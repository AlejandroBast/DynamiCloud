using DynamiCloud.Core.Modules;
using DynamiCloud.Modules.Media;
using Microsoft.Extensions.DependencyInjection;

namespace DynamiCloud.Modules;

public static class ServiceCollectionExtensions
{
    /// <summary>Registra los módulos de sistema disponibles.</summary>
    public static IServiceCollection AddDynamiCloudModules(this IServiceCollection services)
    {
        services.AddSingleton<IMediaSessionSource, GsmtcMediaSource>();
        services.AddSingleton<MediaModule>();
        services.AddSingleton<IDynamiCloudModule>(sp => sp.GetRequiredService<MediaModule>());
        return services;
    }
}
