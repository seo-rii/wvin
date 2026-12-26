using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;
using Wvin.Core;

namespace Wvin.App;

/// <summary>Log-spaced columns with a slower falling peak and a faint reflection.</summary>
internal sealed class SpectrumArtwork
{
    private const int Count = SpectrumAnalyzer.BandCount;
    private const double Floor = 386, Range = 325, Width = 15, Pitch = 24;
    private readonly Border[] columns = new Border[Count], caps = new Border[Count], reflections = new Border[Count];
    private readonly double[] heights = new double[Count], peaks = new double[Count];
    private bool active;

    public Canvas Surface { get; } = new() { Width = 1200, Height = 520 };

    public SpectrumArtwork()
    {
        for (int i = 0; i < Count; i++)
        {
            Border Add(double radius)
            {
                var bar = new Border { Width = Width, CornerRadius = new CornerRadius(radius) };
                Canvas.SetLeft(bar, (Surface.Width - (Count - 1) * Pitch - Width) / 2 + i * Pitch);
                Surface.Children.Add(bar);
                return bar;
            }
            columns[i] = Add(6);
            caps[i] = Add(2);
            caps[i].Height = 3;
            reflections[i] = Add(4);
            Canvas.SetTop(reflections[i], Floor + 6);
        }
        Clear();
    }

    public void SetPalette(uint[] colors)
    {
        static LinearGradientBrush Fade(Color color, byte start, byte end)
        {
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            color.A = start;
            brush.GradientStops.Add(new GradientStop { Color = color, Offset = 0 });
            color.A = end;
            brush.GradientStops.Add(new GradientStop { Color = color, Offset = 1 });
            return brush;
        }
        for (int i = 0; i < Count; i++)
        {
            double pos = i * (colors.Length - 1.0) / (Count - 1);
            int from = Math.Min((int)pos, colors.Length - 2);
            byte Blend(int shift)
            {
                double a = (byte)(colors[from] >> shift), b = (byte)(colors[from + 1] >> shift);
                return (byte)(a + (b - a) * (pos - from));
            }
            var color = Color.FromArgb(255, Blend(16), Blend(8), Blend(0));
            columns[i].Background = Fade(color, 255, 110);
            caps[i].Background = new SolidColorBrush(color);
            reflections[i].Background = Fade(color, 48, 0);
        }
    }

    public void Clear()
    {
        Array.Clear(heights);
        Array.Clear(peaks);
        for (int i = 0; i < Count; i++) Place(i);
        active = false;
    }

    private void Place(int i)
    {
        double height = 4 + Range * heights[i];
        columns[i].Height = height;
        columns[i].Opacity = Math.Min(1, 0.5 + heights[i] * 5);
        Canvas.SetTop(columns[i], Floor - height);
        caps[i].Opacity = Math.Min(0.95, peaks[i] * 10);
        Canvas.SetTop(caps[i], Floor - Range * peaks[i] - 14);
        reflections[i].Height = height * 0.24;
    }

    public bool Draw(ReadOnlySpan<float> bands, bool motion)
    {
        if (!active && !bands.ContainsAnyExcept(0f)) return false;
        active = false;
        for (int i = 0; i < Count; i++)
        {
            double target = bands[i];
            if (motion)
            {
                heights[i] += (target - heights[i]) * (target > heights[i] ? 0.58 : 0.15);
                if (heights[i] < 0.002) heights[i] = 0;
                peaks[i] = Math.Max(heights[i], peaks[i] - 0.024);
            }
            else
            {
                heights[i] = target;
                peaks[i] = 0;
            }
            active |= peaks[i] > 0 || heights[i] > 0;
            Place(i);
        }
        return active;
    }
}
