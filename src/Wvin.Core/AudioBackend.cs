using System.Text.Json;

namespace Wvin.Core;

/// <summary>
/// Where processing happens. The app only talks to this, so the engine can be replaced
/// without touching profiles or UI.
/// </summary>
public interface IAudioBackend
{
    void Apply(string endpointId, DspSettings settings);
    EngineStatus? GetStatus(string endpointId);
}

/// <summary>What the audio engine last reported for a device.</summary>
public sealed record EngineStatus(bool Active, int Pid, double SampleRate, int Channels, uint Crc);

/// <summary>Hands settings to our APO through one small file per endpoint.</summary>
public sealed class ApoBackend(string directory) : IAudioBackend
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "wvin", "endpoints");

    public void Apply(string endpointId, DspSettings settings)
    {
        string path = Path.Combine(directory, Ids.EndpointKey(endpointId) + ".wvin");
        AtomicFile.Write(path, ConfigBlob.Write(settings));
    }

    public EngineStatus? GetStatus(string endpointId)
    {
        try
        {
            string path = Path.Combine(directory, Ids.EndpointKey(endpointId) + ".status");
            return JsonSerializer.Deserialize<EngineStatus>(File.ReadAllText(path), Json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}

public static class AtomicFile
{
    /// <summary>Replaces a file in one step, retrying while a reader briefly holds the old one.</summary>
    public static void Write(string path, byte[] content)
    {
        string temporary = path + ".tmp";
        File.WriteAllBytes(temporary, content);
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(temporary, path, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < 50 && (ex is IOException or UnauthorizedAccessException))
            {
                Thread.Sleep(10);
            }
        }
    }
}
