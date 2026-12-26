using System.Runtime.InteropServices;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.Win32;
using Windows.Graphics;
using Wvin.Core;
using Wvin.Windows;
using static Wvin.App.Layout;

namespace Wvin.App;

internal sealed partial class MainWindow : Window
{
    private readonly Session session;
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly HeadphoneCatalog catalog;
    private IReadOnlyList<Headphone>? headphones;
    private Task<IReadOnlyList<Headphone>>? catalogRequest;
    private bool loading; // controls are being filled from the profile, not by the user
    private bool setupBusy;

    private readonly ComboBox device = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ToggleSwitch enabled = new() { OnContent = "켬", OffContent = "끔", MinWidth = 0 };
    private readonly InfoBar notice = new() { IsClosable = false };
    private readonly Button setUp = new() { Content = "이 기기에 설정" };
    private readonly ResponseGraph graph = new();
    private readonly AutoSuggestBox search = new() { PlaceholderText = "노트북 또는 헤드폰 검색", QueryIcon = new SymbolIcon(Symbol.Find) };
    private readonly TextBlock headphone = Note("");
    private readonly Button clear = new() { Content = "지우기" };
    private readonly Slider strength = new() { Minimum = 0, Maximum = 100, StepFrequency = 5 };
    private readonly EqualizerBands bands;
    private readonly ToggleSwitch autoPreamp = new() { OnContent = "자동", OffContent = "직접", MinWidth = 0 };
    private readonly Slider preamp = new() { Minimum = -60, Maximum = 6, StepFrequency = 0.5 };
    private readonly TextBlock preampValue = Note("");
    private readonly Slider balance = new() { Minimum = -100, Maximum = 100, StepFrequency = 1, TickFrequency = 100, TickPlacement = TickPlacement.Outside };
    private readonly ToggleSwitch limiter = new() { OnContent = "켬", OffContent = "끔", MinWidth = 0 };
    private readonly ToggleSwitch startup = new() { OnContent = "켬", OffContent = "끔", MinWidth = 0 };
    private readonly ToggleSwitch quickPanel = new() { OnContent = "켬", OffContent = "끔", MinWidth = 0 };
    private readonly ToggleSwitch waveform = new() { OnContent = "켬", OffContent = "끔", MinWidth = 0 };
    private static ComboBox BackgroundPicker() => new() { Items = { "이퀄라이저", "파형" }, MinWidth = 132 };
    private readonly ComboBox mainStyle = BackgroundPicker();
    private readonly ComboBox trayStyle = BackgroundPicker();
    private readonly Button detach = new() { Content = "이 기기에서 제거" };
    private readonly TextBlock engine = Note("");

    public MainWindow(Session session, Action display)
    {
        this.session = session;
        bands = new EqualizerBands(this, session);
        catalog = new HeadphoneCatalog(http, HeadphoneCatalog.DefaultCache);
        Title = "wvin";
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        Resize();
        Content = Build(display);
        Connect();
        session.Changed += () => { if (AppWindow.IsVisible) Render(); };
        // Closing hides the window. Correction continues, and the tray icon brings it back.
        AppWindow.Closing += (_, e) =>
        {
            if (session.IsShuttingDown) return;
            e.Cancel = true;
            AppWindow.Hide();
        };
    }

    public bool UseQuickPanel => quickPanel.IsOn;

    public void ToggleStartup() => startup.IsOn = !startup.IsOn;

    public void ShowFromTray()
    {
        Render();
        AppWindow.Show();
        Activate();
        SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
    }

