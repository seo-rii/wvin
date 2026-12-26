using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.XamlTypeInfo;

namespace Wvin.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var instance = new Mutex(true, @"Local\wvin", out bool first);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\wvin-show");
        if (!first)
        {
            if (!args.Contains("--background"))
                show.Set();
            return;
        }
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Fail(e.ExceptionObject);
        try
        {
            // The generated unpackaged manifest doesn't declare a DPI awareness mode.
            SetProcessDpiAwarenessContext(-4); // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2
            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(_ =>
            {
                // Report initialization failures before they cross the native WinUI callback.
                try
                {
                    SynchronizationContext.SetSynchronizationContext(
                        new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
                    new WvinApp(show, background: args.Contains("--background"));
                }
                catch (Exception ex) { Fail(ex); }
            });
        }
        catch (Exception ex) { Fail(ex); }
    }

    /// <summary>A windowed app has no console, so without this a startup error looks like nothing happened.</summary>
    internal static void Fail(object error)
    {
        if (Interlocked.Exchange(ref failed, 1) != 0)
            return;
        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "wvin");
        string path = Path.Combine(directory, "error.log");
        try
        {
            Directory.CreateDirectory(directory);
            File.AppendAllText(path, $"{DateTime.Now:s} {error}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        string summary = (error as Exception)?.Message ?? error.ToString() ?? "";
        MessageBoxW(0, $"wvin에서 오류가 발생해 종료합니다.\n\n{summary}\n\n기록: {path}", "wvin", 0x10);
        Environment.Exit(1);
    }

    private static int failed;

    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(nint context);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint owner, string text, string caption, uint type);
}

internal sealed partial class WvinApp : Application, IXamlMetadataProvider
{
    // Normally generated from App.xaml.
    private readonly IXamlMetadataProvider metadata = new XamlControlsXamlMetaDataProvider();
    private readonly EventWaitHandle show;
    private readonly bool background;
    private MainWindow? window;
    private QuickPanel? panel;
    private WaveformWindow? display;
    private TrayIcon? tray;

    public WvinApp(EventWaitHandle show, bool background)
    {
        this.show = show;
        this.background = background;
        UnhandledException += (_, e) => Program.Fail(e.Exception);
    }

    public IXamlType GetXamlType(Type type) => metadata.GetXamlType(type);
    public IXamlType GetXamlType(string fullName) => metadata.GetXamlType(fullName);
    public XmlnsDefinition[] GetXmlnsDefinitions() => metadata.GetXmlnsDefinitions();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Application.Resources is not ready in the constructor of this code-only app.
        Resources.MergedDictionaries.Add(new XamlControlsResources());
        var session = new Session();
        void OpenDisplay()
        {
            panel?.Dismiss();
            display ??= new WaveformWindow(session);
            display.ShowDisplay();
        }
        window = new MainWindow(session, OpenDisplay);
        void OpenWindow()
        {
            panel?.Dismiss();
            window.ShowFromTray();
        }
        void OpenPanel()
        {
            panel ??= new QuickPanel(session, OpenWindow, OpenDisplay);
            panel.ShowAtTray();
        }
        void ClickTray()
        {
            if (!window.UseQuickPanel)
                OpenWindow();
            else if (panel?.IsOpen == true)
                panel.Dismiss();
            else if (panel?.JustDismissedAtTray != true)
                OpenPanel();
        }
        var ui = DispatcherQueue.GetForCurrentThread();
        tray = new TrayIcon(
            click: ClickTray,
            open: OpenWindow,
            quick: OpenPanel,
            display: OpenDisplay,
            startup: window.ToggleStartup,
            toggle: () => session.Update(p => p with { Enabled = !p.Enabled }),
            isEnabled: () => session.Profile.Enabled,
            // Finish the native tray menu callback before destroying any of its windows.
            exit: () => ui.TryEnqueue(() =>
            {
                tray?.Dispose();
                display?.Dismiss();
                session.Dispose();
                display?.Close();
                panel?.Close();
                window.Close();
                Exit();
            }));
        session.Changed += () => tray.SetTip(session.Device is { } device
            ? $"wvin · {(session.Profile.Enabled ? "켜짐" : "꺼짐")}\n{device.Name}" +
              (session.Automatic ? $"\n자동 · {session.Profile.Headphone}" : "") : "wvin");

        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => ui.TryEnqueue(OpenWindow), null, -1, false);
        session.Start();
        if (!background)
            window.ShowFromTray();
    }
}
