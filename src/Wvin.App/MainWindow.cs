using System.Runtime.InteropServices;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.Win32;
using Windows.Graphics;
using Wvin.Core;

namespace Wvin.App;

internal sealed partial class MainWindow : Window
{
    private readonly Session session;
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly HeadphoneCatalog catalog;
    private IReadOnlyList<Headphone>? headphones;
    private bool loading; // controls are being filled from the profile, not by the user

    private readonly ComboBox device = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ToggleSwitch enabled = new() { OnContent = "켬", OffContent = "끔", MinWidth = 0 };
    private readonly InfoBar notice = new() { IsClosable = false };
    private readonly Button setUp = new() { Content = "이 기기에 설정" };
    private readonly ResponseGraph graph = new();
    private readonly AutoSuggestBox search = new() { PlaceholderText = "헤드폰 이름 검색", QueryIcon = new SymbolIcon(Symbol.Find) };
    private readonly TextBlock headphone = Note("");
    private readonly Button clear = new() { Content = "지우기" };
    private readonly Slider strength = new() { Minimum = 0, Maximum = 100, StepFrequency = 5 };
    private readonly Slider[] sliders = [.. Profile.SliderHz.Select(_ => new Slider
    {
        Orientation = Orientation.Vertical, Minimum = -12, Maximum = 12, StepFrequency = 0.5, Height = 150,
        HorizontalAlignment = HorizontalAlignment.Center, TickFrequency = 12, TickPlacement = TickPlacement.Outside
    })];
    private readonly ToggleSwitch autoPreamp = new() { OnContent = "자동", OffContent = "직접", MinWidth = 0 };
    private readonly Slider preamp = new() { Minimum = -24, Maximum = 6, StepFrequency = 0.5 };
    private readonly TextBlock preampValue = Note("");
    private readonly Slider balance = new() { Minimum = -100, Maximum = 100, StepFrequency = 1, TickFrequency = 100, TickPlacement = TickPlacement.Outside };
    private readonly ToggleSwitch limiter = new() { OnContent = "켬", OffContent = "끔", MinWidth = 0 };
    private readonly ToggleSwitch startup = new() { OnContent = "켬", OffContent = "끔", MinWidth = 0 };
    private readonly Button detach = new() { Content = "이 기기에서 제거" };
    private readonly TextBlock engine = Note("");

    public MainWindow(Session session)
    {
        this.session = session;
        catalog = new HeadphoneCatalog(http, HeadphoneCatalog.DefaultCache);
        Title = "wvin";
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        Resize();
        Content = Build();
        Connect();
        session.Changed += Render;
        // Closing hides the window. Correction continues, and the tray icon brings it back.
        AppWindow.Closing += (_, e) =>
        {
            e.Cancel = true;
            AppWindow.Hide();
        };
    }

    public void ShowFromTray()
    {
        Render();
        AppWindow.Show();
        Activate();
        SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
    }

    private UIElement Build()
    {
        Name(device, "출력 기기");
        Name(enabled, "보정 사용");
        Name(search, "헤드폰 검색");
        Name(strength, "헤드폰 보정 강도");
        Name(autoPreamp, "자동 프리앰프");
        Name(preamp, "프리앰프");
        Name(balance, "좌우 밸런스");
        Name(limiter, "리미터");
        Name(startup, "로그인할 때 시작");
        notice.ActionButton = setUp;

        var page = new StackPanel { MaxWidth = 820, Spacing = 10, Padding = new Thickness(28, 8, 28, 28) };
        page.Children.Add(Row(device, enabled));
        page.Children.Add(notice);
        page.Children.Add(Card(graph));

        page.Children.Add(Section("헤드폰 보정"));
        page.Children.Add(Card(Stack(search, Row(headphone, clear), Labeled("강도", strength))));

        page.Children.Add(Section("내 이퀄라이저"));
        var bands = new Grid();
        for (int i = 0; i < sliders.Length; i++)
        {
            double hz = Profile.SliderHz[i];
            string label = hz >= 1000 ? $"{hz / 1000:0}k" : $"{hz:0}";
            Name(sliders[i], $"{label} 헤르츠");
            bands.ColumnDefinitions.Add(new ColumnDefinition());
            var text = Note(label);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            var column = Stack(sliders[i], text);
            Grid.SetColumn(column, i);
            bands.Children.Add(column);
        }
        var reset = new Button { Content = "모두 0으로", HorizontalAlignment = HorizontalAlignment.Right };
        reset.Click += (_, _) => session.Update(p => p with { Sliders = new double[Profile.SliderHz.Length] });
        page.Children.Add(Card(Stack(bands, reset)));

        page.Children.Add(Section("출력"));
        page.Children.Add(Card(Stack(
            Row(Describe("프리앰프", preampValue), autoPreamp), preamp,
            Labeled("좌우 밸런스", balance),
            Row(Describe("리미터", Note("큰 소리가 찌그러지지 않게 막습니다.")), limiter))));

        page.Children.Add(Section("앱"));
        page.Children.Add(Card(Stack(
            Row(Describe("로그인할 때 시작", Note("창 없이 알림 영역에서 시작합니다.")), startup),
            Row(Describe("오디오 엔진", engine), detach))));
        page.Children.Add(Note("헤드폰 보정 데이터: AutoEq (Jaakko Pasanen, MIT)"));

        var bar = new TextBlock { Text = "wvin", FontWeight = FontWeights.SemiBold, Margin = new Thickness(28, 12, 0, 12) };
        SetTitleBar(bar);
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        var scroll = new ScrollViewer { Content = page };
        Grid.SetRow(scroll, 1);
        root.Children.Add(bar);
        root.Children.Add(scroll);
        return root;
    }

