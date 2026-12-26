using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Wvin.Core;

namespace Wvin.Windows;

/// <summary>
/// HKLM access. Audio endpoint keys belong to the system, so writes use the administrator's
/// backup/restore privilege. This leaves the owner and permissions of those keys unchanged.
/// </summary>
public sealed partial class WindowsRegistry : IRegistry
{
    private bool privileged;

    public bool KeyExists(string key)
    {
        using var opened = Open(key);
        return opened is not null;
    }

    public IReadOnlyList<string> SubKeys(string key)
    {
        using var opened = Open(key);
        return opened?.GetSubKeyNames() ?? [];
    }

    public object? Get(string key, string name)
    {
        using var opened = Open(key);
        return opened?.GetValue(name);
    }

    public void Set(string key, string name, object value)
    {
        using var opened = OpenForWrite(key);
        opened.SetValue(name, value, value switch
        {
            int => RegistryValueKind.DWord,
            string => RegistryValueKind.String,
            string[] => RegistryValueKind.MultiString,
            _ => throw new ArgumentException($"Unsupported registry type {value.GetType()}.", nameof(value))
        });
    }

    public void Delete(string key, string name)
    {
        if (Get(key, name) is null)
            return;
        using var opened = OpenForWrite(key);
        opened.DeleteValue(name, throwOnMissingValue: false);
    }

    public void DeleteTree(string key)
    {
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        root.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
    }

    private static RegistryKey? Open(string key)
    {
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        return root.OpenSubKey(key);
    }

    private RegistryKey OpenForWrite(string key)
    {
        if (!privileged)
        {
            Enable("SeBackupPrivilege");
            Enable("SeRestorePrivilege");
            privileged = true;
        }
        const uint localMachine = 0x80000002, backupRestore = 4, readWrite = 0x2001F, view64 = 0x100;
        int error = RegCreateKeyExW(unchecked((nint)(int)localMachine), key, 0, null, backupRestore,
            readWrite | view64, 0, out nint handle, out _);
        if (error != 0)
            throw new Win32Exception(error);
        return RegistryKey.FromHandle(new SafeRegistryHandle(handle, ownsHandle: true), RegistryView.Registry64);
    }

    private static void Enable(string privilege)
    {
        const uint adjustAndQuery = 0x28;
        if (!OpenProcessToken(-1, adjustAndQuery, out nint token))
            throw new Win32Exception();
        try
        {
            var change = new TokenPrivileges { Count = 1, Attributes = 2 };
            if (!LookupPrivilegeValueW(null, privilege, out change.Luid) ||
                !AdjustTokenPrivileges(token, false, change, 0, 0, 0) || Marshal.GetLastPInvokeError() != 0)
                throw new Win32Exception();
        }
        finally { CloseHandle(token); }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct TokenPrivileges
    {
        public uint Count;
        public long Luid;
        public uint Attributes;
    }

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegCreateKeyExW(nint root, string key, uint reserved, string? type, uint options,
        uint access, nint security, out nint result, out uint disposition);
    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(nint process, uint access, out nint token);
    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool LookupPrivilegeValueW(string? system, string name, out long luid);
    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AdjustTokenPrivileges(nint token, [MarshalAs(UnmanagedType.Bool)] bool disableAll,
        in TokenPrivileges change, uint length, nint previous, nint previousLength);
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
