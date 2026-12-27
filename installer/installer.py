#!/usr/bin/env python3
"""
VoLegacy installer for Granny Legacy (Unity IL2CPP + BepInEx 6).

Usage:
    python installer.py                       # auto-detect the game, ask if not found
    python installer.py --game "D:\\Games\\Granny Legacy"
    python installer.py --uninstall           # remove VoLegacy (keeps your Mods folder)
    python installer.py --uninstall --remove-bepinex

Package layout expected next to this script:
    ../plugin/VoLegacy.dll     the compiled plugin
    ../deps/BepInEx*.zip       (optional) BepInEx 6 IL2CPP x64 zip, used if BepInEx is missing
"""

import argparse
import hashlib
import json
import shutil
import string
import sys
import tempfile
import urllib.request
import zipfile
from datetime import datetime
from pathlib import Path

APP = "VoLegacy"
VERSION = "0.1.5"
GAME_NAME = "Granny Legacy"

FROZEN = getattr(sys, "frozen", False)
ROOT = Path(sys._MEIPASS) if FROZEN else Path(__file__).resolve().parent.parent
PLUGIN_DLL = ROOT / "plugin" / "VoLegacy.dll"
DEPS_DIR = (Path(sys.executable).resolve().parent if FROZEN else ROOT) / "deps"
OFFICIAL_MOD = ROOT / "Mod" / "VoModMenu.legm"
OFFICIAL_MOD_ID = "volt0d.vomod-menu"

BEPINEX_DOWNLOAD_PAGE = "https://builds.bepinex.dev/projects/bepinex_be"
BEPINEX_ZIP_NAME = "BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793+dbc82f0.zip"
BEPINEX_DOWNLOAD_URL = f"{BEPINEX_DOWNLOAD_PAGE}/793/{BEPINEX_ZIP_NAME.replace('+', '%2B')}"
BEPINEX_SHA256 = "5b63d7d0e92a2448ccd13b738ff95ff1cc1026c6d718555d4df8e6c824953ac4"
BEPINEX_MAX_SIZE = 64 * 1024 * 1024
MANIFEST_NAME = "volegacy_install.json"


# ----------------------------------------------------------------------------
# Helpers
# ----------------------------------------------------------------------------

def info(msg=""):
    print(msg)


def fail(msg, code=1):
    print(f"\n[ERROR] {msg}")
    sys.exit(code)


def ask_yes_no(question, default=True, assume_yes=False):
    if assume_yes:
        return True
    suffix = "[Y/n]" if default else "[y/N]"
    while True:
        answer = input(f"{question} {suffix} ").strip().lower()
        if not answer:
            return default
        if answer in ("y", "yes"):
            return True
        if answer in ("n", "no"):
            return False


def is_game_dir(path: Path) -> bool:
    return (path / f"{GAME_NAME}.exe").is_file() and (path / f"{GAME_NAME}_Data").is_dir()


def is_il2cpp(path: Path) -> bool:
    return (path / "GameAssembly.dll").exists()


def candidate_dirs():
    """Likely install locations on Windows (Steam default + library folders on every drive)."""
    seen = []
    rel_paths = [
        Path("Program Files (x86)/Steam/steamapps/common"),
        Path("Program Files/Steam/steamapps/common"),
        Path("SteamLibrary/steamapps/common"),
        Path("Steam/steamapps/common"),
        Path("Games"),
        Path("Program Files (x86)/Epic Games"),
        Path("Program Files/Epic Games"),
    ]
    for letter in string.ascii_uppercase:
        drive = Path(f"{letter}:/")
        try:
            if not drive.exists():
                continue
        except OSError:
            continue
        for rel in rel_paths:
            p = drive / rel / GAME_NAME
            if p not in seen:
                seen.append(p)
    return seen


