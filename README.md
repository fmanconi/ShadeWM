# ShadeWM

<img src="docs/logo.png" alt="ShadeWM logo" width="96">

ShadeWM animates Windows 11 windows when you close, minimize or switch between them. It is a tray app that draws with Direct3D 11, DirectComposition and HLSL pixel shaders, without injecting DLLs or patching DWM.

![Hexagon window transition preview](docs/anteprima-hexagon.png)

### Transition Stages & Shaders

| 1. Hex Split & Wave | 2. Color Transition | 3. Dissolve | Bonus: Glitch |
|---|---|---|---|
| ![Stage 1](docs/anteprima-hexagon-onda1.png) | ![Stage 2](docs/anteprima-hexagon.png) | ![Stage 3](docs/anteprima-hexagon-onda2.png) | ![Glitch](docs/anteprima-glitch.png) |

## Features

- **4 GPU Shaders** (selectable independently for Open, Minimize, Close, and Focus Switch):
  - **Hexagon**: 2-layer hexagonal split, separation, color shift, and dissolve (originating from center on new windows/focus switch, from bottom on unminimize, and from top-right on close/minimize).
  - **Pixelate**: Mosaic block decomposition.
  - **Iris**: Soft radial wipe with frosted ring.
  - **Glitch**: CRT/signal tear, RGB split, and scanline collapse.
- **Settings window**: dark-mode dialog (`Settings...` in the tray menu) with live preview buttons, scale & duration sliders, and per-event color pickers.
- **Color Palettes**: `Standard`, `Orbita B`, `Monochrome`, `Cyberpunk`, `Warm Amber`, or `Custom`.
- **Accessibility Modes**:
  - **Normal**
  - **High Contrast** (stronger colors)
  - **ColorBlind-Safe** (Okabe-Ito palette: Bluish-Green / Sky Blue / Vermilion)
  - **Reduced Motion** (caps duration to `<= 220 ms`, disables directional waves)
- **Focus Switch Reveal**: Uncovers previously occluded window areas with neutral colorless hexagons (`100% transparent → 0% transparent`).
- Fullscreen games and apps are excluded automatically.

## Install

1. Download `ShadeWM-<version>-setup.exe` from [Releases](../../releases) and run it. It installs for the current user, without administrator rights.
2. The installer is not code-signed, so Windows SmartScreen may warn you: choose **More info**, then **Run anyway**.
3. ShadeWM lives near the clock. Double-click the hexagon icon to open the settings, or right-click it for the menu.

The interface is in English, or in Italian when Windows is set to Italian. Uninstalling from **Settings > Apps** restores the Windows minimize animation and removes the start-up entry. Your preferences stay in `%APPDATA%\ShadeWM`.

## Build from Source

Requires [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 10/11 (x64):

```powershell
# Build & run
dotnet run --project src\ShadeWM\ShadeWM.csproj -c Release

# Publish standalone single-file executable
dotnet publish src\ShadeWM\ShadeWM.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish

# Build the installer (needs Inno Setup 6)
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

### CLI Helpers

| Command | Description |
|---|---|
| `ShadeWM.exe --selftest <dir>` | Renders offscreen test frames for all 4 shaders (`Hexagon`, `Pixelate`, `Iris`, `Glitch`) into `<dir>` |
| `ShadeWM.exe --demo close\|open\|minimize` | Runs a one-shot live preview on the foreground window and exits (ShadeWM must not be running) |

Settings and logs are stored in `%APPDATA%\ShadeWM\` (`settings.json`, `ShadeWM.log`).

## Known Limitations

- The **Open** transition is off by default: without DLL injection a new window flashes for one frame before the effect starts.
- System UI, tooltips, owner windows, borderless fullscreen apps, and D3D fullscreen games are intentionally skipped.
- Elevated (Administrator) windows cannot be hidden for the Open transition due to Windows UIPI, though Minimize and Close still animate.

## Linux (GNOME Shell 45–50+)

An experimental GNOME Shell extension (`shadewm@fmanconi.github.io`) with all 4 GLSL shaders, color palettes, accessibility modes, and Libadwaita preferences is included in `linux/gnome/`:

```bash
cd linux/gnome
./install.sh
```

## License

[MIT](LICENSE)
