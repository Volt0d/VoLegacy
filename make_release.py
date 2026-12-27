#!/usr/bin/env python3
"""
Builds VoLegacy.dll and packs a release zip.

    python make_release.py --game "C:\\Path\\To\\Granny Legacy"
    python make_release.py --no-build        # pack without the DLL (source-only zip)

Requirements for building: .NET 6+ SDK, and the game with BepInEx 6 IL2CPP already
launched once (so BepInEx/interop/*.dll exist).
"""
import argparse
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
CSPROJ = ROOT / "src" / "VoLegacy" / "VoLegacy.csproj"
OUT_DLL_DIR = ROOT / "build" / "out"
PLUGIN_DIR = ROOT / "plugin"
DIST = ROOT / "dist"
VERSION = "0.1.5"

EXCLUDE_DIRS = {"bin", "obj", "build", "dist", ".git", "__pycache__", ".vs", ".idea"}
EXCLUDE_SUFFIXES = {".zip", ".pyc"}
SITE_FILES = {".nojekyll", "index.html", "styles.css", "mark.svg", "motion.js", "key-viewer.js"}


def build(game: str):
    if not game:
        sys.exit("--game is required to build (path to the Granny Legacy folder).")
    cmd = ["dotnet", "build", str(CSPROJ), "-c", "Release",
           f"-p:GameDir={game}", "-o", str(OUT_DLL_DIR)]
    print(" ".join(cmd))
    if subprocess.call(cmd) != 0:
        sys.exit("Build failed.")
    dll = OUT_DLL_DIR / "VoLegacy.dll"
    if not dll.exists():
        sys.exit("VoLegacy.dll was not produced.")
    PLUGIN_DIR.mkdir(exist_ok=True)
    shutil.copy2(dll, PLUGIN_DIR / "VoLegacy.dll")
    print(f"Built {PLUGIN_DIR / 'VoLegacy.dll'}")


def pack():
    DIST.mkdir(exist_ok=True)
    out = DIST / f"VoLegacy-{VERSION}.zip"
    if out.exists():
        out.unlink()
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as zf:
        for path in sorted(ROOT.rglob("*")):
            rel = path.relative_to(ROOT)
            if path.is_dir():
                continue
            if rel.as_posix() in SITE_FILES:
                continue
            if any(part in EXCLUDE_DIRS for part in rel.parts):
                continue
            if path.suffix.lower() in EXCLUDE_SUFFIXES:
                continue
            zf.write(path, Path("VoLegacy") / rel)
    print(f"Release: {out}")
    return out


def pack_exe():
    payloads = (
        (PLUGIN_DIR / "VoLegacy.dll", "plugin"),
        (ROOT / "Mod" / "VoModMenu.legm", "Mod"),
    )
    for path, _ in payloads:
        if not path.is_file():
            sys.exit(f"Build the bundled payload first: {path}")
    command = [sys.executable, "-m", "PyInstaller", "--noconfirm", "--clean", "--onefile", "--noupx",
               "--name", "VoLegacy-Setup", "--distpath", str(DIST),
               "--workpath", str(ROOT / "build" / "setup"), "--specpath", str(ROOT / "build")]
    for path, directory in payloads:
        command.extend(("--add-data", f"{path}:{directory}"))
    command.append(str(ROOT / "installer" / "installer.py"))
    subprocess.run(command, check=True)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--game", help="path to the game folder (for reference DLLs)")
    ap.add_argument("--no-build", action="store_true", help="skip dotnet build")
    ap.add_argument("--exe", action="store_true", help="also build the Windows setup executable (requires PyInstaller)")
    a = ap.parse_args()
    if not a.no_build:
        build(a.game)
    elif not (PLUGIN_DIR / "VoLegacy.dll").exists():
        print("[!] plugin/VoLegacy.dll is missing: this zip cannot be installed until you build it.")
    pack()
    if a.exe:
        pack_exe()
