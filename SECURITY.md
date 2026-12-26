# Security

## Reporting an issue

Please report security concerns privately. If **Report a vulnerability** is available on the [Security tab](https://github.com/seo-rii/wvin/security), use that form. Otherwise open an issue requesting a private contact channel without technical details. Wait for the maintainer to establish one before sharing your report.

Include the affected commit, Windows version, component, impact and minimal reproduction steps. Redact account names, local paths, device IDs and tokens. Do not attach listening history, audio recordings or complete diagnostic logs.

## Scope and trust

- Target the current `main` branch. Build artifacts are experimental snapshots. Check the source revision and keep untrusted DLLs and executables out of the extracted directory.
- Waveforms use endpoint peak metadata. The main window and tray panel default to frequency bars. While bars are visible in any window, wvin uses a shared WASAPI loopback stream to analyze all playback on the selected output in memory. To avoid loopback, select **파형** for both backgrounds and the separate display. No administrator access, installed effect or microphone input is required. No audio is saved to disk or sent over the network.
- The optional setup helper runs elevated. The app requests `--allow-unsigned` after confirmation. It changes `DisableProtectedAudioDG` for the whole PC and restarts Windows Audio. This weakens protection for audio processing and may interrupt protected media. Avoid this setup on machines that require protected audio.
- The installed effect loads in the Windows audio engine. Its live configuration is shared by users on this PC. Treat these files and imported profiles as untrusted input. Per-user profiles are separate from shared engine settings.
- Disabling correction, quitting the UI or detaching an output does not restore the machine setting. Keep the setup helper available for [full removal](README.en.md#remove-the-effect). Do not store personal files under the installed engine or shared configuration directories. Uninstall removes both directories.

For ordinary playback problems, see [troubleshooting](README.en.md#troubleshooting-and-data).
