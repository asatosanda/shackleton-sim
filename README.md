# Shackleton simulator

A lunar surface operations simulator on real terrain from the rim of Shackleton crater.

**Status:** early development. You can fly over the real terrain in a browser. The sun is a
placeholder and there is no rover yet.

## Build and play

Needs Python 3.13 and Unity 6000.3.31f1 with Web Build Support. The first run downloads about
130 MB from NASA.

```
pip install -r requirements.txt
python -m tools.build_web
python -m http.server -d build/web
```

Then open http://localhost:8000. GitHub also builds the player on every push and publishes it to
the `gh-pages` branch.

To work in the Unity editor, run `python -m tools.terrain.build`, open the `unity` folder, and
choose **Shackleton > Create scene** from the menu.

## Run the tests

The core tests need the .NET 8 SDK and the terrain from `python -m tools.terrain.build`.

```
python -m pytest
dotnet test tests/core
```

## Layout

- `tools/terrain`: downloads NASA height maps and cuts them into tiles
- `unity/Assets/Core`: simulation code in plain C#, with no Unity dependency
- `unity/Assets/View`: loads and draws the terrain
- `unity/Assets/Editor`: creates the scene and builds the web player
- `tests`: tests for the import and the core
- `docs/design`: how each model works, its sources and its limits

Data sources are listed in [CREDITS.md](CREDITS.md).
