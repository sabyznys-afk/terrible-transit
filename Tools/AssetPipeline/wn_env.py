"""Locate the project-local wrong-nebula toolchain. Dev tools only; nothing here ships with the game."""
import os
import shutil
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
TOOLCHAIN = Path(os.environ.get("TT_TOOLCHAIN", r"D:\TerribleTransitCo\toolchain"))
SRC = TOOLCHAIN / "wrong-nebula" / "src"
ENGINES = ("sculta", "hullyeah", "bonedry", "jolteon")
BLENDER_CANDIDATES = (
    os.environ.get("BLENDER_EXE", ""),
    r"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe",
    r"D:\SteamLibrary\steamapps\common\Blender\blender.exe",  # hung on --version when run headless
)


def release_dir(engine):
    return SRC / engine / "target" / "release"


def binary(engine, mcp=False):
    """Absolute path of an engine executable; raises if it has not been built."""
    name = engine + ("-mcp" if mcp and engine != "bonedry" else "")
    path = release_dir(engine) / (name + (".exe" if os.name == "nt" else ""))
    if not path.is_file():
        raise FileNotFoundError(f"{path} missing; run Tools/AssetPipeline/setup_toolchain.ps1")
    return str(path)


def env():
    """Process environment with engines on PATH and temp/cache on the toolchain drive."""
    result = dict(os.environ)
    result["PATH"] = os.pathsep.join([str(release_dir(e)) for e in ENGINES] + [result.get("PATH", "")])
    tmp = TOOLCHAIN / "tmp"
    tmp.mkdir(parents=True, exist_ok=True)
    result.update(TEMP=str(tmp), TMP=str(tmp), PYTHONDONTWRITEBYTECODE="1",
                  npm_config_cache=str(TOOLCHAIN / "npm-cache"),
                  PLAYWRIGHT_BROWSERS_PATH=str(TOOLCHAIN / "playwright"))
    return result


def blender():
    for candidate in BLENDER_CANDIDATES:
        if candidate and Path(candidate).is_file():
            return candidate
    found = shutil.which("blender")
    if not found:
        raise FileNotFoundError("Blender not found; set BLENDER_EXE")
    return found