def pick_game_dir(arg_game):
    if arg_game:
        return Path(arg_game).expanduser().resolve()

    for cand in candidate_dirs():
        try:
            if is_game_dir(cand):
                info(f"Found the game: {cand}")
                return cand
        except OSError:
            continue

    info(f"Could not find {GAME_NAME} automatically.")

    # Try a folder picker dialog
    try:
        import tkinter
        from tkinter import filedialog

        root = tkinter.Tk()
        root.withdraw()
        root.attributes("-topmost", True)
        chosen = filedialog.askdirectory(title=f"Select the {GAME_NAME} folder")
        root.destroy()
        if chosen:
            return Path(chosen).resolve()
    except Exception:
        pass

    typed = input(f"Paste the path to the {GAME_NAME} folder: ").strip().strip('"')
    if not typed:
        fail("No game folder given.")
    return Path(typed).expanduser().resolve()


def find_bepinex_zip():
    if not DEPS_DIR.is_dir():
        return None
    zips = sorted(DEPS_DIR.glob("BepInEx*.zip"))
    # Prefer an IL2CPP x64 build
    for z in zips:
        name = z.name.lower()
        if "il2cpp" in name and "x64" in name:
            return z
    return zips[0] if zips else None


def bepinex_installed(game: Path) -> bool:
    return (game / "BepInEx" / "core" / "BepInEx.Unity.IL2CPP.dll").exists()


def download_bepinex(target: Path):
    info("Downloading the official BepInEx Windows x64 build...")
    digest = hashlib.sha256()
    total = 0
    with urllib.request.urlopen(BEPINEX_DOWNLOAD_URL, timeout=25) as response, target.open("wb") as output:
        while chunk := response.read(128 * 1024):
            total += len(chunk)
            if total > BEPINEX_MAX_SIZE:
                raise ValueError("BepInEx download exceeded the expected size.")
            digest.update(chunk)
            output.write(chunk)
    if digest.hexdigest() != BEPINEX_SHA256:
        raise ValueError("BepInEx download did not match the official build checksum.")


def atomic_install(source: Path, target: Path):
    target.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=target.parent, suffix=".tmp", delete=False) as file:
        temp = Path(file.name)
    try:
        shutil.copy2(source, temp)
        temp.replace(target)
    finally:
        temp.unlink(missing_ok=True)


def install_official_mod(mods_dir: Path):
    if not OFFICIAL_MOD.is_file():
        return

    target = mods_dir / f"{OFFICIAL_MOD_ID}.legm"
    atomic_install(OFFICIAL_MOD, target)
    state = mods_dir / "load-order.json"
    try:
        order = json.loads(state.read_text(encoding="utf-8")) if state.exists() else []
        if not isinstance(order, list) or not all(isinstance(entry, dict) for entry in order):
            raise ValueError("Invalid load order.")
    except (OSError, ValueError):
        info("[!] VoMod Menu was copied, but the existing load-order file needs attention.")
        return
    if any(str(entry.get("Id", entry.get("id", ""))).lower() == OFFICIAL_MOD_ID for entry in order):
        info("[OK] VoMod Menu updated. Its existing enabled setting was kept.")
        return
    order.append({"Id": OFFICIAL_MOD_ID, "Enabled": True})
    with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", dir=mods_dir, suffix=".tmp", delete=False) as file:
        temp = Path(file.name)
        json.dump(order, file, indent=2)
    try:
        temp.replace(state)
    finally:
        temp.unlink(missing_ok=True)
    info("[OK] VoMod Menu installed and enabled. Press Insert in the game.")


def extract_with_backup(zip_path: Path, game: Path, backup_dir: Path):
    """Extract a zip into the game folder; back up any file that would be overwritten."""
    written, backed_up = [], []
    with zipfile.ZipFile(zip_path) as zf:
        for member in zf.infolist():
            if member.is_dir():
                continue
            target = (game / member.filename).resolve()
            if game.resolve() not in target.parents:
                continue  # zip-slip protection
            rel = target.relative_to(game.resolve())
            if target.exists():
                backup_target = backup_dir / rel
                backup_target.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(target, backup_target)
                backed_up.append(str(rel))
            target.parent.mkdir(parents=True, exist_ok=True)
            with zf.open(member) as src, open(target, "wb") as dst:
                shutil.copyfileobj(src, dst)
            written.append(str(rel))
    return written, backed_up


