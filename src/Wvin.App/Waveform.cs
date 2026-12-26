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
    public static Image Backdrop(Window owner, Session session, double height)
    {
        const int width = PeakHistory.Count, rows = 48;
        var bitmap = new WriteableBitmap(width, rows);
        var pixels = new byte[width * rows * 4];
        var system = new UISettings();
        var accessibility = new AccessibilitySettings();
        var image = new Image
        {
            Height = height, VerticalAlignment = VerticalAlignment.Top, Stretch = Stretch.Fill,
            IsHitTestVisible = false, Source = bitmap
        };
        Connect(owner, image, session, (peaks, _, motion) =>
        {
            if (!motion || peaks.Silent || accessibility.HighContrast)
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
                    int pos = (y * width + x) * 4;
                    pixels[pos] = (byte)(accent.B * alpha / 255);
                    pixels[pos + 1] = (byte)(accent.G * alpha / 255);
                    pixels[pos + 2] = (byte)(accent.R * alpha / 255);
                    pixels[pos + 3] = (byte)alpha;
                }
            }
            using var buffer = bitmap.PixelBuffer.AsStream();
            buffer.Write(pixels);
            bitmap.Invalidate();
            image.Opacity = 1;
        });
        return image;
    }

    /// <summary>Hidden WinUI windows stay loaded. Stop both meters when their view goes away.</summary>
    public static Action Connect(Window owner, FrameworkElement surface, Session session,
        Action<PeakHistory, double, bool> draw, WaveArtwork? display = null, Action<string>? showLevel = null)
    {
        var system = new UISettings();
        var peaks = new PeakHistory();
        var timer = surface.DispatcherQueue.CreateTimer();
        var window = owner.AppWindow;
        IReadOnlyList<AudioDevice>? endpoints = null;
        AudioDevices.OutputSpectrum? spectrum = null;
        var bands = new float[SpectrumAnalyzer.BandCount];
        string? output = null;
        long lastLabel = 0;
        float maximum = 0;
        bool motion = system.AnimationsEnabled;
        bool running = false;
        bool Visible() => !session.IsShuttingDown && surface.IsLoaded && (display is not null || session.ShowWaveform) && window.IsVisible &&
            window.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized };

        void Restart()
        {
            timer.Stop();
            spectrum?.Dispose();
            spectrum = null;
            peaks.Clear();
            endpoints = session.Devices;
            output = session.Device?.Id;
            lastLabel = 0;
            maximum = 0;
            showLevel?.Invoke("—");
            display?.ClearSpectrum();
            if (display?.SpectrumMode != true) draw(peaks, 0, motion);
            running = Visible();
            if (!running) return;
            if (display?.SpectrumMode == true && output is not null)
                spectrum = new AudioDevices.OutputSpectrum(output);
            timer.Interval = TimeSpan.FromMilliseconds(16);
            timer.Start();
        }
        void Update()
        {
            if (Visible() != running || output != session.Device?.Id ||
                (spectrum is not null && endpoints != session.Devices)) Restart();
        }
        timer.Tick += (_, _) =>
        {
            if (!Visible() || output != session.Device?.Id)
            {
                Update();
                return;
            }
            long now = Environment.TickCount64;
            float? peak = session.ReadPeak();
            maximum = Math.Max(maximum, peak ?? 0);
            bool valid = spectrum?.Read(bands) ?? true;
            if (now - lastLabel >= 150 || lastLabel == 0)
            {
                motion = system.AnimationsEnabled;
                showLevel?.Invoke(!valid ? "주파수 분석 불가" : peak is null ? "—" :
                    maximum <= 0.0001f ? "−∞ dBFS" : $"{20 * Math.Log10(maximum):0} dBFS");
                maximum = 0;
                lastLabel = now;
            }
            int ms;
            if (spectrum is not null)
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
        if (display is null) session.WaveformChanged += Update;
        return Restart;
    }
}
