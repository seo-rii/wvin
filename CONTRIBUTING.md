# Contributing to wvin

Issues and pull requests in English or Korean are welcome. Use [Issues](https://github.com/seo-rii/wvin/issues) for reproducible bugs and feature proposals. Follow [SECURITY.md](SECURITY.md) for sensitive reports.

## Build on Windows 11 x64

Install the .NET 10 SDK, Visual Studio 2022 or newer with **Desktop development with C++**, the Windows 11 SDK (10.0.26100 or later) and CMake 3.20 or newer with support for the installed Visual Studio generator. Run the following from the repository root in Developer PowerShell. NuGet restores the managed dependencies on the first build.

```powershell
cmake -S . -B build/windows -A x64
cmake --build build/windows --config Release
ctest --test-dir build/windows -C Release --output-on-failure
dotnet test tests/Wvin.Tests/Wvin.Tests.csproj -c Release
```

The native tests run the DSP and load the APO in a test host. Neither test suite installs an effect. Use a fresh output folder when publishing.

```powershell
dotnet publish src/Wvin.Setup/Wvin.Setup.csproj -c Release -o artifacts/wvin -p:DebugType=none
dotnet publish src/Wvin.App/Wvin.App.csproj -c Release -o artifacts/wvin -p:DebugType=none
Copy-Item build/windows/Release/wvinapo.dll artifacts/wvin
```

Run `artifacts/wvin/wvin.exe` from the complete folder. For the [CI](https://github.com/seo-rii/wvin/blob/main/.github/workflows/build.yml) UI check, use PowerShell 7 in an interactive Windows session and quit any running instance from the tray first.

```powershell
./scripts/smoke.ps1 -App artifacts/wvin/wvin.exe -Out artifacts/smoke
```

Screenshots can contain device names. Use a clean test account for shared results. Opening the app can update the active configuration of an existing wvin installation. The smoke test never invokes setup. Read the [system change and recovery instructions](README.md#remove-the-effect) before testing installation on a dedicated machine.

## Cross-build from Linux

Install CMake, Ninja, clang-cl, lld, LLVM resource tools, .NET 10 SDK and a Windows SDK/CRT prepared with [xwin](https://github.com/Jake-Shadle/xwin) using `xwin splat`. Use the directory containing `crt` and `sdk`.

```bash
WVIN_WINSDK=/path/to/splat bash scripts/build.sh
```

This runs host DSP and managed tests and replaces `artifacts/wvin` with a Windows x64 build. The APO host and window tests require Windows.

## Before opening a pull request

- Branch from `main`. Keep the change focused and describe how to reproduce and verify it. Include the Windows build, audio path and sample rate when relevant. Redact personal details.
- Add tests for behavior changes. For UI changes, check both themes, keyboard controls, reduced motion and more than one scaling factor. Test output switching and silence for metering changes.
- Keep allocations, locks, I/O and UI work off the real-time processing thread. See [design notes](docs/design.md) and update both config readers when changing the binary format.
- For device presets, document the source, model and assumptions in [the preset guide](docs/presets.md) or [shared laptop table](docs/devices.md). Only submit work that can be distributed under the project [license](LICENSE). Do not include personal profiles, machine logs or unlicensed measurement data.
- Write the default documentation in English. Keep [the English README](README.md) and [한국어](README.ko.md) in sync. Use the `.ko.md` suffix for Korean guides and link each translation to its counterpart.
- Verify the artifact includes `resources.pri`, the setup executable, the APO, documentation and runtime notices.
