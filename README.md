# Rhythm Input V1.0 Portable

Rhythm Input maps supported rhythm instruments to a virtual Xbox 360 controller. This repository is based on the **Dialog Update x64** public release. The C# source was reconstructed from that archived release's assemblies because there was no Git commit containing the original source snapshot. Original comments and file boundaries may differ. The portability changes are source changes applied after reconstruction.

## Build

On Windows, install the .NET 8 SDK and the .NET Framework 4.7.2 targeting pack. Open `RhythmInput.sln` in Visual Studio or build from the repository root.

```powershell
dotnet build .\RhythmInput.sln -c Release
```

Open `src\Dashboard\bin\Release\net472\Rhythm Input.exe` from its output folder. Keep its DLLs together. The exact embedded Packaged adapter from the public release is included as `src/Dashboard/adapter`. The native adapter source is under `native/`. The adapters still require their supported Windows driver and GameInput configuration.

## Portable data

The distributed source tree starts with no user data. The app creates `RhythmInputData\` beside the executable when it needs to save profiles, settings, timing preferences, logs, or driver recovery records. Moving that folder with the app keeps those settings. A fresh copy without that folder starts with defaults and shows the first-use gem hint.

Windows auto-start is disabled in this source edition. ViGEmBus and any manually approved receiver driver changes remain Windows-level components. For a public distribution with the in-app ViGEmBus prompt, include the official [ViGEmBus 1.22.0 installer](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0) beside the application as `ViGEmBusSetup.exe`. The source ZIP excludes the installer.

## Repository layout

- `src/Dashboard/` contains the WinForms app and embedded assets.
- `src/RB4InstrumentMapper.Core/` contains the instrument capture and mapping code.
- `native/` contains the Packaged bridge source.
- `vendor/` contains the dependency assemblies from the archived public release.
- `docs/` contains the original public release guide.
- `licenses/` contains third-party notices available with the archived release.
