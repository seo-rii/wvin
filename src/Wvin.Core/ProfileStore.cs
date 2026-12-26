using System.Text.Json;

namespace Wvin.Core;

/// <summary>One profile per output device, kept in the user's own folder.</summary>
public sealed class ProfileStore(string directory)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "wvin", "profiles");

    public Profile Load(string endpointId)
    {
        string path = PathFor(endpointId);
        if (!File.Exists(path))
            return new Profile();
        try
        {
            var profile = JsonSerializer.Deserialize<Profile>(File.ReadAllBytes(path), Json);
            if (profile is not null)
                return ProfileExchange.Validate(profile);
        }
        catch (Exception ex) when (ex is JsonException or FormatException) { }
        // Keep the unreadable file for inspection instead of overwriting it.
        File.Move(path, path + ".bad", overwrite: true);
        return new Profile();
    }

    public void Save(string endpointId, Profile profile)
    {
        Directory.CreateDirectory(directory);
        AtomicFile.Write(PathFor(endpointId), JsonSerializer.SerializeToUtf8Bytes(profile, Json));
    }

    private string PathFor(string endpointId) => Path.Combine(directory, Ids.EndpointKey(endpointId) + ".json");
}
