using System.Text.RegularExpressions;

namespace Wvin.Core;

/// <summary>Resolve only specific hardware matches. Never infer the model from the user's current EQ.</summary>
public static partial class DevicePresets
{
    private static string Key(string text) => string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    public static string? DetectLaptop(string manufacturer, params string[] identifiers)
    {
        string maker = Key(manufacturer);
        if (maker.StartsWith("microstar", StringComparison.Ordinal)) maker = "msi";
        if (maker.StartsWith("hewlettpackard", StringComparison.Ordinal)) maker = "hp";
        var fields = identifiers.Select(Key).Where(x => x.Length > 0).ToArray();
        string? match = null;
        foreach (var (model, spec) in Laptops)
        {
            int split = model.IndexOf(' ');
            if (!maker.StartsWith(Key(model[..split]), StringComparison.Ordinal))
                continue;

            // Check full names or known model codes, not a loose search for a product family.
            string name = Key(model[(split + 1)..]);
            if (!fields.Any(f => f.Contains(name, StringComparison.Ordinal)) &&
                !spec.Aliases.Any(alias => fields.Any(f => f.Contains(Key(alias), StringComparison.Ordinal))))
                continue;
            if (match is not null)
                return null;
            match = model;
        }
        return match;
    }

    // Windows exposes the owner's custom name on many Bluetooth and LE Audio endpoints.
    [GeneratedRegex(@"(?:buds[\s_-]*4[\s_-]*pro|버즈[\s_-]*4[\s_-]*프로|sm[\s_-]*r640)(?![a-z0-9])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BudsName();

    public static string? DetectOutput(string? laptop, string name, string bus, int formFactor)
    {
        if (bus.StartsWith("BTH", StringComparison.OrdinalIgnoreCase) ||
            bus.Equals("Bluetooth", StringComparison.OrdinalIgnoreCase) || bus.Length == 0)
        {
            if (formFactor is 3 or 5 or 10 or -1 && BudsName().IsMatch(name))
                return Buds;
        }
        // A USB speaker, a monitor and an analog headphone jack must never inherit the laptop curve.
        return formFactor == 1 && bus.ToUpperInvariant() is "SOUNDWIRE" or "HDAUDIO" or "INTELAUDIO" or "ACPI" or "PCI"
            ? laptop : null;
    }
}
