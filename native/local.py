"""A version to try on this PC before anybody else gets it: native/out/local, with "Otium Local" on the desktop.

    python native/local.py            build it and put it there (about a minute)
    python native/local.py --quick    keep the app that was built last, take only the engine anew
    python native/local.py --fresh    also take a new copy of the library, and lose what was tried in the old one

It stands beside the installed Otium and shares nothing with it: its own window, its own port and a copy of the library. The copy leaves out
every sign-in, key and account name, so nothing that is done in it can reach Simkl, MyAnimeList, Google Drive or an online profile.
"""
import json
import os
import shutil
import socket
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import pack

PLACE = pack.OUT / "local"
APP, LIBRARY = PLACE / "app", PLACE / "library"
REAL = Path(os.environ.get("APPDATA", "")) / "Otium"
# Named one by one, so that whatever is added later stays out until somebody has thought about it.
FILES = ("library.json", "overrides.json", "personal.json", "tiers.json", "years.json", "recent.json", "fun.json", "covers.json", "radar.json", "discover.json", "gaps.json", "simkl-folded.json")
FOLDERS = ("sources", "me", "covers", "cache")
SETTINGS = ("profile", "look", "off")


def running():
    with socket.socket() as s:
        s.settimeout(0.3)
        return s.connect_ex(("127.0.0.1", 8767)) == 0


def copy_library(real=REAL, to=LIBRARY):
    data = to / "data"
    if to.exists():
        shutil.rmtree(to)
    data.mkdir(parents=True)
    for n in FILES:
        if (real / "data" / n).exists():
            shutil.copy2(real / "data" / n, data / n)
    for n in FOLDERS:
        if (real / "data" / n).exists():
            shutil.copytree(real / "data" / n, data / n, ignore=shutil.ignore_patterns("update"))
    had = json.loads((real / "config.json").read_text(encoding="utf-8")) if (real / "config.json").exists() else {}
    config = {k: had[k] for k in SETTINGS if k in had}
    config["profile"] = {**config.get("profile", {}), "welcomed": True}
    config["updates"] = {"auto": False, "channel": "beta"}
    config["tell"] = {"on": False, "closed": False}
    (to / "config.json").write_text(json.dumps(config, ensure_ascii=False, indent=1), encoding="utf-8")


def shortcut():
    """On the desktop, wherever Windows keeps it."""
    code = ("$d=[Environment]::GetFolderPath('Desktop'); $s=(New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $d 'Otium Local.lnk')); "
            "$s.TargetPath=$env:OTIUM_AT; $s.WorkingDirectory=(Split-Path $env:OTIUM_AT); $s.Description='Otium, a version to try before anybody gets it'; $s.Save()")
    subprocess.run(["powershell", "-NoProfile", "-Command", code], env={**os.environ, "OTIUM_AT": str(APP / "Otium.exe")}, check=True)


def main():
    if running():
        sys.exit("Otium Local is open. Close it first, then run this again.")
    pack.assemble()
    if APP.exists():
        shutil.rmtree(APP)
    shutil.copytree(pack.PACK, APP)
    (APP / "local.txt").write_text("This copy is for trying things out. See native/local.py.\n", encoding="utf-8")
    fresh = "--fresh" in sys.argv or not (LIBRARY / "config.json").exists()
    if fresh:
        copy_library()
    shortcut()
    print(f"Otium Local {(APP / 'engine' / 'VERSION').read_text().strip()} is ready, with {'a new copy of the library' if fresh else 'the library it had'}")


if __name__ == "__main__":
    main()
