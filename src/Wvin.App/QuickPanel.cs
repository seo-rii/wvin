using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;
using Windows.UI.ViewManagement;
using static Wvin.App.Layout;

namespace Wvin.App;

/// <summary>A reusable flyout window anchored to the work area of the tray's display.</summary>
internal sealed partial class QuickPanel : Window
{
    private readonly Session session;
    private readonly ToggleSwitch enabled = new() { OnContent = "보정 켬", OffContent = "보정 끔", MinWidth = 0 };
    private readonly ComboBox device = new() { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "출력 기기 없음" };
    private readonly EqualizerBands bands;
    private readonly Button reset = new() { Content = new FontIcon { Glyph = "\uE72C", FontSize = 15 }, Padding = new Thickness(7) };
    private readonly TextBlock gain = Note("");
    private readonly Slider balance = new() { Minimum = -100, Maximum = 100, StepFrequency = 1 };
    private readonly TextBlock balanceText = Note("");
    private readonly TextBlock status = Note("");
    private readonly TextBlock preset = Note("");
    private readonly StackPanel page;
    private readonly UISettings uiSettings = new();
    private readonly TranslateTransform slide = new();
    private readonly Stopwatch motion = new();
    private readonly SubclassProc frameProc = BorderlessFrame;
    private double progress, from;
    private PointInt32 anchor;
    private int margin;
    private RectInt32 workArea;
    private bool loading;
    private long dismissed;
    private PointInt32 dismissedAt;
    public bool IsOpen { get; private set; }

