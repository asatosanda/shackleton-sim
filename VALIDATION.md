# Validation report

Each model in the simulator, next to what it was compared with. Every number here was measured by this
repository's code. The design note linked in each section has the equations, sources and limits.

| Model | Compared with | Result | Verdict |
| --- | --- | --- | --- |
| [Terrain](#terrain) | NASA's height and slope maps | Heights within 0.035 m, slopes within 0.34° for 99% of points | Import is correct |
| [Small craters](#small-craters) | A published size law | Counts follow it | Unvalidated for this site |
| [Sun position](#sun) | JPL's ephemeris, and a separate method | Under 0.0001°, and 0.04° | Validated |
| [Shadows](#sun) | Slow ray tracing | 99.5% agree | Validated |
| [Average sunlight](#sun) | NASA's 18.6-year map | Typically 1.6 points apart, permanent shadow 38.5% against 38.9% | Good, except on the brightest crests |
| [Soil brightness](#soil-brightness) | The published model | Largest difference 0.00008 | Matches the model, unvalidated for this site |
| [Wheels](#wheels) | Wheel tests on Earth | Median error 22% for pull, 10% for torque, 25% for sinkage | Rough, weak at low slip |
| [Digging](#digging) | Exact soil count, a published calculation | No soil lost, force within 3% | Force unvalidated against a measurement |
| [Solar power](#power) | NASA's figures for VIPER | 452 W against about 450 W | Panels good, loads unvalidated |
| [Replay](#replay) | The same session on another platform | Identical, bit for bit | Validated on Linux and in Chrome |

## Least certain

1. **Wheels in lunar gravity.** The tests were done on Earth. Theory says wheels may sink deeper on the
   Moon for the same load, and no correction is made.
2. **Power used by each activity.** Worked out from how long VIPER's battery lasts, not measured.
3. **The motors' 70% efficiency.** A guess.
4. **Force on the digging blade.** Published models differ by a factor of two or more.
5. **Craters under 16 m and the soil's brightness at this site.** Both use values from other parts of the Moon.

## Terrain

![Slopes on the Shackleton rim map](docs/images/slopes.png)

The stored terrain reproduces NASA's heights to within half a storage step. Its slopes differ from NASA's
slope map by 0.10° at the median and 0.56° at most.

**Limit:** NASA made its slope map from the same heights, so this proves the import, not the terrain. About
91% of the 5 m points were filled in between laser tracks by the map's authors, who give a median height
error of 0.37 m. [More](docs/design/terrain-import.md)

## Small craters

![Synthesized craters against the published law](docs/images/crater-counts.png)

Craters under 16 m across are too small for NASA's data, so they are made up from a published law.

**Limit:** the law was fitted to larger craters at the Apollo 15 site. Nothing here shows that the real rim
looks like this. [More](docs/design/small-craters.md)

## Sun

![Average sunlight, NASA and simulator](docs/images/average-sunlight.png)

The Sun's position comes from JPL's DE440 ephemeris. Shadows were compared with ray tracing from 12,000
random places and moments, and none were opposite. Averaged over 18.6 years, sunlight correlates with NASA's
map at 0.944, and 97.4% of pixels agree on being in permanent shadow or not.

**Limit:** the brightest crests get 41% sunlight here and 68% on NASA's map. Most of that gap comes from
averaging finer terrain over NASA's 60 m pixels. With one point per pixel it is 62%, so 6 points remain
unexplained. [More](docs/design/sun-and-shadows.md)

## Soil brightness

![Soil brightness in Chrome against the Hapke model](docs/images/soil-curve.png)

The shader was read back from Chrome and compared with the published Hapke model at 48,600 pairs of angles.

**Limit:** the model's values were measured within 30° of the equator. Whether they hold at the pole was not
tested. [More](docs/design/soil-reflectance.md)

## Wheels

![Wheel model against single-wheel tests](docs/images/wheel-tests.png)

No value was tuned to these tests. The wheel is 157 mm in radius with an 80 N load.

**Limits:** at 10% slip the model gives almost no pull, and the test wheel pulled 14 N. So this rover probably
slips more on gentle ground than a real one would. The test values were read off a paper's figures. The
smooth wheel fits worse, with median errors of 39%, 19% and 29%.

On lunar soil the rover climbs 16° and slides back at 17°. NASA requires VIPER, with similar mass and wheels,
to climb 15°. [More](docs/design/wheel-and-soil.md)

## Digging

![A simulated pile against an exact cone](docs/images/soil-pile.png)

Heights are whole numbers, so soil is conserved exactly. After 15,000 random moves on random slopes, the total
had not changed by a single step. A poured pile settles to the shape of a 35° cone.

**Limit:** the blade force agrees with a published calculation (246 N), not with an experiment.
[More](docs/design/digging.md)

## Power

One panel facing the Sun gives 320 W, which is NASA's figure for VIPER. With a corner toward the Sun the model
gives 452 W, and NASA says about 450 W. That second number was not put in. The rover's own check for sunlight
agrees with ray tracing at 100.0% of 12,000 points.

**Limit:** the check uses a 10 m grid and misses small bumps. On one drive that overstated the time in sunlight
by 4 points. [More](docs/design/power.md)

## Replay

A whole 50-minute mission, 150,561 ticks, was played without graphics on Linux and replayed in Chrome. Every
fingerprint of the state matched, and so did the CSV log, byte for byte. A session recorded in Chrome also
replays identically on Linux.

**Limit:** Mac and Windows desktop builds have not been compared.
[More](docs/design/simulation-and-replay.md)

## The mission

![Mission result by start date](docs/images/mission-sweep.png)

This is a use of the models, not a test of them. The mission is made up. What it shows is that the result
depends on sunlight: the same drive succeeds on some dates and runs out of battery on others.
[More](docs/design/mission.md)

## Repeat these checks

Run `python3 build.py --data` first, then use the Python in `.venv`:

```
.venv/bin/python -m pytest -s
dotnet test tests/core
dotnet run -c Release --project tools/illumination -- rays
dotnet run -c Release --project tools/illumination -- average data/illumination/average
.venv/bin/python -m tools.validate.illumination
dotnet run -c Release --project tools/replay -- unity/Assets/View/Resources/DemoMission.txt
```

GitHub runs all of these on every push, with fewer moments in the sunlight average. To draw the plots again:

```
dotnet run -c Release --project tools/curves -- data/curves
.venv/bin/python -m tools.validate.models
```

Two checks run in the browser and write to its console: open the page with `?check=soil` or `?check=mission`.
