namespace Wvin.Core;

/// <summary>Everything the user sets for one output device.</summary>
public sealed record Profile
{
    /// <summary>Centres of the user's own EQ sliders, one per octave.</summary>
    public static readonly double[] SliderHz = [31.25, 62.5, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];

    public bool Enabled { get; init; } = true;
    public string? Headphone { get; init; }
    public CurvePoint[] Correction { get; init; } = [];
    public double CorrectionStrength { get; init; } = 1;
    public double[] Sliders { get; init; } = new double[SliderHz.Length];
    public bool AutoPreamp { get; init; } = true;
    public double PreampDb { get; init; }
    /// <summary>-1 is left only, +1 is right only.</summary>
    public double Balance { get; init; }
    public bool Limiter { get; init; } = true;

    public DspSettings ToDsp()
    {
        var correction = Correction.Length > 0 ? new Curve(Correction) : Curve.Flat;
        var bands = new double[DspSettings.BandCount];
        for (int i = 0; i < bands.Length; i++)
        {
            double hz = DspSettings.BandHz(i);
            bands[i] = correction.At(hz) * CorrectionStrength + SliderGain(hz);
        }
        // Automatic preamp leaves exactly enough headroom for the loudest boost.
        double preamp = AutoPreamp ? -Math.Max(0, bands.Max()) : PreampDb;
        return new DspSettings(Enabled, Limiter, preamp, SideDb(Balance), SideDb(-Balance), bands);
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
