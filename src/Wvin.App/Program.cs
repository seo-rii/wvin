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
            show.Set(); // the running copy opens its window
            return;
        }
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            new WvinApp(show, background: args.Contains("--background"));
        });
    }
}

internal sealed partial class WvinApp : Application, IXamlMetadataProvider
{
    // Normally generated from App.xaml.
    private readonly IXamlMetadataProvider metadata = new XamlControlsXamlMetaDataProvider();
    private readonly EventWaitHandle show;
    private readonly bool background;
    private MainWindow? window;
    private TrayIcon? tray;

    public WvinApp(EventWaitHandle show, bool background)
    {
        this.show = show;
        this.background = background;
        Resources.MergedDictionaries.Add(new XamlControlsResources());
    }

    public IXamlType GetXamlType(Type type) => metadata.GetXamlType(type);
    public IXamlType GetXamlType(string fullName) => metadata.GetXamlType(fullName);
    public XmlnsDefinition[] GetXmlnsDefinitions() => metadata.GetXmlnsDefinitions();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var session = new Session();
        window = new MainWindow(session);
        tray = new TrayIcon(
            open: window.ShowFromTray,
            toggle: () => session.Update(p => p with { Enabled = !p.Enabled }),
            isEnabled: () => session.Profile.Enabled,
            exit: () =>
            {
                tray?.Dispose();
                session.Dispose();
                Exit();
            });
        session.Changed += () => tray.SetTip(session.Device is { } device
            ? $"wvin · {(session.Profile.Enabled ? "켜짐" : "꺼짐")}\n{device.Name}" : "wvin");

        var ui = DispatcherQueue.GetForCurrentThread();
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => ui.TryEnqueue(window.ShowFromTray), null, -1, false);
        session.Refresh();
        if (!background)
            window.ShowFromTray();
    }
}
