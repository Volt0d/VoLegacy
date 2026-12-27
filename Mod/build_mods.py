"""Build the repository's .legm packages for a BepInEx-enabled Granny Legacy install."""
import argparse
import json
import subprocess
import tempfile
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo


ROOT = Path(__file__).resolve().parent


def pack(project: Path, game: Path):
    manifest = project.parent / "manifest.json"
    entry = json.loads(manifest.read_text(encoding="utf-8"))["entryAssembly"]
    package = ROOT / f"{project.stem}.legm"
    with tempfile.TemporaryDirectory() as temp:
        out = Path(temp)
        subprocess.run(
            ["dotnet", "build", str(project), "-c", "Release", f"-p:GameDir={game}", "-o", temp],
            check=True,
        )
        temporary = package.with_suffix(".tmp")
        try:
            with ZipFile(temporary, "w") as archive:
                for target, source in (("manifest.json", manifest), (entry, out / Path(entry).name)):
                    archive.writestr(ZipInfo(target), source.read_bytes(), compress_type=ZIP_DEFLATED)
            temporary.replace(package)
        finally:
            temporary.unlink(missing_ok=True)
    print(f"Built {package}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", required=True, type=Path, help="Granny Legacy installation directory")
    args = parser.parse_args()
    pack(ROOT / "VoModMenu" / "VoModMenu.csproj", args.game.resolve())