    private UIElement Build(Action display)
    {
        Name(device, "출력 기기");
        Name(enabled, "보정 사용");
        Name(search, "노트북 또는 헤드폰 검색");
        Name(strength, "기기 보정 강도");
        Name(autoPreamp, "자동 프리앰프");
        Name(preamp, "프리앰프");
        Name(balance, "좌우 밸런스");
        Name(limiter, "리미터");
        Name(startup, "로그인할 때 시작");
        Name(waveform, "실시간 파형 표시");
        Name(mainStyle, "전체 창 배경");
        Name(trayStyle, "빠른 설정 배경");
        Name(quickPanel, "트레이 아이콘으로 빠른 설정 열기");
        notice.ActionButton = setUp;

        var page = new StackPanel { MaxWidth = 820, Spacing = 10, Padding = new Thickness(28, 8, 28, 28) };
        page.Children.Add(Row(device, enabled));
        page.Children.Add(notice);
        page.Children.Add(Card(graph));

        BuildPresets(page);

        page.Children.Add(Row(Section("내 이퀄라이저"), Waveform.OpenButton(display, compact: false)));
        var reset = new Button { Content = "모두 0으로", HorizontalAlignment = HorizontalAlignment.Right };
        reset.Click += (_, _) => bands.Reset();
        page.Children.Add(Card(Stack(bands, reset)));

        BuildOutput(page);

        page.Children.Add(Section("앱"));
        page.Children.Add(Card(Stack(
            Row(Describe("실시간 파형 표시", Note("이퀄라이저는 재생 소리를 저장 없이 분석해 슬라이더 뒤에 주파수별로 표시합니다.")), waveform),
            Row(new TextBlock { Text = "전체 창 배경" }, mainStyle),
            Row(new TextBlock { Text = "빠른 설정 배경" }, trayStyle),
            Row(Describe("트레이 아이콘으로 빠른 설정 열기", Note("끄면 아이콘을 클릭할 때 전체 창이 열립니다.")), quickPanel),
            Row(Describe("로그인할 때 시작", Note("창 없이 알림 영역에서 시작합니다.")), startup),
            Row(Describe("오디오 엔진", engine), detach))));
        page.Children.Add(Note("내장 프리셋 · wvin     헤드폰 검색 · AutoEq (Jaakko Pasanen, MIT)"));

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
        Toggle(autoPreamp, (p, on) => p with
        {
            AutoPreamp = on, PreampDb = on ? p.PreampDb : Math.Round((session.Dsp.PreampDb + p.AttenuationDb) * 2) / 2
        });
        On(preamp, (p, v) => p with { PreampDb = v });
        On(balance, (p, v) => p with { Balance = v / 100 });
        strength.ValueChanged += (_, e) =>
        {
            if (!loading)
                session.SetStrength(e.NewValue / 100);
        };
        On(attenuation, (p, v) => p with { AttenuationDb = v });
        On(ceiling, (p, v) => p with { CeilingDb = v });
        On(release, (p, v) => p with { ReleaseMs = v });
        Toggle(loudness, (p, on) => p with { EqualLoudness = on });
        Toggle(followVolume, (p, on) => p with { FollowVolume = on });
        On(loudnessStrength, (p, v) => p with { LoudnessStrength = v / 100 });
        device.SelectionChanged += (_, _) =>
        {
            if (!loading && device.SelectedIndex >= 0)
                session.Select(session.Devices[device.SelectedIndex]);
        };
        clear.Click += (_, _) =>
        {
            correctionRequest++;
            fileStatus.Visibility = Visibility.Collapsed;
            session.SetManual(p => p with { Headphone = null, Correction = [] });
        };
        search.TextChanged += async (_, e) =>
        {
            if (e.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
                await SuggestAsync();
        };
        search.QuerySubmitted += async (_, e) =>
        {
            if (e.ChosenSuggestion is string name && (name == DevicePresets.Buds || DevicePresets.LaptopNames.Contains(name)))
            {
                ApplyPreset(name);
                return;
            }
            if (e.ChosenSuggestion is null && DevicePresets.Search(e.QueryText).Take(2).ToArray() is [var only])
            {
                ApplyPreset(only);
                return;
            }
            var chosen = e.ChosenSuggestion as Headphone ??
                (headphones is null ? null : HeadphoneCatalog.Search(headphones, e.QueryText).FirstOrDefault());
            if (chosen is not null)
                await ChooseAsync(chosen);
        };
        setUp.Click += async (_, _) => await AttachAsync();
        detach.Click += async (_, _) => await RunSetupAsync(session.Device, "detach");
        startup.IsOn = Startup.IsEnabled;
        startup.Toggled += (_, _) =>
        {
            if (startup.IsOn == Startup.IsEnabled)
                return;
            try { Startup.IsEnabled = startup.IsOn; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                startup.IsOn = Startup.IsEnabled;
                Inform("자동 시작을 변경하지 못했습니다", ex.Message, InfoBarSeverity.Error, action: false);
            }
        };
        using var preferences = Registry.CurrentUser.OpenSubKey(@"Software\wvin");
        waveform.IsOn = preferences?.GetValue("Waveform") is not 0;
        void ApplyPreview()
        {
            mainStyle.IsEnabled = trayStyle.IsEnabled = waveform.IsOn;
            session.ShowWaveformPreview(waveform.IsOn, mainStyle.SelectedIndex == 0, trayStyle.SelectedIndex == 0);
        }
        void BindStyle(ComboBox picker, string preference)
        {
            picker.SelectedIndex = preferences?.GetValue(preference) is 0 ? 1 : 0;
            picker.SelectionChanged += (_, _) =>
            {
                ApplyPreview();
                using var key = Registry.CurrentUser.CreateSubKey(@"Software\wvin");
                key.SetValue(preference, picker.SelectedIndex == 0 ? 1 : 0);
            };
        }
        BindStyle(mainStyle, "MainSpectrum");
        BindStyle(trayStyle, "TraySpectrum");
        ApplyPreview();
        waveform.Toggled += (_, _) =>
        {
            ApplyPreview();
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\wvin");
            key.SetValue("Waveform", waveform.IsOn ? 1 : 0);
        };
        quickPanel.IsOn = preferences?.GetValue("QuickPanel") is not 0;
        quickPanel.Toggled += (_, _) =>
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\wvin");
            key.SetValue("QuickPanel", quickPanel.IsOn ? 1 : 0);
        };
    }

