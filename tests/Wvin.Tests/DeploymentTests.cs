using Wvin.Core;
using Xunit;

namespace Wvin.Tests;

public sealed class DeploymentTests
{
    private const string Id = "{0.0.0.00000000}.{11111111-2222-3333-4444-555555555555}";
    private const string Device = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\{11111111-2222-3333-4444-555555555555}";
    private const string Fx = Device + @"\FxProperties";
    private const string Mode = "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},6";
    private const string Composite = "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},14";
    private const string Disable = "{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5";
    private const string Vendor = "{AAAAAAAA-0000-0000-0000-000000000000}";

    private readonly FakeRegistry registry = new();
    private readonly RegistryDeployment deployment;

    public DeploymentTests()
    {
        registry.Set(Device, "DeviceState", 1);
        deployment = new RegistryDeployment(registry);
    }

    public static TheoryData<string> Shapes => ["empty", "single", "composite", "disabled"];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void UninstallRestoresEverything(string shape)
    {
        if (shape != "empty")
            registry.Set(Fx, "other", "kept");
        if (shape == "single")
            registry.Set(Fx, Mode, Vendor);
        if (shape == "composite")
            registry.Set(Fx, Composite, new[] { Vendor });
        if (shape == "disabled")
            registry.Set(Fx, Disable, 1);
        registry.Set(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Audio", "existing", 5);
        string before = registry.Dump();

        deployment.Install(@"C:\Program Files\wvin\wvinapo.dll", allowUnsigned: true);
        deployment.Attach(Id);
        deployment.Attach(Id); // repeating must not damage the backup
        Assert.True(deployment.IsInstalled && deployment.IsAttached(Id));
        deployment.Install(@"D:\new\wvinapo.dll", allowUnsigned: true); // upgrade in place
        deployment.Uninstall();

        Assert.False(deployment.IsInstalled || deployment.IsAttached(Id));
        Assert.Equal(before, registry.Dump());
    }

    [Fact]
    public void VendorEffectKeepsRunningBeforeOurs()
    {
        registry.Set(Fx, Mode, Vendor);
        deployment.Attach(Id);
        Assert.Equal([Vendor, Ids.ApoClsid], (string[])registry.Get(Fx, Composite)!);
        Assert.Equal(Vendor, registry.Get(Fx, Mode));
        deployment.Detach(Id);
        Assert.Null(registry.Get(Fx, Composite));
    }

    [Fact]
    public void UnsignedModulesNeedExplicitConsent()
    {
        deployment.Install(@"C:\wvinapo.dll", allowUnsigned: false);
        Assert.Null(registry.Get(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Audio", "DisableProtectedAudioDG"));
    }

    [Fact]
    public void RemovedDeviceIsNotRecreated()
    {
        deployment.Attach(Id);
        registry.DeleteTree(Device);
        deployment.Uninstall();
        Assert.False(registry.KeyExists(Device));
        Assert.Throws<InvalidOperationException>(() => deployment.Attach(Id));
    }

    private sealed class FakeRegistry : IRegistry
    {
        private readonly SortedDictionary<string, object> values = new(StringComparer.OrdinalIgnoreCase);

        public bool KeyExists(string key) => values.Keys.Any(v =>
            v.StartsWith(key + "|", StringComparison.OrdinalIgnoreCase) || v.StartsWith(key + @"\", StringComparison.OrdinalIgnoreCase));
        public IReadOnlyList<string> SubKeys(string key) => [.. values.Keys
            .Where(v => v.StartsWith(key + @"\", StringComparison.OrdinalIgnoreCase))
            .Select(v => v[(key.Length + 1)..].Split('\\', '|')[0]).Distinct()];
        public object? Get(string key, string name) => values.GetValueOrDefault($"{key}|{name}");
        public void Set(string key, string name, object value) => values[$"{key}|{name}"] = value;
        public void Delete(string key, string name) => values.Remove($"{key}|{name}");
        public void DeleteTree(string key)
        {
            foreach (string v in values.Keys.Where(v => v.StartsWith(key + "|", StringComparison.OrdinalIgnoreCase) ||
                v.StartsWith(key + @"\", StringComparison.OrdinalIgnoreCase)).ToArray())
                values.Remove(v);
        }
        public string Dump() => string.Join("\n", values.Select(v => $"{v.Key}={(v.Value is string[] a ? string.Join(",", a) : v.Value)}"));
    }
}
