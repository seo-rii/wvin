# wvin

**Equalizer and live audio visualizer for Windows 11 x64** · [한국어](README.md) · [MIT](LICENSE)

Keep separate sound profiles for your laptop speakers and earbuds. Adjust playback from the tray or watch a full-screen visualization of the selected output. The app interface is in Korean.

![Waveform display in Aurora colors](docs/images/display.png)

*Screenshots use a sample device and simulated peak levels.*

> [!WARNING]
> **The audio effect is experimental and unsigned.** You can open wvin and use the visualizer without installing the effect.
> Confirming **이 기기에 설정** elevates the installer and disables Windows protected audio processing **for the entire PC** (`DisableProtectedAudioDG=1`). Restarting the Windows Audio service briefly interrupts sound. Protected media may fail to play.
> Quitting wvin or detaching one device leaves that machine setting in place. Read [how to restore it](#remove-the-effect) before installing.

## Get started

1. Open a successful **main** build in [GitHub Actions](https://github.com/seo-rii/wvin/actions/workflows/build.yml). Check the commit, then download **Artifacts → wvin-win-x64**. Artifacts require sign-in and may expire. You can also [build locally](CONTRIBUTING.md).
2. Extract the entire ZIP into its own folder. Review the [bundled component terms](THIRD_PARTY_NOTICES.md). Run `wvin.exe` alongside `resources.pri`, the DLLs and `wvin-setup.exe`.
3. Play audio and select the matching output. By default, the main window and tray show **10 frequency bars** behind the EQ sliders. Select the expand icon beside the EQ heading or right-click the tray icon and choose **파형 디스플레이**.
4. For EQ, only if you accept the system change above, choose **이 기기에 설정** once per output. Look for **작동 중** under **앱 → 오디오 엔진** during playback. A moving waveform alone does not confirm processing.

## Waveform display

**Waveform** draws ribbons driven by recent output peaks. **Equalizer** shows 46 bands ordered from bass to treble, with a small peak marker above each bar. Changing views leaves your audio settings alone.

![Equalizer mode showing the 46 frequency bands](docs/images/spectrum.png)

Waveforms read Windows peak levels. While **frequency bars are visible** in the main window, tray panel or separate display, wvin analyzes the mix of all apps playing on the selected output in memory via [Windows loopback](https://learn.microsoft.com/en-us/windows/win32/coreaudio/loopback-recording). It never uses the microphone, saves audio to disk or transmits it. Analysis stops when the last bar view is hidden, including when you scroll past the sliders.

| Action | Control |
| --- | --- |
| Switch display | Select **이퀄라이저** or **파형** in the toolbar or press **M**. The last mode is remembered. |
| Change backgrounds | Under **전체 설정 → 앱**, choose **이퀄라이저** (bars) or **파형** (waveform) separately for **전체 창 배경** (main) and **빠른 설정 배경** (tray). The separate display keeps its own mode. |
| Hide controls | Leave the pointer still outside the toolbar. Move it to reveal the controls. |
| Change palette | Cycle through Aurora, Sunset and Deep Sea. The last selection is saved. |
| Full screen | Double-click the wave or press **F11**. |
| Move or close | Drag the top edge. **Esc** exits full screen, then closes the display. |
| Hide previews | Turn off **전체 설정 → 앱 → 실시간 파형 표시**. You can still open the display from the tray. |

## Tray controls and profiles

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/tray-dark.png">
  <img src="docs/images/tray-light.png" alt="Tray panel with output, waveform, 10-band EQ and balance controls" width="360">
</picture>

- Click the tray icon to open quick settings. Click outside or press Esc to dismiss. Under **앱**, choose whether the icon opens the full window and whether to start in the tray at sign-in.
- Recognized laptop speakers and Galaxy Buds4 Pro can load a matching preset automatically. Disconnecting the buds returns the selection to the default output. wvin leaves Windows playback routing alone. The 44 laptop presets and Buds profile are listening suggestions based on public reviews. See [models and sources](docs/presets.md).
- Under **기기 보정**, adjust correction strength from 0% to 200%. The midpoint applies the original preset. At 200%, the preset’s boosts and cuts in dB double. Select **100%로** to reset only the strength.
- Combine 10-band EQ, automatic preamp, attenuation, balance, limiting and volume-linked loudness compensation. Search [AutoEq](https://github.com/jaakkopasanen/AutoEq) for additional headphone corrections.
- Under **기기 보정**, use **내보내기** to export sound settings to JSON or share EQ and preamp as TXT. Select **가져오기** to import. See the [format notes](docs/presets.md#파일-호환성).

## Remove the effect

Export any profiles you want to keep, turn off **로그인할 때 시작** and choose **종료** in the tray menu. In an elevated PowerShell window, run these commands from the extracted folder.

```powershell
.\wvin-setup.exe status
.\wvin-setup.exe uninstall
.\wvin-setup.exe status
```

Uninstall restores backed-up device effects and the previous machine-wide protection setting. It removes the installed engine and shared configuration. Check playback and confirm `installed: False` before deleting the extracted files. Per-user profiles and cache under `%LOCALAPPDATA%\wvin` and preferences in `HKCU\Software\wvin` remain.

## Troubleshooting and data

- Verify the selected device and Windows playback route. WASAPI exclusive mode or ASIO can bypass processing. Check attachment again after driver updates.
- A reading of `−∞` means near silence. A dash means that peak information is unavailable. The background waveform is hidden in high contrast or with Windows animations off. Exclusive or protected playback may be unavailable to spectrum analysis.
- Hardware detection and built-in presets work locally. Searching fetches an AutoEq index from `raw.githubusercontent.com` with a 14-day cache. Queries are matched locally. Selecting an online model fetches its curve.
- Check `%LOCALAPPDATA%\wvin\error.log` for startup problems or `%TEMP%\wvin-setup.log` for setup failures. Remove names, paths and device IDs before posting diagnostics.

[Build and contribute](CONTRIBUTING.md) · [Design](docs/design.md) · [Security](SECURITY.md) · [Issues](https://github.com/seo-rii/wvin/issues)

wvin source and documentation are available under the [MIT License](LICENSE). [Third-party terms](THIRD_PARTY_NOTICES.md) apply to bundled components.
