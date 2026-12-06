namespace DynamiCloud.Core.Modules;

/// <summary>
/// Contrato de un módulo (SPECIFICATION.md §6). Los módulos publican actividades
/// en el bus de eventos y deben poder detenerse de forma individual.
/// </summary>
public interface IDynamiCloudModule
{
    string Id { get; }
    string Name { get; }
    Task InitializeAsync(CancellationToken ct);
    Task StartAsync(CancellationToken ct);
    Task StopAsync(CancellationToken ct);
}

public enum ModuleState
{
    Created,
    Initialized,
    Running,
    Stopped,
    Faulted,
    /// <summary>Desactivado por el usuario; no se inicia.</summary>
    Disabled,
}
