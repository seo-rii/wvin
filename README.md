# wvin

**Per-device equalizer for Windows 11 x64** · [한국어](README.ko.md) · [MIT](LICENSE)

Keep one EQ for your laptop speakers and another for your earbuds. wvin remembers each output’s settings and lets you adjust ten bands from the system tray. It can automatically match presets to Galaxy Buds4 Pro and the speakers on [44 laptop models](docs/devices.md).

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/tray-dark.png">
  <img src="docs/images/tray-light.png" alt="wvin tray panel with the Galaxy Buds4 Pro preset, ten EQ bands and left/right balance" width="340">
</picture>

*Quick settings with a sample device and simulated levels. The Windows app is in Korean.*

## Get started

1. Open a successful **main** build in [GitHub Actions](https://github.com/seo-rii/wvin/actions/workflows/build.yml). Check the commit and download **wvin-win-x64** under **Artifacts**. Downloads require a GitHub account and may expire. You can also [build from source](CONTRIBUTING.md).
2. Extract the entire ZIP to its own folder. Keep the DLLs, `resources.pri`, `wvin-setup.exe` and [component notices](THIRD_PARTY_NOTICES.md) with `wvin.exe`. Launch `wvin.exe` to explore the controls and edit profiles.
3. Select an output to edit its profile. To change where sound plays, use Windows sound settings.

> [!WARNING]
> **Applying EQ requires an experimental, unsigned audio effect.** Approving setup requires administrator access and disables protected audio processing **for the entire PC** (`DisableProtectedAudioDG=1`). Windows Audio restarts, briefly interrupting playback. Protected media may stop working.
>
> Quitting wvin or removing the effect from one output leaves protection disabled. Read [how to restore the previous setting](#remove-the-effect) before installing.

To apply EQ, select **이 기기에 설정** (Set up this device) for each output you want to process. Confirm the device name. Play audio with correction enabled and check **앱 → 오디오 엔진** (App → Audio engine) for **작동 중** (Active).

## Tune an output

Click the tray icon to adjust the **10-band EQ** and **channel balance**. Press **Esc** or click outside to dismiss the panel. Choose **전체 설정** (Full settings) for the controls below.

| Goal | Where to start |
| --- | --- |
| Match a device | Under **기기 보정** (Device correction), use automatic detection, pick a built-in preset or search [AutoEq](https://github.com/jaakkopasanen/AutoEq) for headphones. [Preset guide](docs/presets.md) |
| Compare a preset | Adjust **강도** (Strength) from 0% to 200%. At 0%, your manual EQ and output controls still apply. **100%로** restores the original preset strength. |
| Manage output levels | Under **출력** (Output), use automatic preamp, attenuation, the limiter or volume-linked loudness compensation. [Output controls](docs/presets.md#output-controls) |
| Back up or share | Use **내보내기** (Export) and **가져오기** (Import). JSON preserves individual settings. TXT shares the combined EQ and preamp. [File formats](docs/presets.md#file-formats) |
| Start in the tray | Under **앱** (App), turn on **로그인할 때 시작** (Start at sign-in). You can also choose which window opens when you click the tray icon. |

## Troubleshooting and data

- **No audible change?** Check the Windows playback device, the correction switch and the engine status. Exclusive mode and ASIO can bypass the effect. Recheck the device after a driver update.
- **Privacy.** Device matching runs locally. The default EQ background analyzes playback from all apps on the selected output in memory while visible. wvin never uses the microphone, saves audio or sends it over the network. [Display settings and privacy](docs/display.md)
- **Search.** wvin caches the AutoEq index from `raw.githubusercontent.com` for 14 days and matches queries locally. Selecting an online result downloads its curve.
- **Diagnostics.** Check `%LOCALAPPDATA%\wvin\error.log` for startup errors and `%TEMP%\wvin-setup.log` for setup errors. Remove names, paths and device IDs before [filing an issue](https://github.com/seo-rii/wvin/issues).

## Remove the effect

Export the profiles you want to keep, turn off **로그인할 때 시작** and choose **종료** (Quit) in the tray menu. Open PowerShell as administrator in the extracted folder and run the following commands.

```powershell
.\wvin-setup.exe status
.\wvin-setup.exe uninstall
.\wvin-setup.exe status
```

Uninstall restores the backed-up effects for all outputs and the previous machine-wide protection setting. It removes the installed engine and shared configuration. Check playback and confirm `installed: False` before deleting the extracted folder. Profiles and cache in `%LOCALAPPDATA%\wvin` and preferences in `HKCU\Software\wvin` remain.

[Contributing](CONTRIBUTING.md) · [Architecture](docs/design.md) · [Security](SECURITY.md) · [MIT license](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)
