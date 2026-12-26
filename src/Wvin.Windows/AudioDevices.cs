using System.Runtime.InteropServices;

namespace Wvin.Windows;

public sealed record AudioDevice(string Id, string Name, bool IsDefault);

/// <summary>Lists active outputs and reports when they, or the default one, change.</summary>
public sealed class AudioDevices : IDisposable
{
    private readonly IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
    private readonly Listener listener;

    /// <summary>Raised on a system thread.</summary>
    public event Action? Changed;

    public AudioDevices()
    {
        listener = new Listener(() => Changed?.Invoke());
        enumerator.RegisterEndpointNotificationCallback(listener);
    }

    public IReadOnlyList<AudioDevice> List()
    {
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
            list.Add(new AudioDevice(id, Name(device) ?? id, id == defaultId));
        }
        return [.. list.OrderByDescending(d => d.IsDefault).ThenBy(d => d.Name)];
    }

    private static string? Name(IMMDevice device)
    {
        device.OpenPropertyStore(0, out var store);
        var friendlyName = new PropertyKey(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);
        store.GetValue(friendlyName, out var value);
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
        public void OnPropertyValueChanged(string id, PropertyKey key) { }
    }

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
        void Activate(in Guid iid, int context, nint parameters, out nint result);
        void OpenPropertyStore(int access, out IPropertyStore store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetState(out int state);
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
