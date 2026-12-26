using System.ComponentModel;
using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Wvin.Core;
using Wvin.Windows;

namespace Wvin.App;

/// <summary>UI-thread state: the shown device, its profile, and how they reach the engine.</summary>
internal sealed class Session : IDisposable
{
    private readonly DispatcherQueue ui = DispatcherQueue.GetForCurrentThread();
    private readonly AudioDevices devices = new();
    private readonly ProfileStore store = new(ProfileStore.DefaultDirectory);
    private readonly IAudioBackend backend = new ApoBackend(ApoBackend.DefaultDirectory);
    private readonly IDeployment deployment = new RegistryDeployment(new WindowsRegistry());
    private readonly DispatcherQueueTimer save;
    private bool followDefault = true;
    private bool dirty;

    public IReadOnlyList<AudioDevice> Devices { get; private set; } = [];
    public AudioDevice? Device { get; private set; }
    public Profile Profile { get; private set; } = new();
    public string? Problem { get; private set; }
    public event Action? Changed;

    public Session()
    {
        save = ui.CreateTimer();
        save.Interval = TimeSpan.FromMilliseconds(40); // smooth while dragging, without flooding the disk
        save.IsRepeating = false;
        save.Tick += (_, _) => Commit();
        devices.Changed += () => ui.TryEnqueue(Refresh);
    }

    public bool IsAttached => Device is not null && deployment.IsAttached(Device.Id);

    /// <summary>True once Windows has really loaded the module for this device.</summary>
    public EngineStatus? Engine => Device is null ? null : backend.GetStatus(Device.Id);

    public void Refresh()
    {
        Commit();
        Devices = devices.List();
        var next = (followDefault ? null : Devices.FirstOrDefault(d => d.Id == Device?.Id)) ?? Devices.FirstOrDefault();
        Switch(next);
    }

    public void Select(AudioDevice device)
    {
        Commit();
        followDefault = device.IsDefault;
        Switch(device);
    }

    public void Update(Func<Profile, Profile> change)
    {
        if (Device is null)
            return;
        Profile = change(Profile);
        if (!dirty)
            save.Start();
        dirty = true;
        Changed?.Invoke();
    }

    /// <summary>Runs the elevated helper. False when the user declined or it failed.</summary>
    public async Task<bool> SetUpAsync(params string[] arguments)
    {
        try
        {
            var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "wvin-setup.exe"))
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };
            foreach (string argument in arguments)
                start.ArgumentList.Add(argument);
            using var process = Process.Start(start)!;
            await process.WaitForExitAsync();
            Refresh();
            Write();
            return process.ExitCode == 0;
        }
        catch (Win32Exception) { return false; }
    }

    private void Switch(AudioDevice? device)
    {
        Device = device;
        Profile = device is null ? new Profile() : store.Load(device.Id);
        Changed?.Invoke();
    }

    private void Commit()
    {
        if (!dirty)
            return;
        dirty = false;
        save.Stop();
        Write();
    }

    private void Write()
    {
        if (Device is null)
            return;
        try
        {
            store.Save(Device.Id, Profile);
            if (Directory.Exists(ApoBackend.DefaultDirectory))
                backend.Apply(Device.Id, Profile.ToDsp());
            Problem = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Problem = ex.Message;
        }
    }

    public void Dispose()
    {
        Commit();
        devices.Dispose();
    }
}
