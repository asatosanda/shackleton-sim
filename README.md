# Shackleton simulator

A lunar surface operations simulator on real terrain from the rim of Shackleton crater.

**Status:** early development. You can drive a stand-in rover on the real terrain in a browser, under
the real sun for any date from 2026 to 2046. It slips and sinks in lunar soil, digs, and leaves tracks.
It runs on solar power, and one mission asks for soil from a crater the Sun does not reach.
Sessions can be recorded and replayed with identical results.

Play it: https://asatosanda.github.io/shackleton-sim/

## Build and play

Needs Python 3.13 and Unity 6000.3.31f1 with Web Build Support. The first run downloads about
280 MB from NASA.

```
pip install -r requirements.txt
python -m tools.build_web
python -m http.server -d build/web
```

Then open http://localhost:8000. GitHub also builds the player on every push and publishes it to
the `gh-pages` branch.

To work in the Unity editor, run `python -m tools.terrain.build` and
`python -m tools.sun.ephemeris`, open the `unity` folder, and
choose **Shackleton > Create scene** from the menu.

## The mission

Press M. Drive about 1 km to the dark crater, dig 50 L of soil and bring it back before the battery runs
out. Hold Z to sleep and charge, and press T to run up to eight times faster. The date decides how much
sunlight there is, so change it with `,` and `.` before you start. To watch an autopilot do it, press P
before recording anything. [How it works](docs/design/mission.md).

## Record and replay

Press R to start recording and R again to stop. The browser downloads a text file. Press P to
replay it, or replay it without graphics:

```
dotnet run --project tools/replay -- shackleton-recording.txt
```

## Run the tests

The core tests need the .NET 8 SDK and the terrain and sun table from
`python -m tools.terrain.build` and `python -m tools.sun.ephemeris`.

```
python -m pytest
dotnet test tests/core
```

To compare the sunlight with NASA's maps, which takes about two minutes:

```
dotnet run -c Release --project tools/illumination -- average data/illumination/average
python -m tools.validate.illumination
```

## Layout

- `tools/terrain`: downloads NASA height maps and cuts them into tiles
- `tools/sun`: makes the table of sun positions from JPL's ephemeris
- `tools/illumination`, `tools/validate`: compare the sunlight with NASA's maps
- `tools/replay`: replays a recording without graphics
- `tools/mission`: plays the mission without graphics, for one date or many, and draws the results
- `unity/Assets/Core`: simulation code in plain C#, with no Unity dependency
- `unity/Assets/View`: draws the terrain, the sunlight and the rover
- `unity/Assets/Editor`: creates the scene and builds the web player
- `tests`: tests for the import and the core
- `docs/design`: how each model works, its sources and its limits

Data sources are listed in [CREDITS.md](CREDITS.md).
