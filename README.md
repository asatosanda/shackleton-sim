# Shackleton simulator

[![Tests](https://github.com/asatosanda/shackleton-sim/actions/workflows/tests.yml/badge.svg?branch=main)](https://github.com/asatosanda/shackleton-sim/actions/workflows/tests.yml)

![A rover driving and digging near the rim of Shackleton crater](docs/images/drive-and-dig.gif)

Drive a solar-powered rover on real terrain from the rim of Shackleton crater, near the Moon's south pole.
The ground comes from NASA's laser maps, and the Sun and its long shadows are right for any date from 2026 to
2046. The wheels slip and sink in lunar soil, and digging moves the soil without losing any.

**[Play it in your browser](https://asatosanda.github.io/shackleton-sim/)** ·
[Validation report](VALIDATION.md) · [Performance](PERFORMANCE.md) · [Design notes](docs/design)

## The mission

Press **M**. Drive 1 km to a crater the Sun does not reach, dig 50 L of soil, and bring it back before the
battery runs out. The date decides how much sunlight there is on the way. To watch an autopilot do it, press
**P** before you record anything.

| Keys | |
| --- | --- |
| W A S D | Drive |
| G, H | Dig, dump |
| Z | Sleep and charge |
| T | Speed up time, to 8x |
| Drag, scroll, Tab | Look, zoom, fly freely |
| `,` and `.` | Change the date, before a mission |
| R, P, C | Record, replay, save telemetry as CSV |
| F, `[` and `]`, U | Helper light, exposure, hide the text |

## Build it

You need Python 3.13 and Unity 6000.3.31f1 with Web Build Support. From a fresh clone:

```
python3 build.py
```

This downloads about 280 MB from NASA, prepares the data and builds the player. To play it, run
`python3 -m http.server -d build/web` and open http://localhost:8000.

GitHub runs the same data step and Unity build on every push. The full command has not been run with Unity on a
Mac or Windows computer yet.

To work in the Unity editor, run `python3 build.py --data`, open the `unity` folder, and choose
**Shackleton > Create scene** from the menu.

## How it is built

The simulation is plain C# with no Unity code, in `unity/Assets/Core`. It moves in fixed steps and uses only
arithmetic that rounds the same way everywhere, so a recorded session replays bit for bit in the browser or
without graphics. Unity, in `unity/Assets/View`, only draws the result and reads the keys. Python tools turn
NASA's maps and JPL's ephemeris into small files that the player loads as you drive. The scene is created
from code, and GitHub tests and publishes every push.

| Folder | |
| --- | --- |
| `unity/Assets/Core` | Terrain, sunlight, soil, wheels, power, mission, recordings |
| `unity/Assets/View` | Drawing, shaders, camera, controls |
| `tools/terrain`, `tools/sun` | Import NASA's data |
| `tools/replay`, `tools/mission` | Replay a recording, or play many missions, without graphics |
| `tools/illumination`, `tools/curves`, `tools/validate` | Compare the models with their references |
| `tests` | Tests for the import and the simulation |
| `docs/design` | How each model works, its sources and limits |

## How good is it?

| Model | Result |
| --- | --- |
| Terrain slopes | Within 0.34° of NASA's slope map for 99% of points |
| Permanent shadow | 38.5% of the area, against 38.9% on NASA's map |
| Wheels | Typical errors of 22% for pull and 25% for sinkage against tests on Earth |
| Digging | Soil volume conserved exactly |
| Replay | A 50-minute mission identical in Chrome and without graphics |

**Known limits.** The wheel model gives too little pull at low slip and is not corrected for lunar gravity. The
power each activity uses is estimated from NASA's battery figures. Craters under 16 m are made up from a
published law. The [validation report](VALIDATION.md) lists every check and what is not proven.

## Run the tests

You need the .NET 8 SDK, and the data from `python3 build.py --data`.

```
.venv/bin/python -m pytest
dotnet test tests/core
```

To replay a session you recorded in the browser:

```
dotnet run -c Release --project tools/replay -- shackleton-recording.txt
```

## Credits

Terrain and sunlight maps are from NASA Goddard Space Flight Center, and the Sun's position is from NASA's Jet
Propulsion Laboratory. NASA does not endorse this project. Sources are listed in [CREDITS.md](CREDITS.md).