    private void Render()
    {
        loading = true;
        try
        {
            var p = session.Profile;
            var dsp = session.Dsp;
            ShowDevices(device, session);
            enabled.IsOn = p.Enabled;
            RenderPresets(p);
            clear.IsEnabled = strength.IsEnabled = p.Correction.Length > 0;
            strength.Value = p.CorrectionStrength * 100;
            bands.Show(p);
            RenderOutput(p, dsp);
            graph.Show(dsp);

            bool attached = session.IsAttached;
            detach.IsEnabled = attached && !setupBusy;
            engine.Text = session.EngineText;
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
        string query = search.Text;
        var local = DevicePresets.Search(query).ToArray();
        search.ItemsSource = local;
        if (string.IsNullOrWhiteSpace(query))
            return;
        try
        {
            headphones ??= await (catalogRequest ??= catalog.ListAsync());
            if (query == search.Text)
                search.ItemsSource = local.Cast<object>().Concat(HeadphoneCatalog.Search(headphones, query).Take(30)).ToArray();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            catalogRequest = null;
            if (query == search.Text && local.Length == 0)
                FileResult("AutoEq 목록을 받지 못했습니다. 내장 프리셋은 오프라인에서도 사용할 수 있습니다.");
        }
    }

    private async Task ChooseAsync(Headphone chosen)
    {
        int request = ++correctionRequest;
        var target = session.Device;
        fileStatus.Visibility = Visibility.Collapsed;
        headphone.Text = $"{chosen.Name} 불러오는 중…";
        try
        {
            var curve = await catalog.GetAsync(chosen);
            if (session.Device?.Id != target?.Id || request != correctionRequest)
                return; // the user moved to another device meanwhile
            session.SetManual(p => p with { Headphone = chosen.Name, Correction = [.. curve.Points], CorrectionStrength = 1 });
            search.Text = "";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or FormatException)
        {
            if (session.Device?.Id == target?.Id && request == correctionRequest)
                headphone.Text = $"{chosen.Name} 보정값을 받지 못했습니다.";
        }
    }

    private async Task AttachAsync()
    {
        if (session.Device is not { } target || setupBusy)
            return;
        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = "이 출력 기기에 보정 엔진을 설정할까요?",
            Content = Note($"{target.Name}\n\nMicrosoft 서명이 없는 실험용 빌드입니다. 사용하려면 PC 전체에서 Windows의 보호된 오디오 " +
                "프로세스 기능을 꺼야 합니다. 저작권 보호 콘텐츠의 재생이 제한될 수 있습니다.\n\n" +
                "설정하는 동안 소리가 잠시 끊깁니다. 앱을 종료해도 보호 기능은 꺼진 채로 남습니다. " +
                "복원하려면 관리자 권한으로 wvin-setup.exe uninstall을 실행하세요."),
            PrimaryButtonText = "계속",
            CloseButtonText = "취소",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            await RunSetupAsync(target, "attach", "--allow-unsigned");
    }

    private async Task RunSetupAsync(AudioDevice? target, string verb, params string[] options)
    {
        if (target is null || setupBusy)
            return;
        if (target.Id != session.Device?.Id)
        {
            Inform("출력 기기가 바뀌었습니다", "설정을 취소했습니다. 대상 기기를 확인한 뒤 다시 시도하세요.",
                InfoBarSeverity.Warning, action: session.Device is not null && !session.IsAttached);
            return;
        }
        setupBusy = true;
        setUp.IsEnabled = detach.IsEnabled = false;
        bool done;
        try { done = await session.SetUpAsync(target, verb, options); }
        finally
        {
            setupBusy = false;
            setUp.IsEnabled = true;
            Render();
        }
        if (!done)
            Inform("설정을 마치지 못했습니다", $"{target.Name}\n관리자 권한을 허용했는지 확인하세요. 기록: %TEMP%\\wvin-setup.log",
                InfoBarSeverity.Error, action: verb == "attach" && session.Device?.Id == target.Id);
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
