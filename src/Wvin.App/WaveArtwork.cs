using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;
using Wvin.Core;
using Curve = Microsoft.UI.Xaml.Shapes.Path;

namespace Wvin.App;

/// <summary>Layered splines for the display window. Their envelope follows the real output peaks.</summary>
internal sealed class WaveArtwork
{
    private const int Segments = 32, Strands = 15;
    private const double Width = 1200, Middle = 260;
    private readonly BezierSegment[,] curves = new BezierSegment[Strands, Segments];
    private readonly LinearGradientBrush ink = new() { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
    private readonly RadialGradientBrush sky = new() { RadiusX = 0.66, RadiusY = 0.68 };
    private readonly Canvas canvas = new() { Width = Width, Height = Middle * 2 };
    private readonly SpectrumArtwork spectrum = new();
    private readonly Viewbox view = new() { Stretch = Stretch.Fill };
    public bool SpectrumMode
    {
        get => view.Child == spectrum.Surface;
        set => view.Child = value ? spectrum.Surface : canvas;
    }

    public void ClearSpectrum() => spectrum.Clear();
    public bool DrawSpectrum(ReadOnlySpan<float> bands, bool motion) => spectrum.Draw(bands, motion);
    private static readonly (string Name, uint Sky, uint[] Ink)[] palettes =
    [
        ("오로라", 0x123350, [0x42F5D1, 0x6DE7FF, 0x99A8FF, 0xD5A0FF, 0xFE92D5]),
        ("노을", 0x492037, [0xBD8BFF, 0xFF8EB4, 0xFFAE89, 0xFFDA90, 0xFF806A]),
        ("심해", 0x06343D, [0x508BFF, 0x38CAFA, 0x82FFEC, 0x7AF3C2, 0xAFFA7A])
    ];
    public Grid Surface { get; } = new() { IsHitTestVisible = false };
    public static int PaletteCount => palettes.Length;

    public WaveArtwork()
    {
        Surface.Background = sky;
        view.Child = canvas;
        Surface.Children.Add(view);
        for (int j = 0; j < Strands; j++)
        {
            var figure = new PathFigure { StartPoint = new Point(0, Middle), IsClosed = false, IsFilled = false };
            for (int i = 0; i < Segments; i++)
            {
                curves[j, i] = new BezierSegment();
                figure.Segments.Add(curves[j, i]);
            }
            var geometry = new PathGeometry { Figures = { figure } };
            bool lead = j == Strands / 2;
            canvas.Children.Add(new Curve
            {
                Data = geometry, Stroke = ink,
                StrokeThickness = lead ? 2.6 : 1.35,
                Opacity = lead ? 1 : j % 7 == 0 ? 0.52 : 0.24
            });
        }
        Draw(new PeakHistory(), 0, false);
    }

    public string SetPalette(int index)
    {
        var (name, background, colors) = palettes[index];
        spectrum.SetPalette(colors);
        static Color Rgb(uint rgb, byte a = 255) =>
            Color.FromArgb(a, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        sky.GradientStops.Clear();
        sky.GradientStops.Add(new GradientStop { Color = Rgb(background), Offset = 0 });
        sky.GradientStops.Add(new GradientStop { Color = Rgb(0x060812), Offset = 1 });
        ink.GradientStops.Clear();
        void Add(double x, uint rgb, byte alpha = 255) =>
            ink.GradientStops.Add(new GradientStop { Color = Rgb(rgb, alpha), Offset = x });
        Add(0, colors[0], 0);
        for (int i = 0; i < colors.Length; i++)
            Add(0.13 + i * 0.74 / (colors.Length - 1), colors[i]);
        Add(1, colors[^1], 0);
        return name;
    }

    public void Draw(PeakHistory peaks, double time, bool motion)
    {
        // Overlapping bands of history keep attacks distinct without moving individual PCM samples.
        Span<double> envelope = stackalloc double[Segments + 1];
        double recent = peaks[PeakHistory.Count - 1];
        for (int i = 1; i < Segments; i++)
        {
            int pos = i * PeakHistory.Count / Segments;
            double level = (peaks[pos - 2] + 2 * peaks[pos] + peaks[pos + 2]) / 4;
            double edge = Math.Sin(Math.PI * i / Segments);
            envelope[i] = Middle * edge * Math.Min(0.94, 1.35 * level + 0.35 * recent);
        }
        envelope[0] = envelope[Segments] = 0;
        double t = motion ? time : 0;
        Span<double> y = stackalloc double[Segments + 1];
        const double dx = Width / Segments;
        for (int j = 0; j < Strands; j++)
        {
            double s = 2.0 * j / (Strands - 1) - 1;
            for (int i = 0; i <= Segments; i++)
            {
                double x = i * Math.Tau / Segments;
                double ripple = 0.57 * Math.Sin(2.2 * x - t * 1.5 + s * 1.7) +
                    0.29 * Math.Sin(4.3 * x + t * 2.1 - s * 1.2) +
                    0.14 * Math.Cos(7 * x - t * 2.8 + s * 3);
                y[i] = Middle + envelope[i] * ripple;
            }
            // Convert Catmull-Rom knots into cubic Beziers, reusing all native geometry.
            for (int i = 0; i < Segments; i++)
            {
                var segment = curves[j, i];
                double left = (y[i + 1] - y[Math.Max(0, i - 1)]) / 6;
                double right = (y[Math.Min(Segments, i + 2)] - y[i]) / 6;
                segment.Point1 = new Point((i + 1.0 / 3) * dx, y[i] + left);
                segment.Point2 = new Point((i + 2.0 / 3) * dx, y[i + 1] - right);
                segment.Point3 = new Point((i + 1) * dx, y[i + 1]);
            }
        }
    }
}
