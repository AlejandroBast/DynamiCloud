using DynamiCloud.Core.Modules;
using DynamiCloud.Modules.Battery;
using DynamiCloud.Modules.Media;
using DynamiCloud.Modules.Timer;
using DynamiCloud.Modules.Volume;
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

        services.AddSingleton<IAudioEndpointSource, CoreAudioEndpointSource>();
        services.AddSingleton<VolumeModule>();
        services.AddSingleton<IDynamiCloudModule>(sp => sp.GetRequiredService<VolumeModule>());

        services.AddSingleton<IPowerSource, WindowsPowerSource>();
        services.AddSingleton<BatteryModule>();
        services.AddSingleton<IDynamiCloudModule>(sp => sp.GetRequiredService<BatteryModule>());

        services.AddSingleton<TimerModule>();
        services.AddSingleton<IDynamiCloudModule>(sp => sp.GetRequiredService<TimerModule>());
        services.AddSingleton<ClockModule>();
        services.AddSingleton<IDynamiCloudModule>(sp => sp.GetRequiredService<ClockModule>());
        return services;
    }
}
