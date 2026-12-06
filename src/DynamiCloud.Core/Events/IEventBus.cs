namespace DynamiCloud.Core.Events;

/// <summary>
/// Bus de eventos interno y tipado. Los manejadores se invocan de forma síncrona
/// en el hilo que publica; los consumidores de UI deben pasar al hilo de interfaz.
/// </summary>
public interface IEventBus
{
    void Publish<TEvent>(TEvent message) where TEvent : class;

    /// <returns>Suscripción; al liberarla se deja de recibir el evento.</returns>
    IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : class;
}
