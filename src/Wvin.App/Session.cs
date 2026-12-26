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
    private Profile manual = new();

    public IReadOnlyList<AudioDevice> Devices { get; private set; } = [];
    public AudioDevice? Device { get; private set; }
    public Profile Profile { get; private set; } = new();
    public bool Automatic => Device?.DetectedPreset is not null && manual.Automatic?.Enabled != false;
    public double? VolumeDb { get; private set; }
    public DspSettings Dsp => Profile.ToDsp(VolumeDb);
    private bool TrackVolume => Profile.EqualLoudness && Profile.FollowVolume;
    public string? Problem { get; private set; }
    public event Action? Changed;
    public bool ShowWaveform { get; private set; } = true;
    public bool MainSpectrum { get; private set; } = true;
    public bool TraySpectrum { get; private set; } = true;
    public bool IsShuttingDown { get; private set; }
    public event Action? WaveformChanged;
    private readonly HashSet<object> spectrumViews = [];
    private AudioDevices.OutputSpectrum? spectrum;
    private string? spectrumId;
    private IReadOnlyList<AudioDevice>? spectrumDevices;

    public float? ReadPeak() => Device is null ? null : devices.ReadPeak(Device.Id);

    public void ShowWaveformPreview(bool show, bool mainSpectrum, bool traySpectrum)
    {
        ShowWaveform = show;
        MainSpectrum = mainSpectrum;
        TraySpectrum = traySpectrum;
        WaveformChanged?.Invoke();
    }

    // All three windows share one stream until the last spectrum leaves view.
    public void SetSpectrumVisible(object view, bool visible)
    {
        if (visible) spectrumViews.Add(view);
        else spectrumViews.Remove(view);
        string? id = spectrumViews.Count > 0 && !IsShuttingDown ? Device?.Id : null;
        if (id == spectrumId && Devices == spectrumDevices) return;
        spectrum?.Dispose();
        spectrumId = id;
        spectrumDevices = Devices;
        spectrum = id is null ? null : new AudioDevices.OutputSpectrum(id);
    }

    public bool ReadSpectrum(Span<float> bands)
    {
        if (spectrum is not null) return spectrum.Read(bands);
        bands.Clear();
        return false;
    }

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

    public void Start()
    {
        Refresh();
        // Prepare the first samples on an already installed Buds endpoint before
        // Bluetooth reconnects. Leave unrelated and manually configured devices alone.
        foreach (var buds in devices.UnpluggedBuds())
            if (!Devices.Any(d => d.Id == buds.Id) && deployment.IsAttached(buds.Id))
                Prepare(buds);
    }

    private string ReadEngineText() => Device is null ? "출력 기기가 없습니다."
        : !IsAttached ? "이 기기에 설정되지 않았습니다."
        : backend.GetStatus(Device.Id) is { Active: true } status
            ? $"작동 중 · {status.SampleRate / 1000:0.#} kHz · {status.Channels}채널"
            : "소리를 재생하면 연결됩니다.";

    public void Refresh()
    {
        Commit();
        var previous = Devices;
        Devices = devices.List();
        bool DetectedNow(AudioDevice d) => d.DetectedPreset is not null &&
            !previous.Any(old => old.Id == d.Id && old.DetectedPreset == d.DetectedPreset);
        var buds = Devices.FirstOrDefault(d => d.DetectedPreset == DevicePresets.Buds && DetectedNow(d));
        var selected = Devices.FirstOrDefault(d => d.Id == Device?.Id);
        var preferred = Devices.FirstOrDefault(d => d.IsDefault);
        if (selected is null || preferred?.Id != previous.FirstOrDefault(d => d.IsDefault)?.Id)
            followDefault = true;
        // On connection show the Buds even if Windows has not yet announced a new default.
        // This selection never changes the system playback routing.
        if (buds is not null && previous.Count > 0)
        {
            selected = buds;
            followDefault = buds.IsDefault;
        }
        var next = (followDefault ? preferred : selected) ?? Devices.FirstOrDefault();
        Switch(next);

        // Prime other newly connected outputs too, for apps routed to a non-default endpoint.
        foreach (var d in Devices.Where(d => d.Id != next?.Id && DetectedNow(d)))
            Prepare(d);
    }

    private void Prepare(AudioDevice device, bool includeManual = false)
    {
        try
        {
            var saved = store.Load(device.Id);
            if (includeManual || saved.Automatic?.Enabled != false)
                Apply(device, saved.Resolve(device.DetectedPreset));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Problem = $"{device.Name} · {ex.Message}";
        }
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
        manual = change(manual);
        Profile = manual.Resolve(Device.DetectedPreset);
        if (wasTracking != TrackVolume)
            MonitorOutput();
        if (!dirty)
            save.Start();
        dirty = true;
        Changed?.Invoke();
    }

    public void SetAutomatic(bool enabled) => Update(p => p with
    {
        Automatic = new(enabled, p.Automatic?.Strength ??
            (p.Headphone == Device?.DetectedPreset ? p.CorrectionStrength : 1))
    });

    public void SetStrength(double strength) => Update(p => Automatic
        ? p with { Automatic = new(true, strength) }
        : p with { CorrectionStrength = strength });

    public void SetManual(Func<Profile, Profile> change) => Update(p =>
        change(p) with { Automatic = new(false, p.Automatic?.Strength ?? 1) });

    /// <summary>Runs the elevated helper. False when the user declined or it failed.</summary>
    public async Task<bool> SetUpAsync(AudioDevice target, string verb, params string[] options)
    {
        if (target.Id != Device?.Id)
            return false;
        try
        {
            var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "wvin-setup.exe"))
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };
            start.ArgumentList.Add(verb);
            start.ArgumentList.Add(target.Id);
            foreach (string argument in options)
                start.ArgumentList.Add(argument);
            using var process = Process.Start(start)!;
            await process.WaitForExitAsync();
            Refresh();
            // The audio service restart can select a different endpoint. Initialize
            // only the confirmed target, without saving over anyone's manual profile.
            if (process.ExitCode == 0 && verb == "attach")
                Prepare(Devices.FirstOrDefault(d => d.Id == target.Id) ?? target, includeManual: true);
            return process.ExitCode == 0;
        }
        catch (Win32Exception) { return false; }
    }

    private void Switch(AudioDevice? device)
    {
        bool lostDetection = Automatic && Device?.Id == device?.Id && device?.DetectedPreset is null;
        Device = device;
        manual = device is null ? new Profile() : store.Load(device.Id);
        Profile = manual.Resolve(device?.DetectedPreset);
        Problem = null;
        EngineText = ReadEngineText();
        MonitorOutput();
        if (TrackVolume || Automatic || lostDetection)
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
                store.Save(Device.Id, manual);
            Problem = null;
            Apply(Device, Profile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Problem = ex.Message;
        }
    }

    private void Apply(AudioDevice device, Profile profile)
    {
        try
        {
            if (Directory.Exists(ApoBackend.DefaultDirectory))
            {
                double? volume = device.Id == Device?.Id ? VolumeDb :
                    profile.EqualLoudness && profile.FollowVolume ? devices.ReadVolumeDb(device.Id) : null;
                backend.Apply(device.Id, profile.ToDsp(volume));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Problem = $"{device.Name} · {ex.Message}";
        }
    }

    public void Dispose()
    {
        IsShuttingDown = true;
        spectrum?.Dispose();
        spectrum = null;
        spectrumViews.Clear();
        status.Stop();
        save.Stop();
        Commit();
        devices.Dispose();
    }
}
