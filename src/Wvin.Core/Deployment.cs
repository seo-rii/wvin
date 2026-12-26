using System.Text.Json;

namespace Wvin.Core;

/// <summary>
/// How the engine module gets into Windows. The personal build edits the registry
/// (<see cref="RegistryDeployment"/>); a signed driver package can replace it later.
/// </summary>
public interface IDeployment
{
    bool IsInstalled { get; }
    bool IsAttached(string endpointId);
    void Install(string modulePath, bool allowUnsigned);
    void Attach(string endpointId);
    void Detach(string endpointId);
    void Uninstall();
}

/// <summary>Minimal registry access (HKLM) so deployment can be tested without Windows.</summary>
public interface IRegistry
{
    bool KeyExists(string key);
    IReadOnlyList<string> SubKeys(string key);
    /// <summary>int, string, string[] or null when absent.</summary>
    object? Get(string key, string name);
    void Set(string key, string name, object value);
    void Delete(string key, string name);
    void DeleteTree(string key);
}

public sealed class RegistryDeployment(IRegistry registry) : IDeployment
{
    private const string Render = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render";
    private const string Audio = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Audio";
    private const string Clsid = @"SOFTWARE\Classes\CLSID\" + Ids.ApoClsid;
    private const string Apo = @"SOFTWARE\Classes\AudioEngine\AudioProcessingObjects\" + Ids.ApoClsid;
    private const string Backup = @"SOFTWARE\wvin\Backup";
    private const string UnsignedSwitch = "DisableProtectedAudioDG";

    private const string Fx = "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},";
    private const string ModeEffect = Fx + "6";
    private const string CompositeModeEffect = Fx + "14";
    private const string ModeEffectModes = "{d3993a3f-99c2-4402-b5ec-a92a0367664b},6";
    private const string DisableEffects = "{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5";
    private const string DefaultMode = "{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}";

    // Every endpoint value we may change, all restored by Detach.
    private static readonly string[] Touched = [ModeEffect, CompositeModeEffect, ModeEffectModes, DisableEffects];

    public bool IsInstalled => registry.KeyExists(Clsid);

    public bool IsAttached(string endpointId)
    {
        string key = FxKey(endpointId);
        return Same(registry.Get(key, ModeEffect) as string) ||
            (registry.Get(key, CompositeModeEffect) as string[] ?? []).Any(Same);
    }

    public void Install(string modulePath, bool allowUnsigned)
    {
        registry.Set(Clsid, "", "wvin equalizer");
        registry.Set(Clsid + @"\InprocServer32", "", modulePath);
        registry.Set(Clsid + @"\InprocServer32", "ThreadingModel", "Both");

        registry.Set(Apo, "FriendlyName", "wvin equalizer");
        registry.Set(Apo, "Copyright", "wvin");
        registry.Set(Apo, "MajorVersion", 1);
        registry.Set(Apo, "MinorVersion", 0);
        registry.Set(Apo, "Flags", 0xF); // in place; channels, rate and sample size must match
        foreach (string name in new[] { "MinInputConnections", "MaxInputConnections", "MinOutputConnections", "MaxOutputConnections" })
            registry.Set(Apo, name, 1);
        registry.Set(Apo, "MaxInstances", -1);
        registry.Set(Apo, "NumAPOInterfaces", 1);
        registry.Set(Apo, "APOInterface0", "{FD7F2B29-24D0-4B5C-B177-592C39F9CA10}");

        if (allowUnsigned)
        {
            Save("Machine", Audio, [UnsignedSwitch]);
            registry.Set(Audio, UnsignedSwitch, 1);
        }
    }

    public void Attach(string endpointId)
    {
        string endpoint = Ids.EndpointKey(endpointId), key = FxKey(endpointId);
        if (!registry.KeyExists($@"{Render}\{endpoint}"))
            throw new InvalidOperationException("Windows no longer has this output device.");
        if (IsAttached(endpointId))
            return;
        Save(endpoint, key, Touched);

        // Run after the maker's own effect when there is one, instead of replacing it.
        if (registry.Get(key, CompositeModeEffect) is string[] chain)
            registry.Set(key, CompositeModeEffect, (string[])[.. chain, Ids.ApoClsid]);
        else if (registry.Get(key, ModeEffect) is string { Length: > 0 } existing)
            registry.Set(key, CompositeModeEffect, (string[])[existing, Ids.ApoClsid]);
        else
            registry.Set(key, ModeEffect, Ids.ApoClsid);

        if (registry.Get(key, ModeEffectModes) is not string[] { Length: > 0 })
            registry.Set(key, ModeEffectModes, new[] { DefaultMode });
        if (registry.Get(key, DisableEffects) is int and not 0)
            registry.Set(key, DisableEffects, 0);
    }

    public void Detach(string endpointId) => Restore(Ids.EndpointKey(endpointId), FxKey(endpointId));

    public void Uninstall()
    {
        foreach (string endpoint in registry.SubKeys(Backup).Where(k => k != "Machine").ToArray())
            Restore(endpoint, $@"{Render}\{endpoint}\FxProperties");
        Restore("Machine", Audio);
        registry.DeleteTree(Apo);
        registry.DeleteTree(Clsid);
        registry.DeleteTree(@"SOFTWARE\wvin");
    }

    private static string FxKey(string endpointId) => $@"{Render}\{Ids.EndpointKey(endpointId)}\FxProperties";
    private static bool Same(string? clsid) => string.Equals(clsid, Ids.ApoClsid, StringComparison.OrdinalIgnoreCase);

    // An existing backup is the true original, so it is never overwritten.
    private void Save(string id, string key, string[] names)
    {
        string backup = $@"{Backup}\{id}";
        if (registry.KeyExists(backup))
            return;
        foreach (string name in names)
            registry.Set(backup, name, JsonSerializer.Serialize(registry.Get(key, name)));
    }

    private void Restore(string id, string key)
    {
        string backup = $@"{Backup}\{id}";
        if (!registry.KeyExists(backup))
            return;
        string[] names = id == "Machine" ? [UnsignedSwitch] : Touched;
        // A driver update or removed device may have dropped the key; do not bring it back.
        if (registry.KeyExists(key))
        {
            foreach (string name in names)
            {
                using var saved = JsonDocument.Parse(registry.Get(backup, name) as string ?? "null");
                switch (saved.RootElement.ValueKind)
                {
                    case JsonValueKind.Number: registry.Set(key, name, saved.RootElement.GetInt32()); break;
                    case JsonValueKind.String: registry.Set(key, name, saved.RootElement.GetString()!); break;
                    case JsonValueKind.Array:
                        registry.Set(key, name, saved.RootElement.EnumerateArray().Select(e => e.GetString()!).ToArray());
                        break;
                    default: registry.Delete(key, name); break;
                }
            }
        }
        registry.DeleteTree(backup);
    }
}
