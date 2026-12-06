using DynamiCloud.Application.Activities;
using DynamiCloud.Application.Events;
using DynamiCloud.Application.Island;
using DynamiCloud.Application.Modules;
using DynamiCloud.Core.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DynamiCloud.Application;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registra el núcleo: bus de eventos, actividades, estado de la isla y módulos.
    /// <see cref="ActivityManager"/> y <see cref="StateManager"/> deben resolverse al arrancar
    /// para que se suscriban al bus antes de que los módulos publiquen.
    /// </summary>
    public static IServiceCollection AddDynamiCloudCore(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IEventBus, EventBus>();
        services.AddSingleton<ActivityManager>();
        services.AddSingleton<StateManager>();
        services.AddSingleton<ModuleManager>();
        services.AddSingleton<Updates.UpdateCoordinator>();
        services.AddSingleton<Updates.AutoUpdateScheduler>();
        return services;
    }
}
