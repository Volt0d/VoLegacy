# VoMod Menu

**VoMod Menu** is a local sandbox mod for *Granny Legacy* 1.9.2. It opens with **Insert** and closes with **Escape**.

## Official Downloads

This repository is the only official download source for VoMod Menu. This folder contains maintainer-published packages only, with source code and instructions so you can inspect or build each package yourself.

## Features

- **Spawn Items:** search or filter the scene catalog, inspect monochrome previews rendered from the actual in-game models, and choose the quantity and spawn distance. Items with no usable mesh get a category icon.
- **Favorites:** save frequently used items for quick access. Favorites persist across launches.
- **ESP:** toggle names, distances, boxes, and lines. Filter enemies and items separately and set the maximum range.
- **World:** change game speed or field of view, add a camera fill light, and remove the last spawned object or clear them all.
- **Local Rewards:** maintain an unlimited local coin balance, grant rainbow item skins, show the trophy, complete local achievements, and unlock the in-game shop options.
- **Help:** see the keybind and a quick explanation of each section.

While the menu is open, gameplay input is suspended and the cursor is confined to the game window. Press **Escape** to close the menu and resume the run.

Rewards are stored in the local game profile and require confirmation. The mod does not call account, purchase, or achievement APIs for Game Jolt or Steam.

## Install

The [Windows setup](https://github.com/Volt0d/VoLegacy/releases/latest/download/VoLegacy-Setup.exe) installs VoLegacy and VoMod Menu together. To install the mod separately:

1. Install the [latest VoLegacy release](https://github.com/Volt0d/VoLegacy/releases/latest), then download [VoModMenu.legm](VoModMenu.legm).
2. In VoMods, open **Add Mods → Open Install Folder** and copy the `.legm` file there.
3. Use **Refresh → Install Mod**, then enable **VoMod Menu** in **Installed Mods**.
4. Restart the game and press **Insert** to open or close the menu. Start a run to populate the item catalog and use ESP.

VoMod Menu replaces the former Fullbright and Invincibility packages in this repository. If you previously installed either package, remove it from **Installed Mods** if you no longer use it.

## Build from source

With Python 3 and the .NET 6+ SDK, first launch the game once with BepInEx 6 IL2CPP to generate interop assemblies. From the repository root:

```powershell
py make_release.py --game "C:\Path\To\Granny Legacy"
py Mod/build_mods.py --game "C:\Path\To\Granny Legacy"
```

The second command builds the [mod source](VoModMenu/) and writes `Mod/VoModMenu.legm` with the manifest and compiled DLL.
