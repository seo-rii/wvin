using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using Wvin.Core;
using Wvin.Windows;

namespace Wvin.Setup;

/// <summary>The only part that needs administrator rights. The app starts it on request.</summary>
internal static class Program
{
    private const string Usage = """
        wvin-setup status
        wvin-setup attach <endpoint id> [--allow-unsigned]   install if needed, then enable for a device
        wvin-setup detach <endpoint id>                      restore a device's original effects
        wvin-setup uninstall                                 restore every device and remove the module

        --allow-unsigned turns off Windows' protected audio process, which is required while the
        module has no Microsoft signature. It affects the whole PC. uninstall restores the old value.
        """;

    private static readonly string InstallDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "wvin");

    private static int Main(string[] args)
    {
        IDeployment deployment = new RegistryDeployment(new WindowsRegistry());
        try
        {
            bool allowUnsigned = args.Contains("--allow-unsigned");
            switch (args.Where(a => !a.StartsWith("--")).ToArray())
            {
                case ["status"]:
                    Status(deployment);
                    return 0;
                case ["attach", var id]:
                    Ids.EndpointKey(id); // reject bad ids before touching anything
                    return Change(() => Attach(deployment, id, allowUnsigned));
                case ["detach", var id]:
                    Ids.EndpointKey(id);
                    return Change(() => deployment.Detach(id));
                case ["uninstall"]:
                    return Change(() => Uninstall(deployment));
                default:
                    Console.WriteLine(Usage);
                    return 2;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            Log(ex.ToString());
            return 1;
        }
    }

    private static int Change(Action action)
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
        {
            Console.Error.WriteLine("Run this command as administrator.");
            return 5;
        }
        // The audio service must let go of the module, and only reads effects when it starts.
        Service("stop");
        try { action(); }
        finally { Service("start"); }
        Log("ok: " + string.Join(' ', Environment.GetCommandLineArgs().Skip(1)));
        return 0;
    }

    private static void Attach(IDeployment deployment, string id, bool allowUnsigned)
    {
        string source = Path.Combine(AppContext.BaseDirectory, Ids.ApoFile);
        string target = Path.Combine(InstallDirectory, Ids.ApoFile);
        if (!File.Exists(source))
            throw new FileNotFoundException($"{Ids.ApoFile} is missing next to wvin-setup.exe.");
        Directory.CreateDirectory(InstallDirectory);
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                File.Copy(source, target, overwrite: true);
                break;
            }
            catch (IOException) when (attempt < 30) { Thread.Sleep(100); } // audiodg.exe is still exiting
        }
        PrepareSettingsFolder();
        bool wasInstalled = deployment.IsInstalled;
        try
        {
            deployment.Install(target, allowUnsigned);
            deployment.Attach(id);
        }
        catch when (!wasInstalled)
        {
            // A failed first setup must not leave the PC-wide switch behind.
            deployment.Uninstall();
            throw;
        }
    }

    private static void Uninstall(IDeployment deployment)
    {
        deployment.Uninstall();
        foreach (string directory in new[] { InstallDirectory, Path.GetDirectoryName(ApoBackend.DefaultDirectory)! })
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
    }

    // The signed-in user writes settings here; the audio service reads them and writes its status.
    private static void PrepareSettingsFolder()
    {
        var folder = Directory.CreateDirectory(ApoBackend.DefaultDirectory);
        var security = folder.GetAccessControl();
        foreach (var account in new[] { WellKnownSidType.BuiltinUsersSid, WellKnownSidType.LocalServiceSid })
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(account, null),
                FileSystemRights.Modify, InheritanceFlags.ObjectInherit | InheritanceFlags.ContainerInherit,
                PropagationFlags.None, AccessControlType.Allow));
        folder.SetAccessControl(security);
    }

    private static void Service(string verb)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "net.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add(verb);
        start.ArgumentList.Add("audiosrv");
        if (verb == "stop")
            start.ArgumentList.Add("/y");
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            Log($"net {verb} audiosrv: {process.ExitCode} {error.Result.Trim()}");
    }

    private static void Status(IDeployment deployment)
    {
        Console.WriteLine($"installed: {deployment.IsInstalled}");
        var backend = new ApoBackend(ApoBackend.DefaultDirectory);
        using var devices = new AudioDevices();
        foreach (var device in devices.List())
        {
            Console.WriteLine($"{(device.IsDefault ? "*" : " ")} {device.Name}\n    {device.Id}");
            Console.WriteLine($"    attached: {deployment.IsAttached(device.Id)}, engine: {backend.GetStatus(device.Id)?.ToString() ?? "no report"}");
        }
    }

    private static void Log(string text)
    {
        string path = Path.Combine(Path.GetTempPath(), "wvin-setup.log");
        File.AppendAllText(path, $"{DateTime.Now:s} {text}{Environment.NewLine}");
    }
}