    public QuickPanel(Session session, Action openWindow, Action display)
    {
        this.session = session;
        Title = "wvin 빠른 설정";
        SystemBackdrop = new DesktopAcrylicBackdrop();
        AppWindow.IsShownInSwitchers = false;
        var presenter = OverlappedPresenter.CreateForToolWindow();
        presenter.IsResizable = presenter.IsMinimizable = presenter.IsMaximizable = false;
        presenter.IsAlwaysOnTop = true;
        presenter.SetBorderAndTitleBar(false, false);
        AppWindow.SetPresenter(presenter);
        RemoveDialogFrame();

        bands = new EqualizerBands(this, session, compact: true);
        bands.BandHighlighted += text => gain.Text = text;
        Name(enabled, "보정 사용");
        Name(device, "출력 기기");
        Name(balance, "좌우 밸런스");
        Name(reset, "이퀄라이저 초기화");
        ToolTipService.SetToolTip(reset, "모든 밴드를 0 dB로");
        var settings = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 8,
                Children = { new FontIcon { Glyph = "\uE713", FontSize = 16 }, new TextBlock { Text = "전체 설정" } }
            }
        };
        Name(settings, "전체 설정");
        var heading = (StackPanel)XamlReader.Load("""
            <StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                        Orientation="Horizontal" Spacing="3">
                <Border Width="4" Height="12" CornerRadius="2" Background="{ThemeResource AccentFillColorDefaultBrush}"/>
                <Border Width="4" Height="20" CornerRadius="2" Background="{ThemeResource AccentFillColorDefaultBrush}"/>
                <Border Width="4" Height="15" CornerRadius="2" Background="{ThemeResource AccentFillColorDefaultBrush}"/>
                <TextBlock Margin="6,0,0,1" Text="wvin" FontSize="18" FontWeight="SemiBold" VerticalAlignment="Center"/>
            </StackPanel>
            """);
        var equalizer = new TextBlock { Text = "이퀄라이저", FontWeight = FontWeights.SemiBold };
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
            Children = { Waveform.OpenButton(display, compact: true), reset }
        };
        var bandHeader = Row(Row(equalizer, gain), actions);
        bandHeader.Margin = new Thickness(5, 0, 2, 0);
        var card = Card(Stack(bandHeader, bands));
        card.Padding = new Thickness(10, 10, 10, 12);
        var balanceRow = Stack(Row(new TextBlock { Text = "좌우 밸런스", FontWeight = FontWeights.SemiBold }, balanceText), balance);
        balanceRow.Spacing = 3;
        var output = Stack(device, preset);
        output.Spacing = 5;
        var controls = Stack(Row(heading, enabled), output, card, balanceRow);
        controls.Padding = new Thickness(18, 10, 18, 9);
        controls.Spacing = 12;
        var footer = Card(Row(status, settings));
        footer.CornerRadius = new CornerRadius(0);
        footer.BorderThickness = new Thickness(0, 1, 0, 0);
        footer.Padding = new Thickness(18, 10, 18, 10);
        page = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Top, RenderTransform = slide, Children = { controls, footer }
        };
        var scroll = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Content = scroll;
        page.SizeChanged += (_, e) =>
        {
            if (workArea.Width > 0)
                Position(e.NewSize.Height);
        };
        settings.Click += (_, _) => openWindow();
        reset.Click += (_, _) => { bands.Reset(); gain.Text = ""; };
        enabled.Toggled += (_, _) =>
        {
            if (!loading)
                session.Update(p => p with { Enabled = enabled.IsOn });
        };
        balance.ValueChanged += (_, e) =>
        {
            if (!loading)
                session.Update(p => p with { Balance = e.NewValue / 100 });
        };
        device.SelectionChanged += (_, _) =>
        {
            if (!loading && device.SelectedIndex >= 0)
            {
                gain.Text = "";
                session.Select(session.Devices[device.SelectedIndex]);
            }
        };
        session.Changed += () => { if (AppWindow.IsVisible) Render(); };
        scroll.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Escape)
            {
                e.Handled = true;
                Dismiss();
            }
        };
        AppWindow.Closing += (_, e) =>
        {
            if (session.IsShuttingDown) return;
            e.Cancel = true;
            Dismiss();
        };
        Activated += (_, e) =>
        {
            if (e.WindowActivationState != WindowActivationState.Deactivated || !IsOpen)
                return;
            GetCursorPos(out dismissedAt);
            dismissed = Environment.TickCount64;
            Dismiss();
        };
    }

    // Clicking the tray icon can deactivate the window before Explorer sends the click.
    public bool JustDismissedAtTray => Environment.TickCount64 - dismissed < 400 &&
        GetCursorPos(out var at) && Math.Abs(at.X - dismissedAt.X) < 8 && Math.Abs(at.Y - dismissedAt.Y) < 8;

    public void Dismiss()
    {
        if (IsOpen)
            Animate(open: false);
    }

    public void ShowAtTray()
    {
        gain.Text = "";
        Render();
        GetCursorPos(out var at);
        workArea = DisplayArea.GetFromPoint(at, DisplayAreaFallback.Nearest).WorkArea;
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        // Move onto the right monitor before measuring in its scale.
        if (!AppWindow.IsVisible)
            AppWindow.Move(new PointInt32(workArea.X, workArea.Y));
        Position(page.ActualHeight > 0 ? page.ActualHeight : 426);
        Animate(open: true);
        AppWindow.Show();
        Activate();
        SetForegroundWindow(hwnd);
        enabled.Focus(FocusState.Programmatic);
    }

    private void Position(double contentHeight)
    {
        double scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        margin = (int)Math.Round(12 * scale);
        int width = Math.Min((int)Math.Round(424 * scale), workArea.Width - 2 * margin);
        int height = Math.Min((int)Math.Ceiling(contentHeight * scale), workArea.Height - 2 * margin);
        int x = workArea.X + workArea.Width - width - margin;
        int y = workArea.Y + workArea.Height - height - margin;
        anchor = new PointInt32(x, y);
        AppWindow.MoveAndResize(new RectInt32(x, y + Offset, width, height));
    }

    private int Offset => (int)Math.Round(margin * (1 - progress));

    // Keep the acrylic frame above the taskbar. The controls travel a little farther inside it.
    private void Animate(bool open)
    {
        IsOpen = open;
        page.IsHitTestVisible = open;
        from = progress;
        motion.Reset();
        CompositionTarget.Rendering -= OnFrame;
        if (!uiSettings.AnimationsEnabled || (open ? from == 1 : from == 0))
        {
            SetProgress(open ? 1 : 0);
            return;
        }
        SetProgress(progress);
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, object args)
    {
        // Start the clock on the first rendered frame, after WinUI has loaded the controls.
        if (!motion.IsRunning)
            motion.Start();
        double time = Math.Min(1, motion.Elapsed.TotalMilliseconds / (IsOpen ? 190 : 115));
        if (time >= 1)
        {
            CompositionTarget.Rendering -= OnFrame;
            motion.Stop();
        }
        SetProgress(IsOpen ? 1 - (1 - from) * Math.Pow(1 - time, 3) : from * (1 - time * time));
    }

    private void SetProgress(double value)
    {
        progress = value;
        page.Opacity = Math.Min(1, value * 1.3);
        slide.Y = 16 * (1 - value);
        var target = new PointInt32(anchor.X, anchor.Y + Offset);
        if (AppWindow.Position.Y != target.Y)
            AppWindow.Move(target);
        if (!IsOpen && value == 0)
            AppWindow.Hide();
    }

    private void Render()
    {
        loading = true;
        try
        {
            var p = session.Profile;
            ShowDevices(device, session);
            device.IsEnabled = enabled.IsEnabled = balance.IsEnabled = reset.IsEnabled = session.Device is not null;
            enabled.IsOn = p.Enabled;
            preset.Visibility = p.Headphone is null ? Visibility.Collapsed : Visibility.Visible;
            preset.Text = $"{(session.Automatic ? "자동" : "수동")}  ·  {p.Headphone}  ·  {p.CorrectionStrength:P0}";
            bands.Show(p);
            balance.Value = p.Balance * 100;
            balanceText.Text = p.Balance == 0 ? "가운데" : $"{(p.Balance < 0 ? "왼쪽" : "오른쪽")} {Math.Abs(p.Balance) * 100:0}%";
            status.Text = session.Problem ?? session.EngineText;
        }
        finally { loading = false; }
    }

    private void RemoveDialogFrame()
    {
        // A non-resizable WinUI tool presenter can keep a classic raised dialog frame
        // even after SetBorderAndTitleBar(false, false). It sits outside the XAML tree.
        nint hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        // AppWindow reasserts the style on activation. Give its non-client area to the
        // acrylic surface instead. The panel has neither a title bar nor resize handles.
        SetWindowSubclass(hwnd, frameProc, 1, 0);
        Closed += (_, _) => RemoveWindowSubclass(hwnd, frameProc, 1);
        const uint frameChanged = 0x20, noMoveSizeZOrderOrActivate = 0x17;
        SetWindowPos(hwnd, 0, 0, 0, 0, 0, frameChanged | noMoveSizeZOrderOrActivate);
        int rounded = 2, noColor = -2; // DWMWCP_ROUND, DWMWA_COLOR_NONE
        DwmSetWindowAttribute(hwnd, 33, ref rounded, sizeof(int));
        DwmSetWindowAttribute(hwnd, 34, ref noColor, sizeof(int));
    }

    private delegate nint SubclassProc(nint window, uint message, nint w, nint l, nuint id, nuint data);
    private static nint BorderlessFrame(nint window, uint message, nint w, nint l, nuint id, nuint data) =>
        message switch
        {
            0x83 => 0, // WM_NCCALCSIZE: all pixels belong to the client
            0x85 => 0, // WM_NCPAINT
            0x86 => DefSubclassProc(window, message, w, -1), // WM_NCACTIVATE without repainting the edge
            _ => DefSubclassProc(window, message, w, l)
        };

    [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(nint hwnd, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32.dll")] private static extern bool RemoveWindowSubclass(nint hwnd, SubclassProc proc, nuint id);
    [DllImport("comctl32.dll")] private static extern nint DefSubclassProc(nint hwnd, uint message, nint w, nint l);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out PointInt32 point);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
