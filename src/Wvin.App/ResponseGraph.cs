using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.ViewManagement;
using Wvin.Core;

namespace Wvin.App;

/// <summary>Combined EQ response, 20 Hz to 20 kHz, ±15 dB.</summary>
internal sealed partial class ResponseGraph : Grid
{
    private const double Range = 15;
    private readonly Canvas canvas = new();
    private readonly UISettings system = new();
    private DspSettings? settings;

    public ResponseGraph()
    {
        Height = 190;
        Children.Add(canvas);
        AutomationProperties.SetName(this, "주파수 응답 그래프");
        SizeChanged += (_, _) => Draw();
        ActualThemeChanged += (_, _) => Draw();
    }

    public void Show(DspSettings value)
    {
        settings = value;
        Draw();
    }

    private void Draw()
    {
        canvas.Children.Clear();
        double width = ActualWidth, height = ActualHeight - 18;
        if (settings is null || width < 50 || height < 50)
            return;
        double X(double hz) => width * Math.Log(hz / 20) / Math.Log(1000);
        double Y(double db) => height * (0.5 - Math.Clamp(db, -Range, Range) / (2 * Range));

        var grid = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128));
        foreach (double db in new[] { -10.0, 0, 10 })
        {
            canvas.Children.Add(new Line { X1 = 0, X2 = width, Y1 = Y(db), Y2 = Y(db), Stroke = grid, StrokeThickness = db == 0 ? 2 : 1 });
            Label($"{db:+0;-0;0} dB", 2, Y(db) - 16);
        }
        foreach (var (hz, name) in new[] { (100.0, "100"), (1000.0, "1k"), (10000.0, "10k") })
        {
            canvas.Children.Add(new Line { X1 = X(hz), X2 = X(hz), Y1 = 0, Y2 = height, Stroke = grid, StrokeThickness = 1 });
            Label(name, X(hz) - 8, height + 1);
        }

        var line = new PointCollection();
        for (int i = 0; i < settings.BandsDb.Length; i++)
            line.Add(new Point(X(DspSettings.BandHz(i)), Y(settings.BandsDb[i])));
        var area = new PointCollection();
        area.Add(new Point(0, Y(0)));
        foreach (var point in line)
            area.Add(point);
        area.Add(new Point(width, Y(0)));

        var accent = system.GetColorValue(ActualTheme == ElementTheme.Dark ? UIColorType.AccentLight2 : UIColorType.AccentDark1);
        double strength = settings.Enabled ? 1 : 0.35;
        canvas.Children.Add(new Polygon { Points = area, Fill = new SolidColorBrush(accent), Opacity = 0.16 * strength });
        canvas.Children.Add(new Polyline
        {
            Points = line,
            Stroke = new SolidColorBrush(accent),
            StrokeThickness = 2.5,
            StrokeLineJoin = PenLineJoin.Round,
            Opacity = strength
        });
    }

    private void Label(string text, double x, double y)
    {
        var label = new TextBlock { Text = text, FontSize = 11, Opacity = 0.65 };
        Canvas.SetLeft(label, x);
        Canvas.SetTop(label, y);
        canvas.Children.Add(label);
    }
}
