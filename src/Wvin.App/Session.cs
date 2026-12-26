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
    private readonly DispatcherQueueTimer status;
    private bool followDefault = true;
    private bool dirty;

    public IReadOnlyList<AudioDevice> Devices { get; private set; } = [];
    public AudioDevice? Device { get; private set; }
    public Profile Profile { get; private set; } = new();
    public double? VolumeDb { get; private set; }
    public DspSettings Dsp => Profile.ToDsp(VolumeDb);
    private bool TrackVolume => Profile.EqualLoudness && Profile.FollowVolume;
    public string? Problem { get; private set; }
    public event Action? Changed;

    public Session()
    {
        save = ui.CreateTimer();
        save.Interval = TimeSpan.FromMilliseconds(40); // smooth while dragging, without flooding the disk
        save.IsRepeating = false;
        save.Tick += (_, _) => Commit();
        // Playback can start or stop without an endpoint change or a slider edit.
        status = ui.CreateTimer();
        status.Interval = TimeSpan.FromSeconds(1);
        status.Tick += (_, _) =>
        {
            bool volumeChanged = ReadVolume();
            if (volumeChanged && !dirty)
                Write(saveProfile: false);
            string next = ReadEngineText();
            if (!volumeChanged && next == EngineText)
                return;
            EngineText = next;
            Changed?.Invoke();
        };
        devices.Changed += () => ui.TryEnqueue(Refresh);
    }

    public bool IsAttached => Device is not null && deployment.IsAttached(Device.Id);

    public string EngineText { get; private set; } = "";

    private string ReadEngineText() => Device is null ? "출력 기기가 없습니다."
        : !IsAttached ? "이 기기에 설정되지 않았습니다."
        : backend.GetStatus(Device.Id) is { Active: true } status
            ? $"작동 중 · {status.SampleRate / 1000:0.#} kHz · {status.Channels}채널"
            : "소리를 재생하면 연결됩니다.";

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
        bool wasTracking = TrackVolume;
        Profile = change(Profile);
        if (wasTracking != TrackVolume)
            MonitorOutput();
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
        EngineText = ReadEngineText();
        MonitorOutput();
        if (TrackVolume)
            Write(saveProfile: false);
        Changed?.Invoke();
    }

    private bool ReadVolume()
    {
        double? next = TrackVolume && Device is not null ? devices.ReadVolumeDb(Device.Id) : null;
        if (next == VolumeDb)
            return false;
        VolumeDb = next;
        return true;
    }

    private void MonitorOutput()
    {
        ReadVolume();
        if (IsAttached || TrackVolume)
            status.Start();
        else
            status.Stop();
    }

    private void Commit()
    {
        if (!dirty)
            return;
        dirty = false;
        save.Stop();
        Write();
    }

    private void Write(bool saveProfile = true)
    {
        if (Device is null)
            return;
        try
        {
            if (saveProfile)
                store.Save(Device.Id, Profile);
            if (Directory.Exists(ApoBackend.DefaultDirectory))
                backend.Apply(Device.Id, Dsp);
            Problem = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Problem = ex.Message;
        }
    }

    public void Dispose()
    {
        status.Stop();
        Commit();
        devices.Dispose();
    }
}
