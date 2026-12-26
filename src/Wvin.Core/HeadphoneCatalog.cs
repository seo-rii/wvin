using System.Text.RegularExpressions;

namespace Wvin.Core;

public sealed record Headphone(string Name, string Path)
{
    public override string ToString() => Name;
}

/// <summary>
/// Headphone corrections from the AutoEq project (MIT, Jaakko Pasanen), downloaded on demand.
/// The list is cached; each correction is stored in the profile once chosen, so it works offline.
/// </summary>
public sealed partial class HeadphoneCatalog(HttpClient http, string cacheDirectory)
{
    private const string Root = "https://raw.githubusercontent.com/jaakkopasanen/AutoEq/master/results/";
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(14);

    public static string DefaultCache => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "wvin", "cache");

    public async Task<IReadOnlyList<Headphone>> ListAsync(CancellationToken stop = default)
    {
        string cache = System.IO.Path.Combine(cacheDirectory, "headphones.md");
        bool cached = File.Exists(cache);
        if (cached && DateTime.UtcNow - File.GetLastWriteTimeUtc(cache) < MaxAge)
            return Parse(await File.ReadAllTextAsync(cache, stop));
        try
        {
            string text = await http.GetStringAsync(Root + "README.md", stop);
            var list = Parse(text);
            if (list.Count == 0)
                throw new InvalidDataException("The headphone list has an unexpected format.");
            Directory.CreateDirectory(cacheDirectory);
            await File.WriteAllTextAsync(cache, text, stop);
            return list;
        }
        catch (Exception ex) when (cached && (ex is HttpRequestException or InvalidDataException))
        {
            return Parse(await File.ReadAllTextAsync(cache, stop));
        }
    }

    public async Task<Curve> GetAsync(Headphone headphone, CancellationToken stop = default)
    {
        string leaf = headphone.Path[(headphone.Path.LastIndexOf('/') + 1)..];
        return Curve.ParseGraphicEq(await http.GetStringAsync($"{Root}{headphone.Path}/{leaf}%20GraphicEQ.txt", stop));
    }

    public static IReadOnlyList<Headphone> Parse(string markdown) =>
        [.. Entry().Matches(markdown).Select(m => new Headphone(m.Groups[1].Value, m.Groups[2].Value))];

    /// <summary>Every typed word must appear; names that start with the query come first.</summary>
    public static IEnumerable<Headphone> Search(IEnumerable<Headphone> list, string query)
    {
        string[] words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return [];
        return list.Where(h => words.All(w => h.Name.Contains(w, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(h => h.Name.StartsWith(query.Trim(), StringComparison.OrdinalIgnoreCase))
            .ThenBy(h => h.Name.Length);
    }

    [GeneratedRegex(@"^- \[(.+)\]\(\./(.+)\)\r?$", RegexOptions.Multiline)]
    private static partial Regex Entry();
}
