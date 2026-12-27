<div align="center">
  <img src="mark.svg" alt="" width="84" height="84">
  <h1>VoLegacy</h1>
  <p><strong>Tools for the dark.</strong></p>
  <p>An in-game mod manager and local sandbox for Granny Legacy.</p>
  <p>
    <a href="https://volt0d.github.io/VoLegacy/">Website</a> ·
    <a href="https://github.com/Volt0d/VoLegacy/releases/latest">Downloads</a> ·
    <a href="Mod/README.md">Official Mods</a> ·
    <a href="Mod/FORMAT.md">Package Format</a>
  </p>
</div>

## Overview

| Component | What it does |
| --- | --- |
| **VoLegacy** | Adds **VoMods** below **Shop** for installing, enabling, removing, and reordering `.legm` mods. |
| **VoMod Menu** | Opens with **Insert** and adds real item previews, spawning, favorites, ESP, world controls, and local rewards. |
| **GitHub Pages** | The [project website](https://volt0d.github.io/VoLegacy/) links to the official releases and installation guide. |

This repository is the only official source of VoLegacy downloads. The [Mod folder](Mod/) contains maintainer-published packages and their source code. Item previews are rendered from your copy of the game at runtime; no game models or textures are bundled.

## Quick Start

1. Download [VoLegacy-Setup.exe](https://github.com/Volt0d/VoLegacy/releases/latest/download/VoLegacy-Setup.exe) and run it on Windows x64.
2. Select your existing [Granny Legacy 1.9.2](Legacy%20guide.md) folder. The EXE contains the VoLegacy loader and VoMod Menu, not the game. If BepInEx is missing, the installer can download the pinned official build after asking.
3. Launch Granny Legacy and press **Insert** to open VoMod Menu. Press **Escape** to close it. The first BepInEx launch can take longer while it generates the interop assemblies.

For a manual install, unpack the [release ZIP](https://github.com/Volt0d/VoLegacy/releases/latest), run `install.bat` with Python 3, and install `Mod/VoModMenu.legm` through VoMods. If BepInEx is missing, place the [official BepInEx Windows x64 ZIP](https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip) in `deps/` first.

The install folder is `Mods/Install`; the active package folder is `Mods`. In **Installed Mods**, use **Load Earlier** and **Load Later** to change the startup order. New mods start disabled, and enabling, disabling, or reordering applies after restart. `uninstall.bat` removes VoLegacy and keeps your `Mods` folder.

## Build From Source

With Python 3, the .NET 6+ SDK, and a game installation already launched once with BepInEx:

```powershell
py make_release.py --game "C:\Path\To\Granny Legacy"
py Mod/build_mods.py --game "C:\Path\To\Granny Legacy"
py make_release.py --no-build --exe
```

These commands build `plugin/VoLegacy.dll` and `Mod/VoModMenu.legm`, then package both in `dist/VoLegacy-0.1.5.zip` and `dist/VoLegacy-Setup.exe`. The `--exe` option requires PyInstaller 6 on Windows. The website is plain HTML, CSS and JavaScript in the root of `main`, published with GitHub Pages.

## Troubleshooting

- Open **VoMods → Open Log** or read `BepInEx/LogOutput.log`.
- If **VoMods** does not appear, check that BepInEx loaded VoLegacy. If the game uses a different Shop button label, update `ShopButtonName` in `BepInEx/config/volt0d.volegacy.cfg`.
- If the sandbox has no items listed, start a run. VoMod Menu populates its catalog from the current game scene.

Unofficial tools for Granny Legacy.
