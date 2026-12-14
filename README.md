# HexWindows

Lightweight Windows 11 system-tray customization studio that adds GPU-accelerated window transitions using **Direct3D 11**, **DirectComposition**, and **HLSL** pixel shaders — with **zero DLL injection** and **zero DWM patching**.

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
- **HexWindows Studio UI**: Dark-mode customization dialog (`Personalizza (Studio)...` in tray) with live preview buttons, scale & duration sliders, and per-event color pickers.
- **Color Palettes**: `Standard`, `Orbita B`, `Monochrome`, `Cyberpunk`, `Warm Amber`, or `Custom`.
- **Accessibility Modes**:
  - **Normal**
  - **High Contrast** (crisp borders & high-contrast hues)
  - **ColorBlind-Safe** (Okabe-Ito palette: Bluish-Green / Sky Blue / Vermilion)
  - **Reduced Motion** (caps duration to `<= 220 ms`, disables directional waves)
- **Focus Switch Reveal**: Uncovers previously occluded window areas with neutral colorless hexagons (`100% transparent → 0% transparent`).
- **Zero idle GPU usage**: Direct3D 11 device & shaders are released after idle, and fullscreen games/apps are automatically excluded.

## Download & Run

Download `HexWindows-win-x64.zip` from [Releases](../../releases), extract it anywhere, and run `HexWindows.exe`.

Right-click the hexagon icon in the Windows system tray to open **Personalizza (Studio)...**, switch palettes or accessibility modes, or test transitions live.

## Build from Source

Requires [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 10/11 (x64):

```powershell
# Build & run
dotnet run --project src\HexWindows\HexWindows.csproj -c Release

# Publish standalone single-file executable
dotnet publish src\HexWindows\HexWindows.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

### CLI Helpers

| Command | Description |
|---|---|
| `HexWindows.exe --selftest <dir>` | Renders offscreen test frames for all 4 shaders (`Hexagon`, `Pixelate`, `Iris`, `Glitch`) into `<dir>` |
| `HexWindows.exe --demo close\|open\|minimize` | Runs a one-shot live preview on the foreground window and exits |

Settings and logs are stored in `%APPDATA%\HexWindows\` (`settings.json`, `hexwindows.log`).

## Known Limitations

- System UI, tooltips, owner windows, borderless fullscreen apps, and D3D fullscreen games are intentionally skipped.
- Elevated (Administrator) windows cannot be hidden for the Open transition due to Windows UIPI, though Minimize and Close still animate.

## License

[MIT](LICENSE)
