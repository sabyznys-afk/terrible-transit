"""Keep this machine's folder names (and the user name in them) out of committed art files.

Blender's FBX exporter writes the absolute path of every texture into the file, whatever path_mode is set to.

python Tools/AssetPipeline/scrub_local_paths.py PATH...           rewrite FBX files, reseal manifest.json checksums
python Tools/AssetPipeline/scrub_local_paths.py --check PATH...   change nothing; exit 2 if a local path is found

A path is replaced by one of the same length that keeps the file name ("./////name.png"), so the FBX structure
stays valid and Unity still finds the texture by name. --check also looks for user-profile paths in other files.
"""
import argparse
import hashlib
import re
import struct
import sys
from pathlib import Path

DRIVE = re.compile(rb"S(....)(?=[A-Za-z]:[\\/])", re.S)     # an FBX string property that starts with a drive letter
PROFILE = re.compile(rb"[A-Za-z]:[\\/]+Users[\\/]")
OTHER = (".png", ".jpg", ".glb", ".gltf", ".json", ".md", ".mtl", ".obj", ".meta", ".py", ".blend", ".txt", ".asset")


def fbx_paths(data):
    """(start, length) of every string property holding an absolute path."""
    for match in DRIVE.finditer(data):
        length = struct.unpack("<I", match.group(1))[0]
        start = match.end()
        value = data[start:start + length]
        if 3 < length < 1024 and len(value) == length and b"\x00" not in value:
            yield start, length


def scrub(data):
    out, changed = bytearray(data), 0
    for start, length in fbx_paths(data):
        name = re.split(rb"[\\/]", data[start:start + length])[-1]
        if len(name) + 2 > length:
            continue
        out[start:start + length] = b"." + b"/" * (length - 1 - len(name)) + name
        changed += 1
    return bytes(out), changed


def files(paths):
    for path in map(Path, paths):
        if path.is_dir():
            yield from sorted(p for p in path.rglob("*") if p.is_file())
        elif path.is_file():
            yield path
        else:
            raise SystemExit(f"not found: {path}")


def reseal(folder, old, new):
    manifest = folder / "manifest.json"
    if manifest.is_file():
        text = manifest.read_bytes()
        if old.encode() in text:
            manifest.write_bytes(text.replace(old.encode(), new.encode()))
            return True
    return False


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("paths", nargs="+")
    args = parser.parse_args()
    found = 0
    for path in files(args.paths):
        suffix = path.suffix.lower()
        if suffix == ".fbx":
            data = path.read_bytes()
            cleaned, count = scrub(data)
            if not count:
                continue
            found += count
            if args.check:
                print(f"LOCAL PATH {path}: {count} in FBX properties")
                continue
            path.write_bytes(cleaned)
            resealed = reseal(path.parent, hashlib.sha256(data).hexdigest(), hashlib.sha256(cleaned).hexdigest())
            print(f"scrubbed {path}: {count}" + (", manifest resealed" if resealed else ""))
        elif args.check and suffix in OTHER and PROFILE.search(path.read_bytes()):
            found += 1
            print(f"LOCAL PATH {path}: user profile folder")
    if args.check:
        print("clean" if not found else f"{found} local paths")
        return 2 if found else 0
    return 0


if __name__ == "__main__":
    sys.exit(main())
