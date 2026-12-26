using System.Numerics;

namespace Wvin.Core;

/// <summary>One fifth of an octave per column, from 31.25 Hz to 16 kHz.</summary>
public sealed class SpectrumAnalyzer
{
    public const int BandCount = 46;
    private readonly Complex[] samples, work, roots;
    private readonly double[] window;
    private readonly int[] reverse;
    private readonly (int First, int Last)[] bands = new (int, int)[BandCount];
    private int next;

    public SpectrumAnalyzer(int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 8000);
        // About 85 ms at common mix rates. Keep bass resolution when the endpoint runs at 96 kHz.
        int size = sampleRate <= 50000 ? 4096 : sampleRate <= 100000 ? 8192 : 16384;
        samples = new Complex[size];
        work = new Complex[size];
        window = new double[size];
        reverse = new int[size];
        roots = new Complex[size / 2];
        for (int i = 0; i < size; i++)
        {
            window[i] = 0.5 - 0.5 * Math.Cos(Math.Tau * i / size);
            reverse[i] = (reverse[i >> 1] >> 1) | ((i & 1) * (size >> 1));
            if (i < roots.Length) roots[i] = Complex.FromPolarCoordinates(1, -Math.Tau * i / size);
        }
        for (int i = 0; i < BandCount; i++)
        {
            double center = Frequency(i) * size / sampleRate;
            double ratio = Math.Pow(2, 0.1);
            // The lowest bands can be narrower than one FFT bin. Include the closest bin.
            int first = Math.Max(1, (int)Math.Min(Math.Round(center), Math.Ceiling(center / ratio)));
            int last = (int)Math.Max(Math.Round(center), Math.Ceiling(center * ratio) - 1);
            bands[i] = (first, Math.Min(size / 2 - 1, last));
        }
    }

    public static double Frequency(int band) => 31.25 * Math.Pow(2, band / 5.0);

    // Five narrow columns per octave. Use the loudest one closest to each slider.
    public static float SliderLevel(ReadOnlySpan<float> levels, int slider)
    {
        int center = slider * 5;
        float level = 0;
        for (int i = Math.Max(0, center - 2); i <= Math.Min(BandCount - 1, center + 2); i++)
            level = Math.Max(level, levels[i]);
        return level;
    }

    // Pack two real channels in one complex FFT. Looking at both mirrored bins below
    // preserves stereo energy even when the left and right channels cancel in mono.
    public void Push(float left, float right)
    {
        samples[next] = new Complex(float.IsFinite(left) ? left : 0, float.IsFinite(right) ? right : 0);
        next = (next + 1) & (samples.Length - 1);
    }

    public void Analyze(Span<float> levels)
    {
        int size = work.Length;
        for (int i = 0; i < size; i++)
            work[reverse[i]] = samples[(next + i) & (size - 1)] * window[i];
        for (int width = 2; width <= size; width *= 2)
        {
            int half = width / 2, stride = size / width;
            for (int start = 0; start < size; start += width)
                for (int j = 0; j < half; j++)
                {
                    var a = work[start + j];
                    var b = work[start + j + half] * roots[j * stride];
                    work[start + j] = a + b;
                    work[start + j + half] = a - b;
                }
        }

        static double Power(Complex v) => v.Real * v.Real + v.Imaginary * v.Imaginary;
        for (int band = 0; band < BandCount; band++)
        {
            var (first, last) = bands[band];
            double power = 0;
            for (int k = first; k <= last; k++)
                power = Math.Max(power, Power(work[k]) + Power(work[size - k]));
            // Hann coherent gain is 1/2. Map -72..0 dB to a display height, with a hard noise floor.
            double db = 10 * Math.Log10(Math.Max(1e-12, power * 4 / size / size));
            levels[band] = (float)Math.Clamp(1 + db / 72, 0, 1);
        }
    }

    public void Clear()
    {
        Array.Clear(samples);
        Array.Clear(work);
        next = 0;
    }
}
