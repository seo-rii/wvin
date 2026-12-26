using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wvin.Core;

/// <summary>Portable sound settings. Never import device IDs, startup or installation options.</summary>
public static class ProfileExchange
{
    public const int MaxBytes = 1_048_576;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static string Export(Profile p) => JsonSerializer.Serialize(Validate(p) with { Automatic = null }, Json);

    public static Profile ReadJson(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                !doc.RootElement.EnumerateObject().Any(item => item.Name.Equals("sliders", StringComparison.OrdinalIgnoreCase)))
                throw new FormatException("wvin 프로필에 10밴드 설정이 필요합니다.");
            return Validate(doc.RootElement.Deserialize<Profile>(Json) ?? throw new FormatException());
        }
        catch (JsonException ex) { throw new FormatException("wvin 프로필의 JSON 형식을 확인하세요.", ex); }
    }

    public static Profile Validate(Profile p)
    {
        static bool In(double value, double min, double max) => value >= min && value <= max;
        if (p.Sliders is not { Length: 10 } || p.Sliders.Any(v => !In(v, -12, 12)) ||
            p.Correction is null or { Length: > 4096 } ||
            p.Correction.Any(v => !In(v.Hz, 0.01, 384000) || !In(v.Db, -80, 40)) ||
            p.Headphone is { Length: > 256 } || p.Headphone?.Any(char.IsControl) == true ||
            !In(p.CorrectionStrength, 0, Profile.MaxCorrectionStrength) ||
            !In(p.Automatic?.Strength ?? 1, 0, Profile.MaxCorrectionStrength) || !In(p.Balance, -1, 1) ||
            !In(p.PreampDb, -60, 6) || !In(p.AttenuationDb, 0, 30) ||
            !In(p.CeilingDb, -30, 0) || !In(p.ReleaseMs, 5, 1000) || !In(p.LoudnessStrength, 0, 1))
            throw new FormatException("설정값 또는 주파수 범위를 확인하세요.");
        return p;
    }

    // A text preset represents the combined response at the time of export, including headroom.
    public static string ExportEq(DspSettings dsp)
    {
        var points = dsp.BandsDb.Select((gain, i) => FormattableString.Invariant(
            $"{DspSettings.BandHz(i):0.######} {gain:0.######}"));
        return FormattableString.Invariant($"Preamp: {dsp.PreampDb:0.######} dB\nGraphicEQ: ") + string.Join("; ", points);
    }

    public static Profile Import(string name, string text, Profile current)
    {
        if (text.Length > MaxBytes)
            throw new FormatException("1 MB 이하의 파일만 불러올 수 있습니다.");
        text = text.TrimStart('\uFEFF').Trim();
        if (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            return ReadJson(text);
        if (!name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            throw new FormatException("JSON 또는 EQ 텍스트 파일을 선택하세요.");

        var (points, preamp) = EqualizerText.Parse(text);
        // Text files have no channel or dynamics section. Keep those settings and avoid
        // stacking the previous EQ, loudness or attenuation on an already combined curve.
        return Validate(current with
        {
            Headphone = Path.GetFileNameWithoutExtension(name),
            Correction = points, CorrectionStrength = 1, Sliders = new double[Profile.SliderHz.Length],
            AutoPreamp = !preamp.HasValue, PreampDb = preamp ?? 0, AttenuationDb = 0, EqualLoudness = false
        });
    }
}
