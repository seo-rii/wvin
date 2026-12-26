using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI.ViewManagement;
using Wvin.Core;
using Wvin.Windows;
using static Wvin.App.Layout;

namespace Wvin.App;

internal static class Waveform
{
    public static Button OpenButton(Action display, bool compact)
    {
        var icon = new FontIcon { Glyph = "\uE740", FontSize = 15 };
        var expand = new Button
        {
            Content = compact ? icon : new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 8,
                Children = { icon, new TextBlock { Text = "디스플레이" } }
            },
            Padding = compact ? new Thickness(7) : new Thickness(12, 5, 12, 6)
        };
        Name(expand, "파형 디스플레이");
        ToolTipService.SetToolTip(expand, "파형 · 이퀄라이저 디스플레이 열기");
        expand.Click += (_, _) => display();
        return expand;
    }

    // A small, soft-edged alpha field stretched behind the sliders. No hit targets or extra layout row.
    public static Image Backdrop(Window owner, Session session, double height, bool compact)
    {
        const int width = PeakHistory.Count, rows = 48;
        var bitmap = new WriteableBitmap(width, rows);
        var pixels = new byte[width * rows * 4];
        var system = new UISettings();
        var image = new Image
        {
            Height = height, VerticalAlignment = VerticalAlignment.Top, Stretch = Stretch.Fill,
            IsHitTestVisible = false, Source = bitmap
        };
        void Present()
        {
            using var buffer = bitmap.PixelBuffer.AsStream();
            buffer.Write(pixels);
            bitmap.Invalidate();
            image.Opacity = 1;
        }

        var heights = new double[Profile.SliderHz.Length];
        void DrawBars(float[]? levels)
        {
            if (levels is null)
            {
                Array.Clear(heights);
                image.Opacity = 0;
                return;
            }
            bool active = false;
            for (int i = 0; i < heights.Length; i++)
            {
                double target = SpectrumAnalyzer.SliderLevel(levels, i);
                heights[i] += (target - heights[i]) * (target > heights[i] ? 0.65 : 0.18);
                if (heights[i] < 0.005) heights[i] = 0;
                active |= heights[i] > 0;
            }
            if (!active)
            {
                image.Opacity = 0;
                return;
            }
            bool dark = image.ActualTheme == ElementTheme.Dark;
            var accent = system.GetColorValue(dark ? UIColorType.AccentLight2 : UIColorType.AccentDark1);
            for (int x = 0; x < width; x++)
            {
                double column = (x + 0.5) * heights.Length / width;
                double value = heights[(int)column];
                double distance = Math.Abs(column % 1 - 0.5);
                double edge = Math.Clamp((0.43 - distance) / 0.17, 0, 1);
                for (int y = 0; y < rows; y++)
                {
                    double up = 1 - (y + 0.5) / rows;
                    double top = Math.Clamp((value - up + 0.035) / 0.08, 0, 1);
                    double fade = Math.Min(1, up * 12) * Math.Min(1, value * 10);
                    double glow = 0.55 + 0.45 * Math.Min(1, up / Math.Max(0.01, value));
                    int alpha = (int)((dark ? 84 : 64) * edge * top * fade * glow);
                    SetPixel(x, y, accent, alpha);
                }
            }
            Present();
        }
        void SetPixel(int x, int y, global::Windows.UI.Color accent, int alpha)
        {
            int pos = (y * width + x) * 4;
            pixels[pos] = (byte)(accent.B * alpha / 255);
            pixels[pos + 1] = (byte)(accent.G * alpha / 255);
            pixels[pos + 2] = (byte)(accent.R * alpha / 255);
            pixels[pos + 3] = (byte)alpha;
        }
        Connect(owner, image, session, (peaks, _, motion) =>
        {
            if (!motion || peaks.Silent)
            {
                image.Opacity = 0;
                return;
            }
            bool dark = image.ActualTheme == ElementTheme.Dark;
            var accent = system.GetColorValue(dark ? UIColorType.AccentLight2 : UIColorType.AccentDark1);
            for (int x = 0; x < width; x++)
            {
                double envelope = (peaks[Math.Max(x - 1, 0)] + 2 * peaks[x] + peaks[Math.Min(x + 1, width - 1)]) / 4;
                double edge = Math.Min(1, Math.Min(x, width - 1 - x) / 8.0);
                double strength = edge * Math.Min(1, envelope * 4) * (dark ? 58 : 44);
                for (int y = 0; y < rows; y++)
                {
                    double distance = Math.Abs((2.0 * y + 1) / rows - 1);
                    double fade = Math.Clamp((envelope + 0.1 - distance) / 0.24, 0, 1);
                    int alpha = (int)(strength * fade * (1 - 0.45 * distance));
                    SetPixel(x, y, accent, alpha);
                }
            }
            Present();
        }, drawBars: DrawBars, compact: compact);
        return image;
    }

    /// <summary>Hidden WinUI windows stay loaded. Stop both meters when their view goes away.</summary>
    public static Action Connect(Window owner, FrameworkElement surface, Session session,
        Action<PeakHistory, double, bool> draw, WaveArtwork? display = null, Action<string>? showLevel = null,
        Action<float[]?>? drawBars = null, bool compact = false)
    {
        var system = new UISettings();
        var contrast = new AccessibilitySettings();
        var peaks = new PeakHistory();
        var timer = surface.DispatcherQueue.CreateTimer();
        var window = owner.AppWindow;
        IReadOnlyList<AudioDevice>? endpoints = null;
        bool spectrum = false;
        var bands = new float[SpectrumAnalyzer.BandCount];
        string? output = null;
        long lastLabel = 0;
        float maximum = 0;
        bool motion = system.AnimationsEnabled;
        bool running = false;
        bool inView = true;
        bool Visible() => !session.IsShuttingDown && inView && surface.IsLoaded &&
            (display is not null || (session.ShowWaveform && system.AnimationsEnabled && !contrast.HighContrast)) && window.IsVisible &&
            window.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized };

        void Restart()
        {
            timer.Stop();
            drawBars?.Invoke(null);
            peaks.Clear();
            endpoints = session.Devices;
            output = session.Device?.Id;
            lastLabel = 0;
            maximum = 0;
            showLevel?.Invoke("—");
            display?.ClearSpectrum();
            if (display?.SpectrumMode != true) draw(peaks, 0, motion);
            running = Visible();
            spectrum = running && (display?.SpectrumMode ?? (compact ? session.TraySpectrum : session.MainSpectrum));
            session.SetSpectrumVisible(surface, spectrum);
            if (!running) return;
            timer.Interval = TimeSpan.FromMilliseconds(16);
            timer.Start();
        }
        void Update()
        {
            if (Visible() != running || output != session.Device?.Id ||
                (spectrum && endpoints != session.Devices)) Restart();
        }
        timer.Tick += (_, _) =>
        {
            if (!Visible() || output != session.Device?.Id)
            {
                Update();
                return;
            }
            long now = Environment.TickCount64;
            float? peak = display is null && spectrum ? null : session.ReadPeak();
            maximum = Math.Max(maximum, peak ?? 0);
            bool valid = !spectrum || session.ReadSpectrum(bands);
            if (now - lastLabel >= 150 || lastLabel == 0)
            {
                motion = system.AnimationsEnabled;
                showLevel?.Invoke(!valid ? "주파수 분석 불가" : peak is null ? "—" :
                    maximum <= 0.0001f ? "−∞ dBFS" : $"{20 * Math.Log10(maximum):0} dBFS");
                maximum = 0;
                lastLabel = now;
            }
            int ms;
            if (spectrum && display is null)
            {
                drawBars!(valid ? bands : null);
                ms = valid ? 33 : 1000;
            }
            else if (spectrum)
            {
                bool active = display!.DrawSpectrum(bands, motion);
                ms = !valid ? 1000 : !motion ? 250 : active ? 20 : 66;
            }
            else
            {
                bool redraw = !peaks.Silent;
                if (peak is null) peaks.Clear();
                else peaks.Push(peak.Value);
                if (redraw || !peaks.Silent) draw(peaks, now / 1000.0, motion);
                ms = peak is null ? 1000 : !motion ? 250 : peaks.Silent ? 66 : display is null ? 33 : 20;
            }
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
        if (display is null)
        {
            // The equalizer can scroll completely out of the settings window.
            surface.EffectiveViewportChanged += (_, args) =>
            {
                var view = args.EffectiveViewport;
                inView = view.Width > 0 && view.Height > 0 && view.Bottom > 0 && view.Y < surface.Height;
                Update();
            };
            session.WaveformChanged += Restart;
            // HighContrastChanged subscription can fail for an unpackaged WinUI desktop app.
            // Recheck settings on theme changes and activation, and before each visible frame.
            surface.ActualThemeChanged += (_, _) => Update();
        }
        return Restart;
    }
}
