namespace DynamiCloud.Infrastructure;

/// <summary>
/// Garantiza una sola instancia por sesión de usuario mediante un mutex con nombre.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private bool _owned;

    private SingleInstance(Mutex mutex, bool owned)
    {
        _mutex = mutex;
        _owned = owned;
    }

    /// <summary>Indica si esta instancia es la primera.</summary>
    public bool IsFirst => _owned;

    /// <param name="name">Nombre lógico; se le añade el prefijo de sesión local.</param>
    public static SingleInstance Acquire(string name = "DynamiCloud.SingleInstance")
    {
        var mutex = new Mutex(initiallyOwned: true, @"Local\" + name, out var createdNew);
        if (!createdNew)
        {
            try
            {
                // Si la instancia anterior terminó sin liberar el mutex, lo heredamos.
                createdNew = mutex.WaitOne(TimeSpan.Zero);
            }
            catch (AbandonedMutexException)
            {
                createdNew = true;
            }
        }
        return new SingleInstance(mutex, createdNew);
    }

    public void Dispose()
    {
        if (_owned)
        {
            _mutex.ReleaseMutex();
            _owned = false;
        }
        _mutex.Dispose();
    }
}
