using DynamiCloud.Core.Settings;
using DynamiCloud.Core.Updates;
using DynamiCloud.Infrastructure.Configuration;
using DynamiCloud.Infrastructure.Updates;
using Microsoft.Extensions.DependencyInjection;

namespace DynamiCloud.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDynamiCloudInfrastructure(this IServiceCollection services, AppPaths paths)
    {
        services.AddSingleton(paths);
        services.AddSingleton<ISettingsStore, JsonSettingsStore>();
        services.AddSingleton<IUpdateService, VelopackUpdateService>();
        return services;
    }
}
