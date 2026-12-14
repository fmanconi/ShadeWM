# HexWindows

Lightweight Windows 11 system-tray utility that adds GPU-accelerated **Burn My Windows**-style hexagonal window transitions using **Direct3D 11**, **DirectComposition**, and **HLSL** pixel shaders — with **zero DLL injection** and **zero DWM patching**.

![Hexagon window transition preview](docs/anteprima-hexagon.png)

### Transition Stages & Effects

| 1. Hex Split & Wave | 2. Color Transition | 3. Dissolve | Bonus: Glitch |
|---|---|---|---|
| ![Stage 1](docs/anteprima-hexagon-onda1.png) | ![Stage 2](docs/anteprima-hexagon.png) | ![Stage 3](docs/anteprima-hexagon-onda2.png) | ![Glitch](docs/anteprima-glitch.png) |

## Features

- **Open**: Green hexagons in varied shades emerge from the bottom, compact into the window shape, and transition smoothly into the real window colors.
- **Minimize**: Splits into hexagons from the top-right corner, transitioning into muted blue before fading out.
- **Close**: Splits into hexagons from the top-right corner, transitioning into deep crimson that darkens progressively as it disappears.
- **Focus Switch Reveal**: When bringing a covered window to the front, its previously covered area emerges through neutral colorless hexagons (100% transparent → 0% transparent).
- **Bonus Glitch Shader**: Optional CRT/signal glitch transition selectable from the tray menu.
- **Zero idle GPU usage**: Direct3D 11 device & shaders are released automatically after idle, and fullscreen games/apps are automatically excluded.

## Download & Run

Download `HexWindows-win-x64.zip` from [Releases](../../releases), extract it anywhere, and run `HexWindows.exe`.

Right-click the hexagon icon in the Windows system tray to:
- Toggle **Close / Minimize / Open / Focus Switch Reveal**
- Customize **Colors**, **Hexagon Scale**, **Duration**, and **Click Wave**
- Enable **Start with Windows**
- Test transitions live without closing windows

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
| `HexWindows.exe --selftest <dir>` | Renders test frames offscreen via D3D11 (`Hexagon` & `Glitch`) into `<dir>` |
| `HexWindows.exe --demo close\|open\|minimize` | Runs a one-shot live preview on the foreground window and exits |

Settings and logs are stored in `%APPDATA%\HexWindows\` (`settings.json`, `hexwindows.log`).

## Known Limitations

- System UI, tooltips, owner windows, borderless fullscreen apps, and D3D fullscreen games are intentionally skipped.
- Elevated (Administrator) windows cannot be hidden for the Open transition due to Windows UIPI, though Minimize and Close still animate.

## License

[MIT](LICENSE)
