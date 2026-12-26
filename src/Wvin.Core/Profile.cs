using System.Text.Json.Serialization;

namespace Wvin.Core;

// Per-endpoint preference. Null is the default for existing profiles.
public sealed record PresetPreference(bool Enabled, double Strength);

/// <summary>Everything the user sets for one output device.</summary>
public sealed record Profile
{
    /// <summary>Multiplier for the device curve in dB. One is the original preset.</summary>
    public const double MaxCorrectionStrength = 2;

    /// <summary>Centres of the user's own EQ sliders, one per octave.</summary>
    public static readonly double[] SliderHz = [31.25, 62.5, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];

    public bool Enabled { get; init; } = true;
    public string? Headphone { get; init; }
    public CurvePoint[] Correction { get; init; } = [];
    public double CorrectionStrength { get; init; } = 1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PresetPreference? Automatic { get; init; }

    // Leave the saved manual curve intact while a detected preset drives the engine.
    public Profile Resolve(string? detected)
    {
        if (detected is null || Automatic is { Enabled: false })
            return this;
        var applied = DevicePresets.Apply(this, detected);
        double strength = Automatic?.Strength ?? (Headphone == detected ? CorrectionStrength : 1);
        return applied with { CorrectionStrength = strength };
    }
    public double[] Sliders { get; init; } = new double[SliderHz.Length];
    public bool AutoPreamp { get; init; } = true;
    public double PreampDb { get; init; }
    public double AttenuationDb { get; init; }
    public bool EqualLoudness { get; init; }
    public double LoudnessStrength { get; init; } = 0.4;
    public bool FollowVolume { get; init; }
    /// <summary>-1 is left only, +1 is right only.</summary>
    public double Balance { get; init; }
    public bool Limiter { get; init; } = true;
    public double CeilingDb { get; init; } = -0.5;
    public double ReleaseMs { get; init; } = 80;

    // Approximate 40 vs 80 phon difference relative to 1 kHz (ISO 226:2003).
    // Taper at the high end, and cap the *applied* boost after scaling.
    private static readonly Curve Loudness = new([
        new(20, 20.9), new(31.5, 18.5), new(50, 16.1), new(80, 13.3), new(125, 10.5),
        new(200, 7.5), new(315, 4.7), new(500, 2.2), new(800, 0.4), new(1000, 0),
        new(1600, -1.2), new(2500, -1.4), new(4000, -1.7), new(6300, -1),
        new(8000, 0.4), new(10000, 2.5), new(12500, 6.1), new(20000, 0)
    ]);

    public DspSettings ToDsp(double? volumeDb = null)
    {
        var correction = Correction.Length > 0 ? new Curve(Correction) : Curve.Flat;
        double amount = EqualLoudness ? LoudnessStrength : 0;
        if (FollowVolume && volumeDb is double db)
            amount *= Math.Clamp(-db / 40, 0, 1);
        var bands = new double[DspSettings.BandCount];
        for (int i = 0; i < bands.Length; i++)
        {
            double hz = DspSettings.BandHz(i);
            double loudness = amount == 0 ? 0 : Math.Min(9, Loudness.At(hz) * amount);
            bands[i] = Math.Clamp(correction.At(hz) * CorrectionStrength + SliderGain(hz) + loudness, -40, 24);
        }
        // Automatic preamp leaves exactly enough headroom for the loudest boost.
        double preamp = AutoPreamp ? -Math.Max(0, bands.Max()) : PreampDb;
        return new DspSettings(Enabled, Limiter, Math.Max(-60, preamp - AttenuationDb),
            SideDb(Balance), SideDb(-Balance), bands) { CeilingDb = CeilingDb, ReleaseMs = ReleaseMs };
    }

    // Raised-cosine bells one octave apart add up to a smooth line through every slider.
    private double SliderGain(double hz)
    {
        double at = Math.Clamp(Math.Log2(hz / SliderHz[0]), 0, SliderHz.Length - 1);
        int low = Math.Min((int)at, SliderHz.Length - 2);
        double mix = 0.5 - 0.5 * Math.Cos(Math.PI * (at - low));
        return Sliders[low] * (1 - mix) + Sliders[low + 1] * mix;
    }

    private static double SideDb(double away) => away <= 0 ? 0 : Math.Max(-60, 20 * Math.Log10(Math.Max(1 - away, 1e-3)));
}

/// <summary>Device-independent processing request handed to an audio backend.</summary>
public sealed record DspSettings(bool Enabled, bool Limiter, double PreampDb, double LeftDb, double RightDb, double[] BandsDb)
{
    public const int BandCount = 127;
    public double CeilingDb { get; init; } = -0.5;
    public double ReleaseMs { get; init; } = 80;

    public static double BandHz(int index) => 20 * Math.Pow(1000, index / (BandCount - 1.0));
}