def read_manifest(game: Path):
    path = game / "BepInEx" / MANIFEST_NAME
    if not path.exists():
        path = game / MANIFEST_NAME
    if path.exists():
        try:
            return json.loads(path.read_text(encoding="utf-8")), path
        except (OSError, ValueError):
            pass
    return None, path


# ----------------------------------------------------------------------------
# Install / uninstall
# ----------------------------------------------------------------------------

def install(game: Path, assume_yes: bool):
    info(f"\n=== {APP} {VERSION} installer ===")
    info(f"Game folder: {game}")

    if not game.is_dir():
        fail("That folder does not exist.")

    if not is_game_dir(game):
        fail(f"Select the folder containing {GAME_NAME}.exe and {GAME_NAME}_Data.")

    if not is_il2cpp(game):
        info("[!] GameAssembly.dll not found: this game may not be IL2CPP.")
        info("    VoLegacy is built for BepInEx 6 IL2CPP.")
        if not ask_yes_no("Continue anyway?", default=False, assume_yes=assume_yes):
            fail("Cancelled.", 0)

    if not PLUGIN_DLL.exists():
        fail(
            f"Plugin not found: {PLUGIN_DLL}\n"
            "       Build it first (see README: python make_release.py --game <path>) "
            "or use an official release zip."
        )

    backup_dir = game / ".volegacy_backup" / datetime.now().strftime("%Y%m%d_%H%M%S")
    manifest = {
        "app": APP,
        "version": VERSION,
        "installed_at": datetime.now().isoformat(timespec="seconds"),
        "bepinex_installed_by_us": False,
        "bepinex_files": [],
        "backup_dir": None,
        "plugin_dir": "BepInEx/plugins/VoLegacy",
    }

    # 1. BepInEx
    previous, _ = read_manifest(game)
    if bepinex_installed(game):
        info("[OK] BepInEx is already installed.")
        if previous and previous.get("bepinex_installed_by_us"):
            # Remember that we installed it on an earlier run
            for key in ("bepinex_installed_by_us", "bepinex_files", "backup_dir"):
                manifest[key] = previous.get(key, manifest[key])
    else:
        zip_path = find_bepinex_zip()
        if zip_path is None and not FROZEN:
            fail(
                "BepInEx 6 (IL2CPP) is not installed and no BepInEx zip was found in 'deps/'.\n"
                f"       Download 'BepInEx-Unity.IL2CPP-win-x64-*.zip' from:\n"
                f"       {BEPINEX_DOWNLOAD_PAGE}\n"
                "       put it into the 'deps' folder next to this installer and run again."
            )
        if zip_path is None:
            if not ask_yes_no("Download the official BepInEx 6 build from builds.bepinex.dev?",
                              default=True, assume_yes=assume_yes):
                fail("Cancelled. No files were installed.", 0)
            with tempfile.TemporaryDirectory(prefix="volegacy-deps-") as directory:
                downloaded = Path(directory) / BEPINEX_ZIP_NAME
                try:
                    download_bepinex(downloaded)
                except (OSError, ValueError) as error:
                    fail(f"Could not download BepInEx: {error}")
                written, backed_up = extract_with_backup(downloaded, game, backup_dir)
        else:
            info(f"Installing BepInEx from {zip_path.name} ...")
            written, backed_up = extract_with_backup(zip_path, game, backup_dir)
        manifest["bepinex_installed_by_us"] = True
        manifest["bepinex_files"] = written
        manifest["backup_dir"] = str(backup_dir) if backed_up else None
        info(f"[OK] BepInEx installed ({len(written)} files).")

    # 2. Plugin
    plugin_dir = game / "BepInEx" / "plugins" / "VoLegacy"
    atomic_install(PLUGIN_DLL, plugin_dir / "VoLegacy.dll")
    info(f"[OK] Plugin copied to {plugin_dir}")

    # 3. Mods folder
    mods_dir = game / "Mods"
    mods_dir.mkdir(exist_ok=True)
    if FROZEN:
        install_official_mod(mods_dir)
    info(f"[OK] Mods folder: {mods_dir}")

    # 4. Manifest (used by uninstall)
    manifest_path = game / "BepInEx" / MANIFEST_NAME
    manifest_path.parent.mkdir(parents=True, exist_ok=True)
    manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")

    info("\nDone!")
    if manifest["bepinex_installed_by_us"]:
        info("Note: the first launch after installing BepInEx takes a while")
        info("(it generates interop assemblies). Wait for the main menu.")
    info("Start the game: a VoMods button will appear under Shop.")


