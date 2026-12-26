# How wvin works

[wvin](../README.md) · [한국어](design.ko.md)

The WinUI app edits one profile per output. A Windows Audio Processing Object (APO) runs inside the audio engine and reads the combined settings for that output. Setup runs separately with administrator privileges.

```text
Windows audio devices → Wvin.Windows → Wvin.App → Wvin.Core → per-user profiles
                                                      │
                                                shared settings
                                                      ↓
Windows audio engine (audiodg.exe) → wvinapo.dll → native/dsp
```

## Output selection and storage

[AudioDevices](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Windows/AudioDevices.cs) reports playback and default-device changes. [Session](https://github.com/seo-rii/wvin/blob/main/src/Wvin.App/Session.cs) handles them on the UI thread and commits pending edits before switching profiles. A manual selection lasts until the default changes, the selected device disappears or a new Buds connection takes priority. Selecting a profile leaves Windows playback routing unchanged.

[HardwareDetection](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Windows/HardwareDetection.cs) reads hardware and endpoint metadata. [PresetDetection](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/PresetDetection.cs) decides whether a [built-in preset](presets.md) applies. The session keeps the saved manual curve separate from the active automatic curve. It also prepares settings for previously configured Buds outputs at startup, even if disconnected.

| Location | Contents |
| --- | --- |
| `%LOCALAPPDATA%\wvin\profiles` | Per-user JSON profiles |
| `%LOCALAPPDATA%\wvin\cache` | AutoEq index downloaded on demand |
| `HKCU\Software\wvin` | Tray behavior, backgrounds, display mode and palette |
| `%ProgramData%\wvin\endpoints` | Shared output configuration and engine status |
| `%ProgramFiles%\wvin` | Installed audio module |
| `HKLM\SOFTWARE\wvin\Backup` | Original endpoint effects and audio protection setting |

## Audio processing

[Profile](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/Profile.cs) scales the device curve by its strength, adds the ten slider gains and loudness compensation, then computes automatic preamp from the largest boost. [ApoBackend](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/AudioBackend.cs) atomically replaces the shared configuration. [ConfigBlob](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/ConfigBlob.cs) and [config.h](https://github.com/seo-rii/wvin/blob/main/native/dsp/config.h) share a binary format and a [test fixture](https://github.com/seo-rii/wvin/blob/main/tests/config-v1.bin). Ordinary users can write these files, so the module checks the size, CRC, numeric ranges and finite values before using them.

1. Apply preamp and attenuation.
2. Build a minimum-phase FIR filter from 127 logarithmically spaced points between 20 Hz and 20 kHz. At 48 kHz it uses 4096 taps. Partitioned convolution handles partially filled blocks.
3. Apply channel balance and a limiter with 1.5 ms of lookahead. Bypassing the limiter preserves the delay.

A worker thread builds each filter. The audio thread picks up new filters atomically and crossfades over 20 ms. Keep allocations, locks and file access off the audio thread.

## Setup and recovery

[Wvin.Setup](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Setup/Program.cs) stops Windows Audio to install the module. [RegistryDeployment](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/Deployment.cs) backs up the original values and attaches the effect. After confirmation the app passes `--allow-unsigned`, disabling protected audio processing for the whole machine. Restarting the service interrupts playback.

`detach` restores the selected output only. [Full removal](../README.md#remove-the-effect) restores all backed-up outputs and the previous protection setting, then removes the installed engine and shared configuration. A future signed distribution needs matching changes to `IDeployment` and the setup instructions.

## Display and playback analysis

The main window and tray share a session. The response graph shows the configured EQ curve. The [backgrounds](https://github.com/seo-rii/wvin/blob/main/src/Wvin.App/Waveform.cs) and [separate display](display.md) use different inputs depending on the selected mode.

- **Peak history.** [PeakHistory](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/PeakHistory.cs) holds the latest 96 display values from the [Windows peak meter](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nf-endpointvolume-iaudiometerinformation-getpeakvalue). [WaveArtwork](https://github.com/seo-rii/wvin/blob/main/src/Wvin.App/WaveArtwork.cs) draws a compressed range with fast attack and smooth decay. The numeric dBFS reading uses the recent peak directly.
- **Frequency bars.** [OutputSpectrum](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Windows/OutputSpectrum.cs) shares a single playback loopback stream across visible views. On a worker thread, [SpectrumAnalyzer](https://github.com/seo-rii/wvin/blob/main/src/Wvin.Core/SpectrumAnalyzer.cs) uses a Hann window and an FFT to combine channel energy into 46 bands, roughly 31 Hz to 16 kHz. Low bands can share an FFT bin. Each EQ slider shows the maximum of the bands assigned to it.

Only bar levels reach the UI from the analyzer. Hiding the last bar view or switching outputs closes the stream and clears sample buffers. Scrolling past the EQ releases that view’s request for analysis. Hidden and minimized windows stop their timers.
