"""Copy the mod's game files into RimWorld's Mods folder, and nothing else.

The repo holds source code, build output, tools and .git next to the game
files. RimWorld's Workshop uploader sends everything in the mod folder and
ignores .gitignore, so the Mods folder is filled only by this script: it
deletes what is there (except the files RimWorld generates itself) and copies
the game files in fresh. Never edit, build or run tools inside the Mods folder.

Run from anywhere, with RimWorld closed:  python tools/deploy.py
"""

import os
import shutil
import sys
from pathlib import Path

# Config
REPO_ROOT = Path(__file__).resolve().parent.parent
MOD_DIR = Path(r"D:\SteamLibrary\steamapps\common\RimWorld\Mods\rimfluence")
PACKAGE_ID = "anto18671.rimfluence"
# Everything the game loads. Nothing outside this list reaches the Mods folder.
GAME_PATHS = ["About", "1.6", "1.7", "Defs", "Languages", "Patches", "Textures", "LoadFolders.xml", "LICENSE"]
# File types allowed inside the folders above. Anything else stops the deploy.
ALLOWED_SUFFIXES = {".xml", ".png", ".dll", ".txt"}
# The only assemblies the mod ships.
EXPECTED_DLLS = {"1.6/Assemblies/Rimfluence.dll", "1.7/Assemblies/Rimfluence.dll"}
# Holds the Workshop item id, so an upload updates the existing item instead of creating a new one.
PUBLISHED_ID_FILE = "About/PublishedFileId.txt"
# Files RimWorld 1.7 writes into the mod folder itself (baked textures). Left in place.
GAME_GENERATED = {"Assets.zip", "Assets.zip.fingerprint", "Assets.zip.roles", "Assets.zip.stamps"}
SOURCE_DIR = REPO_ROOT / "Source" / "Rimfluence"


def fail(message):
    print(f"Deploy stopped, nothing was changed: {message}")
    sys.exit(1)


def check_mod_dir():
    """Refuse to clear a folder that is the repo, or that holds anything but Rimfluence."""
    real_mod = Path(os.path.realpath(MOD_DIR))
    real_repo = Path(os.path.realpath(REPO_ROOT))
    if real_mod == real_repo or real_repo in real_mod.parents or real_mod in real_repo.parents:
        fail(f"{MOD_DIR} points into the repo (a link or junction?). It must be a separate folder.")
    if not MOD_DIR.exists() or not any(MOD_DIR.iterdir()):
        return
    about = MOD_DIR / "About" / "About.xml"
    if not about.is_file() or PACKAGE_ID not in about.read_text(encoding="utf-8").lower():
        fail(f"{MOD_DIR} is not empty and is not a Rimfluence folder, so it will not be cleared.")
    for entry in MOD_DIR.rglob("*"):
        if entry.is_symlink() or entry.is_junction():
            fail(f"{entry} is a link or junction. Remove it by hand first.")


def game_files():
    """Return the repo-relative path of every file to deploy, after checking them."""
    files = []
    for entry in GAME_PATHS:
        path = REPO_ROOT / entry
        if path.is_file():
            files.append(entry)
        elif path.is_dir():
            for f in sorted(path.rglob("*")):
                if not f.is_file():
                    continue
                rel = f.relative_to(REPO_ROOT).as_posix()
                if f.suffix.lower() not in ALLOWED_SUFFIXES:
                    fail(f"{rel} is not a game file type ({', '.join(sorted(ALLOWED_SUFFIXES))}).")
                files.append(rel)
        else:
            fail(f"{entry} is missing from the repo.")
    dlls = {f for f in files if f.lower().endswith(".dll")}
    if dlls != EXPECTED_DLLS:
        fail(f"expected exactly {sorted(EXPECTED_DLLS)}, found {sorted(dlls)}.")
    if PUBLISHED_ID_FILE not in files:
        fail(f"{PUBLISHED_ID_FILE} is missing. Without it the next upload creates a new Workshop item.")
    return files


def warn_if_stale():
    newest_source = max(f.stat().st_mtime for f in SOURCE_DIR.glob("*.cs"))
    for dll in sorted(EXPECTED_DLLS):
        if (REPO_ROOT / dll).stat().st_mtime < newest_source:
            print(f"Warning: {dll} is older than the C# source. Build first if you changed code.")


def clear_mod_dir():
    for entry in MOD_DIR.iterdir():
        if entry.name in GAME_GENERATED:
            continue
        if entry.is_dir():
            shutil.rmtree(entry)
        else:
            entry.unlink()


def copy_files(files):
    for rel in files:
        dest = MOD_DIR / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(REPO_ROOT / rel, dest)


def verify(files):
    found = {f.relative_to(MOD_DIR).as_posix() for f in MOD_DIR.rglob("*") if f.is_file()}
    extra = sorted(found - set(files) - GAME_GENERATED)
    if extra:
        print(f"Error: unexpected files in {MOD_DIR}: {extra}")
        sys.exit(1)


def main():
    check_mod_dir()
    files = game_files()
    warn_if_stale()
    MOD_DIR.mkdir(parents=True, exist_ok=True)
    clear_mod_dir()
    copy_files(files)
    verify(files)
    size_kb = sum((MOD_DIR / f).stat().st_size for f in files) / 1024
    workshop_id = (REPO_ROOT / PUBLISHED_ID_FILE).read_text(encoding="utf-8").strip()
    print(f"Deployed {len(files)} game files ({size_kb:.0f} KB) to {MOD_DIR}")
    print(f"Upload from RimWorld to update https://steamcommunity.com/sharedfiles/filedetails/?id={workshop_id}")


if __name__ == "__main__":
    main()
