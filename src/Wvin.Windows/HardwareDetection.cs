using Microsoft.Win32;
using Wvin.Core;

namespace Wvin.Windows;

/// <summary>Read only the local model and render endpoint metadata. No serial numbers or network lookup.</summary>
public static class HardwareDetection
{
    private static readonly Lazy<string?> Laptop = new(ReadLaptop);

    private static string? ReadLaptop()
    {
        try
        {
            using var bios = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            string Field(string key) => bios?.GetValue(key) as string ?? "";
            return DevicePresets.DetectLaptop(Field("SystemManufacturer"), Field("SystemProductName"),
                Field("SystemFamily"), Field("SystemSKU"), Field("BaseBoardProduct"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }
    }

    public static string? PresetFor(string endpointId, string friendlyName)
    {
        const string render = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render";
        try
        {
            using var properties = Registry.LocalMachine.OpenSubKey($@"{render}\{Ids.EndpointKey(endpointId)}\Properties");
            string Text(string key) => properties?.GetValue(key) as string ?? "";
            string bus = Text("{a45c254e-df1c-4efd-8020-67d146a850e0},24");
            string adapter = Text("{b3f8fa53-0004-438e-9003-51a46e139bfc},6");
            int form = properties?.GetValue("{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},0") as int? ?? -1;
            return DevicePresets.DetectOutput(Laptop.Value, $"{friendlyName} {adapter}", bus, form);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return DevicePresets.DetectOutput(null, friendlyName, "", -1);
        }
    }
}
