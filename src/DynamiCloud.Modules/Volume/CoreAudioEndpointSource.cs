using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace DynamiCloud.Modules.Volume;

/// <summary>
/// Volumen general mediante Core Audio (IAudioEndpointVolume), por eventos y sin sondeo.
/// Sigue al dispositivo de salida predeterminado (rol multimedia) cuando el usuario lo cambia.
/// </summary>
public sealed class CoreAudioEndpointSource(ILogger<CoreAudioEndpointSource> logger) : IAudioEndpointSource
{
    private readonly Lock _gate = new();
    private IMMDeviceEnumerator? _enumerator;
    private NotificationClient? _notificationClient;
    private VolumeCallback? _volumeCallback;
    private IAudioEndpointVolume? _endpoint;
    private string? _deviceName;
    private AudioState? _current;
    private bool _disposed;

    public event EventHandler<AudioState>? VolumeChanged;
    public event EventHandler<AudioState>? DeviceChanged;

    public AudioState? Current
    {
        get { lock (_gate) return _current; }
    }

    public Task StartAsync(CancellationToken ct) =>
        // Hilo MTA del grupo de subprocesos: los objetos COM no quedan atados al hilo de interfaz.
        Task.Run(() =>
        {
            _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            _notificationClient = new NotificationClient(this);
            Check(_enumerator.RegisterEndpointNotificationCallback(_notificationClient));
            BindDefaultDevice(raiseDeviceChanged: false);
        }, ct);

    private void BindDefaultDevice(bool raiseDeviceChanged)
    {
        AudioState? state = null;
        lock (_gate)
        {
            if (_disposed || _enumerator is null)
                return;

            UnbindLocked();

            if (_enumerator.GetDefaultAudioEndpoint(CoreAudio.ERender, CoreAudio.EMultimedia, out var device) != 0 || device is null)
            {
                _current = null;
                logger.LogInformation("No hay dispositivo de salida de audio");
                return;
            }

            try
            {
                var iid = CoreAudio.IidAudioEndpointVolume;
                Check(device.Activate(ref iid, CoreAudio.ClsctxAll, IntPtr.Zero, out var instance));
                _endpoint = (IAudioEndpointVolume)instance;
                _deviceName = ReadFriendlyName(device);
                _volumeCallback = new VolumeCallback(this);
                Check(_endpoint.RegisterControlChangeNotify(_volumeCallback));

                Check(_endpoint.GetMasterVolumeLevelScalar(out var level));
                Check(_endpoint.GetMute(out var muted));
                state = _current = new AudioState(level, muted, _deviceName);
            }
            finally
            {
                Marshal.ReleaseComObject(device);
            }
        }

        if (raiseDeviceChanged && state is not null)
            DeviceChanged?.Invoke(this, state);
    }

    private void UnbindLocked()
    {
        if (_endpoint is not null)
        {
            if (_volumeCallback is not null)
                _endpoint.UnregisterControlChangeNotify(_volumeCallback);
            Marshal.ReleaseComObject(_endpoint);
        }
        _endpoint = null;
        _volumeCallback = null;
    }

    private void OnVolumeNotify(float level, bool muted)
    {
        AudioState state;
        lock (_gate)
        {
            if (_disposed)
                return;
            state = _current = new AudioState(level, muted, _deviceName);
        }
        VolumeChanged?.Invoke(this, state);
    }

    private void OnDefaultDeviceChanged() =>
        // Las llamadas de Core Audio no deben hacerse dentro de la devolución de llamada.
        Task.Run(() =>
        {
            try
            {
                BindDefaultDevice(raiseDeviceChanged: true);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "No se pudo cambiar al nuevo dispositivo de audio");
            }
        });

    private static string? ReadFriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(CoreAudio.StgmRead, out var store) != 0 || store is null)
            return null;
        try
        {
            var key = CoreAudio.DeviceFriendlyName;
            if (store.GetValue(ref key, out var value) != 0)
                return null;
            try
            {
                return value.AsString();
            }
            finally
            {
                PropVariant.PropVariantClear(ref value);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    private static void Check(int hr)
    {
        if (hr < 0)
            Marshal.ThrowExceptionForHR(hr);
    }

    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_disposed)
                return ValueTask.CompletedTask;
            _disposed = true;
            UnbindLocked();
            if (_enumerator is not null)
            {
                if (_notificationClient is not null)
                    _enumerator.UnregisterEndpointNotificationCallback(_notificationClient);
                Marshal.ReleaseComObject(_enumerator);
                _enumerator = null;
            }
        }
        return ValueTask.CompletedTask;
    }

    private sealed class VolumeCallback(CoreAudioEndpointSource owner) : IAudioEndpointVolumeCallback
    {
        public int OnNotify(IntPtr notifyData)
        {
            if (notifyData != IntPtr.Zero)
            {
                var data = Marshal.PtrToStructure<AudioVolumeNotificationData>(notifyData);
                owner.OnVolumeNotify(data.MasterVolume, data.Muted != 0);
            }
            return 0;
        }
    }

    private sealed class NotificationClient(CoreAudioEndpointSource owner) : IMMNotificationClient
    {
        public int OnDeviceStateChanged(string deviceId, int newState) => 0;
        public int OnDeviceAdded(string deviceId) => 0;
        public int OnDeviceRemoved(string deviceId) => 0;
        public int OnPropertyValueChanged(string deviceId, PropertyKey key) => 0;

        public int OnDefaultDeviceChanged(int dataFlow, int role, string? defaultDeviceId)
        {
            if (dataFlow == CoreAudio.ERender && role == CoreAudio.EMultimedia)
                owner.OnDefaultDeviceChanged();
            return 0;
        }
    }
}
