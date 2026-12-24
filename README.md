# Shackleton simulator

A lunar surface operations simulator on real terrain from the rim of Shackleton crater.

**Status:** early development. The terrain import and the terrain reader work and are tested.
There is nothing to play yet.

## Build the terrain

Needs Python 3.13. The first run downloads about 130 MB from NASA.

```
pip install -r requirements.txt
python -m tools.terrain.build
```

## Run the tests

The core tests need the .NET 8 SDK and the terrain built above.

```
python -m pytest
dotnet test tests/core
```

## Layout

- `tools/terrain`: downloads NASA height maps and cuts them into tiles
- `unity/Assets/Core`: simulation code in plain C#, with no Unity dependency
- `tests`: tests for both
- `docs/design`: how each model works, its sources and its limits

Data sources are listed in [CREDITS.md](CREDITS.md).