def uninstall(game: Path, remove_bepinex: bool, assume_yes: bool):
    info(f"\n=== Uninstalling {APP} ===")
    info(f"Game folder: {game}")

    manifest, manifest_path = read_manifest(game)

    plugin_dir = game / "BepInEx" / "plugins" / "VoLegacy"
    plugin_file = plugin_dir / PLUGIN_DLL.name
    if plugin_file.is_file():
        plugin_file.unlink()
        if not any(plugin_dir.iterdir()):
            plugin_dir.rmdir()
        info("[OK] Plugin removed.")
    else:
        info("Plugin folder not found, nothing to remove.")

    if remove_bepinex:
        if not manifest or not manifest.get("bepinex_installed_by_us"):
            info("[!] BepInEx was not installed by this installer; leaving it alone.")
        elif ask_yes_no("Remove BepInEx files installed by VoLegacy?", default=False, assume_yes=assume_yes):
            for rel in manifest.get("bepinex_files", []):
                p = (game / rel).resolve()
                if game in p.parents and p.is_file():
                    p.unlink()
            backup = manifest.get("backup_dir")
            backup_dir = Path(backup).resolve() if backup else None
            if backup_dir and (game / ".volegacy_backup").resolve() in backup_dir.parents and backup_dir.is_dir():
                shutil.copytree(backup_dir, game, dirs_exist_ok=True)
                info("[OK] Original files restored from backup.")
            manifest_path.unlink(missing_ok=True)
            info("[OK] BepInEx removed.")
            return

    if manifest_path.exists():
        if manifest and manifest.get("bepinex_installed_by_us"):
            info("(BepInEx was installed by VoLegacy and was kept. "
                 "Use --remove-bepinex to remove it too.)")
        else:
            manifest_path.unlink()

    info("Your Mods folder was kept. Done.")


# ----------------------------------------------------------------------------

def main():
    parser = argparse.ArgumentParser(description=f"{APP} installer for {GAME_NAME}")
    parser.add_argument("--game", help="path to the game folder")
    parser.add_argument("--uninstall", action="store_true", help="remove VoLegacy")
    parser.add_argument("--remove-bepinex", action="store_true", help="with --uninstall: also remove BepInEx")
    parser.add_argument("-y", "--yes", action="store_true", help="do not ask questions")
    args = parser.parse_args()

    game = pick_game_dir(args.game)

    if args.uninstall:
        uninstall(game, args.remove_bepinex, args.yes)
    else:
        install(game, args.yes)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        print("\nCancelled.")
        sys.exit(1)
    except (OSError, ValueError, zipfile.BadZipFile) as error:
        fail(str(error))
    finally:
        if FROZEN and len(sys.argv) == 1 and sys.stdin.isatty():
            try:
                input("\nPress Enter to close this window.")
            except (EOFError, KeyboardInterrupt):
                pass
