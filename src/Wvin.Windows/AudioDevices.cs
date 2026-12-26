using System.Runtime.InteropServices;
using Wvin.Core;

namespace Wvin.Windows;

public sealed record AudioDevice(string Id, string Name, bool IsDefault, string? DetectedPreset = null);

/// <summary>Lists active outputs and reports when they, or the default one, change.</summary>
public sealed partial class AudioDevices : IDisposable
{
    private readonly IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
    private readonly Listener listener;
    private IAudioEndpointVolume? volume;
    private string? volumeId;
    private IAudioMeterInformation? meter;
    private string? meterId;

    /// <summary>Raised on a system thread.</summary>
    public event Action? Changed;

    public AudioDevices()
    {
        listener = new Listener(() => Changed?.Invoke());
        enumerator.RegisterEndpointNotificationCallback(listener);
    }

    public IReadOnlyList<AudioDevice> List()
    {
        volume = null; // An audio service restart invalidates the previous interface.
        meter = null;
        const int render = 0, multimedia = 1, active = 1;
        string? defaultId = null;
        if (enumerator.GetDefaultAudioEndpoint(render, multimedia, out var preferred) >= 0)
            preferred.GetId(out defaultId);
        enumerator.EnumAudioEndpoints(render, active, out var devices);
        devices.GetCount(out uint count);
        var list = new List<AudioDevice>();
        for (uint i = 0; i < count; i++)
        {
            devices.Item(i, out var device);
            device.GetId(out string id);
            string name = Name(device) ?? id;
            list.Add(new AudioDevice(id, name, id == defaultId, HardwareDetection.PresetFor(id, name)));
        }
        return [.. list.OrderByDescending(d => d.IsDefault).ThenBy(d => d.Name)];
    }

    /// <summary>Known LE Audio outputs may retain a previous EQ until the next connection callback.</summary>
    public IReadOnlyList<AudioDevice> UnpluggedBuds()
    {
        var result = new List<AudioDevice>();
        const int render = 0, unplugged = 8;
        try
        {
            enumerator.EnumAudioEndpoints(render, unplugged, out var endpoints);
            endpoints.GetCount(out uint count);
            for (uint i = 0; i < count; i++)
            {
                endpoints.Item(i, out var endpoint);
                endpoint.GetId(out string id);
                if (HardwareDetection.PresetFor(id, "") == DevicePresets.Buds)
                    result.Add(new(id, DevicePresets.Buds, false, DevicePresets.Buds));
            }
        }
        catch (COMException) { } // A connection may have changed during enumeration.
        return result;
    }

    /// <summary>Endpoint gain relative to full volume, not a sound pressure measurement.</summary>
    public double? ReadVolumeDb(string id)
    {
        try
        {
            if (volume is null || volumeId != id)
            {
                enumerator.GetDevice(id, out var device);
                device.Activate(typeof(IAudioEndpointVolume).GUID, 23, 0, out var endpoint);
                volume = (IAudioEndpointVolume)endpoint;
                volumeId = id;
            }
            volume.GetMasterVolumeLevel(out float db);
            return float.IsFinite(db) ? db : null;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidCastException)
        {
            volume = null;
            return null;
        }
    }

    /// <summary>Normalized peak across the selected output's channels. Never opens a capture stream.</summary>
    public float? ReadPeak(string id)
    {
        try
        {
            if (meter is null || meterId != id)
            {
                enumerator.GetDevice(id, out var device);
                device.Activate(typeof(IAudioMeterInformation).GUID, 23, 0, out var endpoint);
                meter = (IAudioMeterInformation)endpoint;
                meterId = id;
            }
            meter.GetPeakValue(out float peak);
            return float.IsFinite(peak) ? Math.Clamp(peak, 0, 1) : null;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidCastException)
        {
            meter = null;
            return null;
        }
    }

    private static string? Name(IMMDevice device)
    {
        device.OpenPropertyStore(0, out var store);
        store.GetValue(FriendlyName, out var value);
        try { return value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null; }
        finally { PropVariantClear(ref value); }
    }

    public void Dispose() => enumerator.UnregisterEndpointNotificationCallback(listener);

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

    private sealed class Listener(Action changed) : IMMNotificationClient
    {
        public void OnDeviceStateChanged(string id, int state) => changed();
        public void OnDeviceAdded(string id) => changed();
        public void OnDeviceRemoved(string id) => changed();
        public void OnDefaultDeviceChanged(int flow, int role, string? id)
        {
            if (flow == 0 && role == 1)
                changed();
        }
        public void OnPropertyValueChanged(string id, PropertyKey key)
        {
            // Bluetooth may publish its final name after the device first becomes active.
            if (key == FriendlyName || key == AdapterName || key == Enumerator || key == FormFactor)
                changed();
        }
    }

    private static readonly PropertyKey FriendlyName = new(new("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);
    private static readonly PropertyKey AdapterName = new(new("b3f8fa53-0004-438e-9003-51a46e139bfc"), 6);
    private static readonly PropertyKey Enumerator = new(FriendlyName.Format, 24);
    private static readonly PropertyKey FormFactor = new(new("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"), 0);

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private readonly record struct PropertyKey(Guid Format, uint Id);

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort Type, Reserved1, Reserved2, Reserved3;
        public nint Pointer, Extra;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        void RegisterEndpointNotificationCallback(IMMNotificationClient client);
        void UnregisterEndpointNotificationCallback(IMMNotificationClient client);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        void GetCount(out uint count);
        void Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(in Guid iid, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        void OpenPropertyStore(int access, out IPropertyStore store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetState(out int state);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioMeterInformation
    {
        void GetPeakValue(out float peak);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(nint callback);
        void UnregisterControlChangeNotify(nint callback);
        void GetChannelCount(out uint channels);
        void SetMasterVolumeLevel(float level, nint context);
        void SetMasterVolumeLevelScalar(float level, nint context);
        void GetMasterVolumeLevel(out float db);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(in PropertyKey key, out PropVariant value);
        void SetValue(in PropertyKey key, in PropVariant value);
        void Commit();
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMNotificationClient
    {
        void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int state);
        void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string? id);
        void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey key);
    }
}
