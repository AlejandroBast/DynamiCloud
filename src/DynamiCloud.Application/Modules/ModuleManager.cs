using DynamiCloud.Core.Modules;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Application.Modules;

/// <summary>
/// Controla el ciclo de vida de los módulos. El fallo de un módulo se registra,
/// lo marca como <see cref="ModuleState.Faulted"/> y no afecta a los demás ni a la UI.
/// </summary>
public sealed class ModuleManager(IEnumerable<IDynamiCloudModule> modules, ILogger<ModuleManager> logger)
{
    private readonly IReadOnlyList<IDynamiCloudModule> _modules = modules.ToList();
    private readonly Dictionary<string, ModuleState> _states = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    public IReadOnlyList<IDynamiCloudModule> Modules => _modules;

    public ModuleState GetState(string moduleId)
    {
        lock (_gate)
            return _states.GetValueOrDefault(moduleId, ModuleState.Created);
    }

    /// <param name="isEnabled">Preferencias del usuario (RF-14): los módulos desactivados no se inician.</param>
    public async Task StartAllAsync(CancellationToken ct, Func<string, bool>? isEnabled = null)
    {
        foreach (var module in _modules)
        {
            if (isEnabled is not null && !isEnabled(module.Id))
            {
                SetState(module.Id, ModuleState.Disabled);
                logger.LogInformation("Módulo {Module} desactivado en la configuración", module.Id);
                continue;
            }
            await StartAsync(module, ct).ConfigureAwait(false);
        }
    }

    public async Task StopAllAsync(CancellationToken ct)
    {
        // Orden inverso al de arranque.
        for (var i = _modules.Count - 1; i >= 0; i--)
        {
            var module = _modules[i];
            if (GetState(module.Id) != ModuleState.Running)
                continue;
            await RunAsync(module, m => m.StopAsync(ct), ModuleState.Stopped, "detener").ConfigureAwait(false);
        }
    }

    private async Task StartAsync(IDynamiCloudModule module, CancellationToken ct)
    {
        if (await RunAsync(module, m => m.InitializeAsync(ct), ModuleState.Initialized, "inicializar").ConfigureAwait(false))
            await RunAsync(module, m => m.StartAsync(ct), ModuleState.Running, "iniciar").ConfigureAwait(false);
    }

    private async Task<bool> RunAsync(IDynamiCloudModule module, Func<IDynamiCloudModule, Task> step, ModuleState success, string action)
    {
        try
        {
            await step(module).ConfigureAwait(false);
            SetState(module.Id, success);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo {Action} el módulo {Module}", action, module.Id);
            SetState(module.Id, ModuleState.Faulted);
            return false;
        }
    }

    private void SetState(string id, ModuleState state)
    {
        lock (_gate)
            _states[id] = state;
    }
}
