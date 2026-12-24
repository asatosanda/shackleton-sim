"""Build the terrain and the web player with one command.

    python -m tools.build_web

Unity is found in Unity Hub's default folder. Set UNITY to the editor's path if it is elsewhere.
"""
import os
import platform
import subprocess
import sys

from tools.terrain.build import ROOT

PROJECT = ROOT / "unity"
OUTPUT = ROOT / "build" / "web"


def unity_path():
    if os.environ.get("UNITY"):
        return os.environ["UNITY"]
    version = (PROJECT / "ProjectSettings" / "ProjectVersion.txt").read_text().split()[1]
    return {
        "Darwin": f"/Applications/Unity/Hub/Editor/{version}/Unity.app/Contents/MacOS/Unity",
        "Windows": rf"C:\Program Files\Unity\Hub\Editor\{version}\Editor\Unity.exe",
        "Linux": os.path.expanduser(f"~/Unity/Hub/Editor/{version}/Editor/Unity"),
    }[platform.system()]


def main():
    unity = unity_path()
    if not os.path.exists(unity):
        sys.exit(f"Unity was not found at {unity}. Set UNITY to the path of the editor.")
    for step in ("tools.terrain.build", "tools.sun.ephemeris"):
        subprocess.run([sys.executable, "-m", step], cwd=ROOT, check=True)
    subprocess.run([unity, "-batchmode", "-quit", "-projectPath", PROJECT, "-buildTarget", "WebGL",
                    "-executeMethod", "Shackleton.Editor.Builder.Web", "-customBuildPath", OUTPUT,
                    "-logFile", "-"], check=True)
    print(f"Built {OUTPUT}. To play it: python -m http.server -d {OUTPUT}")


if __name__ == "__main__":
    main()