    private void Connect()
    {
        void On(RangeBase control, Func<Profile, double, Profile> change) => control.ValueChanged += (_, e) =>
        {
            if (!loading)
                session.Update(p => change(p, e.NewValue));
        };
        void Toggle(ToggleSwitch control, Func<Profile, bool, Profile> change) => control.Toggled += (_, _) =>
        {
            if (!loading)
                session.Update(p => change(p, control.IsOn));
        };
        Toggle(enabled, (p, on) => p with { Enabled = on });
        Toggle(limiter, (p, on) => p with { Limiter = on });
        // Leaving automatic mode keeps the current level, so the volume does not jump.
        Toggle(autoPreamp, (p, on) => p with { AutoPreamp = on, PreampDb = Math.Round(p.ToDsp().PreampDb * 2) / 2 });
        On(preamp, (p, v) => p with { PreampDb = v });
        On(balance, (p, v) => p with { Balance = v / 100 });
        On(strength, (p, v) => p with { CorrectionStrength = v / 100 });
        for (int i = 0; i < sliders.Length; i++)
        {
            int index = i;
            On(sliders[i], (p, v) =>
            {
                var next = (double[])p.Sliders.Clone();
                next[index] = v;
                return p with { Sliders = next };
            });
        }
        device.SelectionChanged += (_, _) =>
        {
            if (!loading && device.SelectedIndex >= 0)
                session.Select(session.Devices[device.SelectedIndex]);
        };
        clear.Click += (_, _) => session.Update(p => p with { Headphone = null, Correction = [] });
        search.TextChanged += async (_, e) =>
        {
            if (e.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
                await SuggestAsync();
        };
        search.QuerySubmitted += async (_, e) =>
        {
            var chosen = e.ChosenSuggestion as Headphone ??
                (headphones is null ? null : HeadphoneCatalog.Search(headphones, e.QueryText).FirstOrDefault());
            if (chosen is not null)
                await ChooseAsync(chosen);
        };
        setUp.Click += async (_, _) => await AttachAsync();
        detach.Click += async (_, _) => await RunSetupAsync("detach");
        startup.IsOn = Startup.IsEnabled;
        startup.Toggled += (_, _) => Startup.IsEnabled = startup.IsOn;
    }

    private void Render()
    {
        loading = true;
        try
        {
            var p = session.Profile;
            var dsp = p.ToDsp();
            if (!device.Items.SequenceEqual(session.Devices.Select(d => (object)d.Name)))
            {
                device.Items.Clear();
                foreach (var d in session.Devices)
                    device.Items.Add(d.Name);
            }
            device.SelectedIndex = session.Devices.ToList().FindIndex(d => d.Id == session.Device?.Id);
            enabled.IsOn = p.Enabled;
            headphone.Text = p.Headphone ?? "선택한 헤드폰이 없습니다.";
            clear.IsEnabled = strength.IsEnabled = p.Correction.Length > 0;
            strength.Value = p.CorrectionStrength * 100;
            for (int i = 0; i < sliders.Length; i++)
                sliders[i].Value = p.Sliders[i];
            autoPreamp.IsOn = p.AutoPreamp;
            preamp.IsEnabled = !p.AutoPreamp;
            preamp.Value = dsp.PreampDb;
            preampValue.Text = $"{dsp.PreampDb:0.0} dB";
            balance.Value = p.Balance * 100;
            limiter.IsOn = p.Limiter;
            graph.Show(dsp);

            bool attached = session.IsAttached;
            var status = session.Engine;
            detach.IsEnabled = attached;
            engine.Text = !attached ? "이 기기에 설정되지 않았습니다."
                : status is { Active: true } ? $"작동 중 · {status.SampleRate / 1000:0.#} kHz · {status.Channels}채널"
                : "소리를 재생하면 연결됩니다.";
            if (session.Problem is { } problem)
                Inform("설정을 저장하지 못했습니다", problem, InfoBarSeverity.Error, action: false);
            else if (session.Device is null)
                Inform("출력 기기가 없습니다", "헤드폰이나 스피커를 연결하세요.", InfoBarSeverity.Warning, action: false);
            else if (!attached)
                Inform("한 번만 설정하면 됩니다", "이 기기의 소리를 보정하려면 관리자 권한이 필요합니다.", InfoBarSeverity.Informational, action: true);
            else
                notice.IsOpen = false;
        }
        finally { loading = false; }
    }

    private async Task SuggestAsync()
    {
        try
        {
            headphones ??= await catalog.ListAsync();
            search.ItemsSource = HeadphoneCatalog.Search(headphones, search.Text).Take(30).ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException)
        {
            headphone.Text = "헤드폰 목록을 받지 못했습니다. 인터넷 연결을 확인하세요.";
        }
    }

    private async Task ChooseAsync(Headphone chosen)
    {
        var target = session.Device;
        headphone.Text = $"{chosen.Name} 불러오는 중…";
        try
        {
            var curve = await catalog.GetAsync(chosen);
            if (session.Device?.Id != target?.Id)
                return; // the user moved to another device meanwhile
            session.Update(p => p with { Headphone = chosen.Name, Correction = [.. curve.Points] });
            search.Text = "";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or FormatException)
        {
            headphone.Text = $"{chosen.Name} 보정값을 받지 못했습니다.";
        }
    }

    private async Task AttachAsync()
    {
        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = "이 PC에서 보정 엔진을 사용할까요?",
            Content = Note("아직 Microsoft 서명이 없는 개인용 빌드입니다. 사용하려면 PC 전체에서 Windows의 보호된 오디오 " +
                "프로세스 기능을 꺼야 합니다. 저작권 보호 콘텐츠의 재생이 제한될 수 있습니다.\n\n" +
                "설정하는 동안 소리가 잠시 끊깁니다. wvin-setup uninstall을 실행하면 원래 상태로 돌아갑니다."),
            PrimaryButtonText = "계속",
            CloseButtonText = "취소",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            await RunSetupAsync("attach", "--allow-unsigned");
    }

    private async Task RunSetupAsync(string verb, params string[] options)
    {
        if (session.Device is not { } target)
            return;
        setUp.IsEnabled = detach.IsEnabled = false;
        bool done = await session.SetUpAsync([verb, target.Id, .. options]);
        setUp.IsEnabled = true;
        Render();
        if (!done)
            Inform("설정을 마치지 못했습니다", "관리자 권한을 허용했는지 확인하세요. 기록: %TEMP%\\wvin-setup.log",
                InfoBarSeverity.Error, action: verb == "attach");
    }

    private void Inform(string title, string message, InfoBarSeverity severity, bool action)
    {
        (notice.Title, notice.Message, notice.Severity) = (title, message, severity);
        setUp.Visibility = action ? Visibility.Visible : Visibility.Collapsed;
        notice.IsOpen = true;
    }

    private void Resize()
    {
        double scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        int width = Math.Min(area.Width, (int)(760 * scale)), height = Math.Min(area.Height, (int)(900 * scale));
        AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
            presenter.PreferredMinimumWidth = Math.Min(width, (int)(520 * scale));
    }

    // Theme brushes come from WinUI, so light, dark and high contrast all follow the system.
    private static Border Card(UIElement child)
    {
        var card = (Border)XamlReader.Load("""
            <Border xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    Background="{ThemeResource CardBackgroundFillColorDefaultBrush}"
                    BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
                    BorderThickness="1" CornerRadius="8" Padding="16,14" />
            """);
        card.Child = child;
        return card;
    }

    private static StackPanel Stack(params UIElement[] children)
    {
        var panel = new StackPanel { Spacing = 10 };
        foreach (var child in children)
            panel.Children.Add(child);
        return panel;
    }

    private static Grid Row(FrameworkElement content, FrameworkElement action)
    {
        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.VerticalAlignment = action.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(action, 1);
        row.Children.Add(content);
        row.Children.Add(action);
        return row;
    }

    private static StackPanel Describe(string title, TextBlock detail) => new() { Children = { new TextBlock { Text = title }, detail } };
    private static StackPanel Labeled(string title, UIElement control) => new() { Children = { new TextBlock { Text = title }, control } };
    private static TextBlock Section(string title) => new() { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 10, 0, 0) };
    private static TextBlock Note(string text) => new() { Text = text, Opacity = 0.75, FontSize = 13, TextWrapping = TextWrapping.Wrap };
    private static void Name(DependencyObject control, string name) => AutomationProperties.SetName(control, name);

    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
}

/// <summary>Per-user start at sign-in, which also shows up in Task Manager's startup list.</summary>
internal static class Startup
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            return key?.GetValue("wvin") is not null;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(Key);
            if (value)
                key.SetValue("wvin", $"\"{Environment.ProcessPath}\" --background");
            else
                key.DeleteValue("wvin", throwOnMissingValue: false);
        }
    }
}
