namespace Wvin.Core;

/// <summary>Identifiers shared with native/apo/ids.h.</summary>
public static class Ids
{
    public const string ApoClsid = "{7C0B6C0E-5B0F-4E0B-9D53-2A6E1F6B8D41}";
    public const string ApoFile = "wvinapo.dll";

    /// <summary>"{0.0.0.00000000}.{guid}" to "{guid}", the name used by the registry and the APO.</summary>
    public static string EndpointKey(string endpointId)
    {
        string key = endpointId[(endpointId.LastIndexOf('.') + 1)..];
        return Guid.TryParseExact(key, "B", out var guid)
            ? guid.ToString("B")
            : throw new ArgumentException($"Not an audio endpoint id: {endpointId}", nameof(endpointId));
    }
}
