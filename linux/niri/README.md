# ShadeWM on niri

The four ShadeWM effects as [niri custom shader animations](https://yalter.github.io/niri/Configuration:-Animations#custom-shader) for window open and close. There is no daemon or extension: a script turns the GLSL shaders in `../gnome/shaders` into a niri config file.

## Install

Requires niri (tested on 26.04) and Python 3, no extra packages.

```bash
./linux/niri/shadewm-niri.py -o ~/.config/niri/shadewm.kdl
```

Then add this line at the end of `~/.config/niri/config.kdl`, after any `animations` block of your own:

```kdl
include "shadewm.kdl"
```

niri reloads the config on save. To uninstall, remove the `include` line.

## Options

| Option | Values | Default |
|---|---|---|
| `--effect` | `hexagon`, `pixelate`, `iris`, `glitch` | `hexagon` |
| `--open-effect`, `--close-effect` | an effect, or `none` to keep niri's animation | `--effect` |
| `--palette` | `standard`, `orbitab`, `monochrome`, `cyberpunk`, `warmamber` | `standard` |
| `--open-color`, `--close-color` | `#RRGGBB`, override the palette | |
| `--accessibility` | `normal`, `high-contrast`, `colorblind-safe`, `reduced-motion` | `normal` |
| `--duration` | milliseconds | `450` |
| `--scale` | vertical cell density | `16` |
| `--wave-mix` | `0` random order, `1` directional wave | `1` |

For example:

```bash
./linux/niri/shadewm-niri.py --open-effect iris --close-effect glitch --palette cyberpunk -o ~/.config/niri/shadewm.kdl
```

Run the script again after changing options or updating the shaders.

## Differences from the other versions

- No minimize/unminimize effect: niri has no minimize.
- No focus switch effect: niri has no shader animation for focus changes.
- No settings UI or live switching: settings are baked into the generated file.
- The wave origin is fixed (center on open, top right on close), as in the GNOME extension.
- niri documents custom shaders as not covered by its config backwards compatibility, so a future release may require changes here.
