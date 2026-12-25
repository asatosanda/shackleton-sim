"""Build everything from a fresh clone and get a web player, with one command:

    python3 build.py

It makes a virtual environment in .venv, downloads NASA's data, prepares the terrain and sun table,
and has Unity build the player. Add --data to stop before Unity. Unity is found in Unity Hub's
default folder. Set UNITY to the editor's path if it is elsewhere.
"""
import os
import platform
import subprocess
import sys
import venv
from pathlib import Path

ROOT = Path(__file__).resolve().parent
PROJECT = ROOT / "unity"
OUTPUT = ROOT / "build" / "web"


def python():
    """The virtual environment's Python, with the packages installed."""
    folder = ROOT / ".venv"
    path = folder / ("Scripts/python.exe" if os.name == "nt" else "bin/python")
    if not path.exists():
        print("Making a virtual environment in .venv", flush=True)
        venv.create(folder, with_pip=True)
    subprocess.run([path, "-m", "pip", "install", "-q", "--disable-pip-version-check", "-r", ROOT / "requirements.txt"], check=True)
    return path


def unity_path():
    if os.environ.get("UNITY"):
        path = Path(os.environ["UNITY"])
        if not path.exists():
            sys.exit(f"UNITY is set to {path}, but nothing is there.")
        return path
    version = (PROJECT / "ProjectSettings" / "ProjectVersion.txt").read_text().split()[1]
    editors, inside = {
        "Darwin": (Path("/Applications/Unity/Hub/Editor"), "Unity.app/Contents/MacOS/Unity"),
        "Windows": (Path(r"C:\Program Files\Unity\Hub\Editor"), "Editor/Unity.exe"),
        "Linux": (Path.home() / "Unity/Hub/Editor", "Editor/Unity"),
    }[platform.system()]
    path = editors / version / inside
    if not path.exists():
        found = sorted(p.name for p in editors.iterdir()) if editors.exists() else []
        sys.exit(f"This project needs Unity {version} with Web Build Support, from Unity Hub.\n"
                 f"Installed in {editors}: {', '.join(found) or 'nothing'}")
    return path


def main():
    if sys.version_info < (3, 13):
        sys.exit(f"Python 3.13 or newer is needed. This is {platform.python_version()}.")
    if sys.argv[1:] not in ([], ["--data"]):
        sys.exit(__doc__)
    # Look for Unity first, so a missing editor shows up before the download.
    unity = None if "--data" in sys.argv else unity_path()
    run = python()
    for step in ("tools.terrain.build", "tools.sun.ephemeris"):
        subprocess.run([run, "-m", step], cwd=ROOT, check=True)
    if unity is None:
        return
    print("Unity is building the web player. The first time takes several minutes.", flush=True)
    result = subprocess.run([unity, "-batchmode", "-quit", "-projectPath", PROJECT, "-buildTarget", "WebGL",
                             "-executeMethod", "Shackleton.Editor.Builder.Web", "-customBuildPath", OUTPUT, "-logFile", "-"])
    if result.returncode or not (OUTPUT / "index.html").exists():
        sys.exit("Unity could not build the player. Close the project if it is open in the editor, and check in "
                 "Unity Hub that Web Build Support is installed. The messages above say more.")
    print(f"\nBuilt {OUTPUT}\nTo play: python3 -m http.server -d build/web\nThen open http://localhost:8000")


if __name__ == "__main__":
    main()
