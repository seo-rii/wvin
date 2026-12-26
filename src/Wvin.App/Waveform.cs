using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;
using Wvin.Core;
using static Wvin.App.Layout;

namespace Wvin.App;

/// <summary>One lightweight endpoint meter per visible view. A hidden WinUI window stays loaded.</summary>
internal static class Waveform
{
    public static Grid Preview(Window owner, Session session, Action display, bool compact)
    {
        var bars = new Canvas { Height = compact ? 32 : 44, IsHitTestVisible = false };
        var volume = Note("");
        volume.Width = 70;
        volume.TextAlignment = TextAlignment.Right;
        volume.TextWrapping = TextWrapping.NoWrap;
        volume.VerticalAlignment = VerticalAlignment.Center;
        var expand = new Button
        {
            Content = new FontIcon { Glyph = "\uE740", FontSize = 15 },
            Padding = new Thickness(8)
        };
        Name(expand, "파형 디스플레이");
        ToolTipService.SetToolTip(expand, "파형 디스플레이 열기");
        expand.Click += (_, _) => display();
        var strip = Row(bars, volume);
        strip.ColumnSpacing = 6;
        Name(strip, "실시간 출력 파형");
        ToolTipService.SetToolTip(strip, "선택한 출력의 피크 음량 · dBFS");
        var row = Row(strip, expand);
        row.ColumnSpacing = 10;
        void ApplyPreference() => row.Visibility = session.ShowWaveform ? Visibility.Visible : Visibility.Collapsed;
        ApplyPreference();
        session.WaveformChanged += ApplyPreference;

        var system = new UISettings();
        var accent = new SolidColorBrush();
        void Recolor() => accent.Color = system.GetColorValue(
            bars.ActualTheme == ElementTheme.Dark ? UIColorType.AccentLight2 : UIColorType.AccentDark1);
        bars.ActualThemeChanged += (_, _) => Recolor();
        Recolor();
        for (int i = 0; i < PeakHistory.Count; i++)
        {
            var bar = new Border
            {
                Background = accent, CornerRadius = new CornerRadius(3), Height = bars.Height,
                RenderTransform = new ScaleTransform { CenterY = bars.Height / 2, ScaleY = 0.05 },
                Opacity = 0.25
            };
            bars.Children.Add(bar);
        }
        bars.SizeChanged += (_, _) =>
        {
            double pitch = bars.ActualWidth / PeakHistory.Count;
            for (int i = 0; i < bars.Children.Count; i++)
            {
                var bar = (Border)bars.Children[i];
                bar.Width = pitch * 0.62;
                Canvas.SetLeft(bar, pitch * (i + 0.19));
            }
        };
        Connect(owner, row, session, preview: true, (peaks, _, motion) =>
        {
            for (int i = 0; i < bars.Children.Count; i++)
            {
                var bar = (Border)bars.Children[i];
                var level = motion ? peaks[i] : 0;
                ((ScaleTransform)bar.RenderTransform).ScaleY = Math.Max(2 / bars.Height, level);
                bar.Opacity = (0.32 + 0.68 * Math.Min(1, level * 3)) * Math.Min(1, 0.25 + i / 20.0);
            }
        }, text => volume.Text = text);
        return row;
    }

    public static void Connect(Window owner, FrameworkElement surface, Session session, bool preview,
        Action<PeakHistory, double, bool> draw, Action<string> showLevel)
    {
        var system = new UISettings();
        var peaks = new PeakHistory();
        var timer = surface.DispatcherQueue.CreateTimer();
        var window = owner.AppWindow;
        string? output = null;
        long lastLabel = 0;
        float maximum = 0;
        bool motion = system.AnimationsEnabled;
        bool running = false;
        bool Visible() => surface.IsLoaded && (!preview || session.ShowWaveform) && window.IsVisible &&
            window.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized };
        void Reset()
        {
            peaks.Clear();
            output = session.Device?.Id;
            lastLabel = 0;
            maximum = 0;
            showLevel("—");
            draw(peaks, 0, motion);
        }
        void Update()
        {
            bool visible = Visible();
            if (visible == running && output == session.Device?.Id)
                return;
            running = visible;
            timer.Stop();
            Reset();
            if (running)
            {
                timer.Interval = TimeSpan.FromMilliseconds(16);
                timer.Start();
            }
        }
        timer.Tick += (_, _) =>
        {
            if (!Visible() || output != session.Device?.Id)
            {
                Update();
                return;
            }
            long now = Environment.TickCount64;
            bool redraw = !peaks.Silent;
            float? peak = session.ReadPeak();
            maximum = Math.Max(maximum, peak ?? 0);
            if (now - lastLabel >= 150 || lastLabel == 0)
            {
                motion = system.AnimationsEnabled;
                showLevel(peak is null ? "—" : maximum <= 0.0001f ? "−∞ dBFS" : $"{20 * Math.Log10(maximum):0} dBFS");
                maximum = 0;
                lastLabel = now;
            }
            if (peak is null) peaks.Clear();
            else peaks.Push(peak.Value);
            if (redraw || !peaks.Silent)
                draw(peaks, now / 1000.0, motion);
            int ms = peak is null ? 1000 : !motion ? 250 : peaks.Silent ? 66 : preview ? 33 : 20;
            if (timer.Interval.TotalMilliseconds != ms)
                timer.Interval = TimeSpan.FromMilliseconds(ms);
        };
        surface.Loaded += (_, _) => Update();
        surface.Unloaded += (_, _) => Update();
        window.Changed += (_, e) =>
        {
            if (e.DidVisibilityChange || e.DidPresenterChange || e.DidSizeChange) Update();
        };
        owner.Activated += (_, _) => Update();
        session.Changed += Update;
        if (preview) session.WaveformChanged += Update;
    }
}
