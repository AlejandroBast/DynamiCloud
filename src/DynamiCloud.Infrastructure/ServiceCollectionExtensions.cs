using DynamiCloud.Core.Updates;
using DynamiCloud.Infrastructure.Updates;
using Microsoft.Extensions.DependencyInjection;

namespace DynamiCloud.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDynamiCloudInfrastructure(this IServiceCollection services, AppPaths paths)
    {
        services.AddSingleton(paths);
        services.AddSingleton<IUpdateService, VelopackUpdateService>();
        return services;
    }
}
