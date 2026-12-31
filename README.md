# RoFrame

**A lightweight, open-source Roblox FPS unlocker and performance toolkit for Windows.**

RoFrame aims to give players greater control over their Roblox experience without DLL injection, memory modification, or unnecessary background processes.

## Features

- Automatic Roblox installation detection.
- Custom FPS limits.
- Unlimited FPS option.
- Enable/disable toggle.
- Automatic configuration backups.
- Persistent preferences.
- Lightweight, standalone executable.
- No administrator permissions required.

## Installation

1. Launch the portable x64 `RoFrame.exe`.
2. Close Roblox Player, choose a cap, switch on **FPS adjustment**, and click **Apply**.
3. Reopen Roblox. To restore the original cap, close Roblox, switch off **FPS adjustment**, and click **Apply** again.

RoFrame v0.1.1 uses WPF and [WPF UI](https://github.com/lepoco/wpfui). The app reuses existing preferences and backups under `%LOCALAPPDATA%\RobloxFpsUnlocker`. **Unlimited** writes 9999 to the settings file. **Configured FPS cap** shows the saved setting, while actual frame rate can differ.

## How it works

RoFrame modifies the `FramerateCap` value inside Roblox's local `GlobalBasicSettings_13.xml` configuration file.

It does not inject code, modify process memory, bypass anti-cheat systems, or modify Roblox executables.

Custom FPS limits above 240 are not officially supported by Roblox and may be restricted or reset by client updates.

## Roadmap

| Feature | Status |
|---|---|
| Custom FPS unlocker | In development |
| Custom FPS counter | Planned |
| Performance overlay | Planned |
| Frame-time monitoring | Planned |
| Performance benchmarking | Planned |
| Image sharpening | Planned |
| Colour correction | Planned |
| Motion blur | Experimental concept |
| Frame generation | Experimental concept |

## System requirements

- Windows 10 or Windows 11 (64-bit).
- Roblox Player installed.

## Build and test

Use the .NET 8 SDK. The first build may download dependencies. The published executable includes its runtime and works offline.

```powershell
dotnet run --project Tests/Tests.csproj
dotnet publish App/RoFrame.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o publish
```

## Development status

RoFrame is currently in early development. Features may be incomplete, unsupported, or subject to change.

## Contributing

Bug reports, feature suggestions, and pull requests are welcome.

## Disclaimer

RoFrame is an independent project and is not affiliated with, endorsed by, or associated with Roblox Corporation.

Roblox updates may affect functionality.

---

**Less overhead. More control. RoFrame.**
