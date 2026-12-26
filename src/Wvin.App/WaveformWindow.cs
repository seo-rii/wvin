using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.Win32;
using Windows.Graphics;
using Windows.System;
using Windows.UI.ViewManagement;
using static Wvin.App.Layout;

namespace Wvin.App;

/// <summary>Resizable, independent display with a quiet, auto-hiding control strip.</summary>
internal sealed partial class WaveformWindow : Window
{
    private readonly OverlappedPresenter floating = OverlappedPresenter.Create();
    private readonly WaveArtwork artwork = new();
    private readonly Grid root = new() { RequestedTheme = ElementTheme.Dark, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
    private readonly UISettings system = new();
    private readonly TextBlock level = Note("");
    private readonly TextBlock device = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Button full = Icon("\uE740", "전체 화면 (F11)");
    private readonly Button colors = Icon("\uE790", "색상 바꾸기");
    private readonly Button mode = new() { MinWidth = 98, Height = 38 };
    private readonly Border toolbar;
    private int palette;
    private bool hovering;
    private bool Full => AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen;

    public WaveformWindow(Session session)
    {
        Title = "wvin 파형 디스플레이";
        floating.SetBorderAndTitleBar(true, false);
        floating.PreferredMinimumWidth = 410;
        floating.PreferredMinimumHeight = 200;
        AppWindow.SetPresenter(floating);
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        int width = Math.Min(area.Width, Math.Min(1240, Math.Max(640, area.Width * 2 / 3)));
        int height = Math.Min(area.Height, width / 2);
        AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
        var close = Icon("\uE8BB", "디스플레이 닫기 (Esc)");
        close.Click += (_, _) => Dismiss();
        full.Click += (_, _) => ToggleFull();
        using var preferences = Registry.CurrentUser.OpenSubKey(@"Software\wvin");
        SetPalette(preferences?.GetValue("WaveColor") is int n && n >= 0 && n < WaveArtwork.PaletteCount ? n : 0);
        colors.Click += (_, _) =>
        {
            SetPalette((palette + 1) % WaveArtwork.PaletteCount);
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\wvin");
            key.SetValue("WaveColor", palette);
        };
        void Output() => device.Text = session.Device?.Name ?? "출력 기기 없음";
        session.Changed += Output;
        Output();
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6, Children = { mode, colors, full, close }
        };
        toolbar = Card(Row(new StackPanel { Children = { device, level } }, buttons));
        toolbar.Padding = new Thickness(14, 9, 10, 9);
        toolbar.Margin = new Thickness(14);
        toolbar.MaxWidth = 580;
        toolbar.Background = new SolidColorBrush(global::Windows.UI.Color.FromArgb(208, 19, 22, 34));
        toolbar.VerticalAlignment = VerticalAlignment.Bottom;
        toolbar.CornerRadius = new CornerRadius(14);
        root.Children.Add(artwork.Surface);
        root.Children.Add(toolbar);
        Content = root;

        SetMode(preferences?.GetValue("SpectrumMode") is 1);
        level.TextWrapping = TextWrapping.NoWrap;
        level.TextTrimming = TextTrimming.CharacterEllipsis;
        var restart = Waveform.Connect(this, root, session, artwork.Draw, artwork,
            text => level.Text = $"{(artwork.SpectrumMode ? "이퀄라이저" : "파형")}  ·  {text}");
        void ToggleMode()
        {
            SetMode(!artwork.SpectrumMode);
            restart();
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\wvin");
            key.SetValue("SpectrumMode", artwork.SpectrumMode ? 1 : 0);
        }

        var idle = DispatcherQueue.CreateTimer();
        idle.Interval = TimeSpan.FromSeconds(2.4);
        idle.IsRepeating = false;
        idle.Tick += (_, _) =>
        {
            if (hovering) return;
            toolbar.Opacity = 0;
            toolbar.IsHitTestVisible = false;
        };
        void Reveal()
        {
            idle.Stop();
            toolbar.IsHitTestVisible = true;
            toolbar.Opacity = 1;
            idle.Start();
        }
        mode.Click += (_, _) => { ToggleMode(); Reveal(); };
        toolbar.PointerEntered += (_, _) => hovering = true;
        toolbar.PointerExited += (_, _) => { hovering = false; Reveal(); };
        root.PointerMoved += (_, _) => Reveal();
        root.PointerPressed += (_, e) =>
        {
            Reveal();
            var point = e.GetCurrentPoint(root);
            if (Full || point.Position.Y > 52 || !point.Properties.IsLeftButtonPressed) return;
            ReleaseCapture();
            SendMessageW(WinRT.Interop.WindowNative.GetWindowHandle(this), 0xA1, 2, 0); // HTCAPTION
        };
        root.DoubleTapped += (_, e) => { if (!hovering) ToggleFull(); };
        root.KeyDown += (_, e) =>
        {
            Reveal();
            if (e.KeyStatus.WasKeyDown && e.Key is VirtualKey.M or VirtualKey.F11 or VirtualKey.Escape) return;
            if (e.Key == VirtualKey.F11 || (e.Key == VirtualKey.Escape && Full)) ToggleFull();
            else if (e.Key == VirtualKey.M) ToggleMode();
            else if (e.Key == VirtualKey.Escape) Dismiss();
            else return;
            e.Handled = true;
        };
        root.GotFocus += (_, _) => Reveal();
        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated) return;
            hovering = false;
            Reveal();
        };
        AppWindow.Closing += (_, e) =>
        {
            if (session.IsShuttingDown) return;
            e.Cancel = true;
            Dismiss();
        };
    }

    private void SetMode(bool spectrum)
    {
        artwork.SpectrumMode = spectrum;
        mode.Content = spectrum ? "파형" : "이퀄라이저";
        Name(mode, spectrum ? "파형으로 전환" : "이퀄라이저로 전환");
        ToolTipService.SetToolTip(mode, spectrum ? "파형으로 전환 (M)" :
            "이퀄라이저로 전환 (M) · 선택한 출력의 재생 소리를 저장 없이 분석합니다.");
    }

    private static Button Icon(string glyph, string name)
    {
        var button = new Button { Content = new FontIcon { Glyph = glyph, FontSize = 16 }, Padding = new Thickness(10) };
        Name(button, name);
        ToolTipService.SetToolTip(button, name);
        return button;
    }

    private void SetPalette(int index)
    {
        palette = index;
        string label = $"색상 바꾸기 · {artwork.SetPalette(index)}";
        Name(colors, label);
        ToolTipService.SetToolTip(colors, label);
    }

    public void ShowDisplay()
    {
        toolbar.OpacityTransition = system.AnimationsEnabled
            ? new ScalarTransition { Duration = TimeSpan.FromMilliseconds(270) } : null;
        if (!Full && floating.State == OverlappedPresenterState.Minimized) floating.Restore();
        AppWindow.Show();
        Activate();
        colors.Focus(FocusState.Programmatic);
    }

    private void ToggleFull()
    {
        if (Full) AppWindow.SetPresenter(floating);
        else AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        string label = Full ? "전체 화면 종료 (F11)" : "전체 화면 (F11)";
        Name(full, label);
        ToolTipService.SetToolTip(full, label);
        ((FontIcon)full.Content).Glyph = Full ? "\uE73F" : "\uE740";
    }

    public void Dismiss()
    {
        if (Full) ToggleFull();
        AppWindow.Hide();
    }

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern nint SendMessageW(nint window, uint msg, nint w, nint l);
}
