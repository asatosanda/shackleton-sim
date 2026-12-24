# Sun and shadows

## What it does

Finds where the Sun and Earth are for any moment from 2026 to 2046, and which ground the Sun
reaches. At the pole the Sun circles within about 1.5 degrees of the horizon, so a mountain 150 km
away can still put the rim in the dark.

![Average sunlight, NASA and this simulator](../images/average-sunlight.png)

## Model

**Sun position.** `tools.sun.ephemeris` reads JPL's DE440 ephemeris with NASA's SPICE toolkit. It
writes the direction to the Sun and to Earth every 6 hours, in the frame of NASA's lunar maps, with
light travel time included. `SunTable` interpolates with a cubic through the four nearest rows.

**Elevation on a curved Moon.** "Up" tips as you move across the map, by distance / Moon radius. In
the grids, the Sun's elevation is therefore a little different at every point.

**Shadows.** The heights sit on a square grid. The sweep starts at the edge nearest the Sun and moves
away from it line by line, carrying the height of the shadow:

    shadow(here) = max(ground(before), shadow(before)) − step × tan(sun elevation here)

Ground below the shadow height is dark. This takes one pass, however long the shadows are.

**Partial shadow.** The Sun is half a degree wide. The sweep carries one shadow height for its lower
edge and one for its upper edge, plus the distance to the ridge doing the blocking. Together they give
the visible share of the disk.

**Nested grids.** Shadows enter each grid from the next larger one.

| Grid | Spacing | Width |
| --- | --- | --- |
| Far mountains | 160 m | 328 km |
| Surroundings | 40 m | 41 km |
| Rim | 10 m | 15 km |
| Around the camera, with small craters | 0.5 m | 256 m |

The work is spread over many frames. The picture changes only when a whole set is finished.

**Rover shadow.** The ground shader checks whether the path to the Sun crosses any of ten boxes shaped
like the rover.

**Earthshine.** Earth is treated as a matte sphere with a geometric albedo of 0.37, dimmed by its
phase. At full Earth that is about 1/10,000 of sunlight. It shows only at high exposure.

## Sources

- Park et al. (2021), "The JPL Planetary and Lunar Ephemerides DE440 and DE441", Astronomical
  Journal 161, 105. [Kernel files](https://naif.jpl.nasa.gov/pub/naif/generic_kernels/)
- Mazarico et al. (2011), "Illumination conditions of the lunar polar regions using LOLA
  topography", Icarus 211, 1066–1081. [Maps](https://pgda.gsfc.nasa.gov/products/69)
- Meeus, "Astronomical Algorithms", 2nd edition, chapter 53, for the independent check.

## Validation

**Sun position**

| Check | Largest difference |
| --- | --- |
| Interpolated table against JPL's ephemeris, 300 moments between rows | Under 0.0001° |
| JPL's ephemeris against Meeus' method with a different lunar theory, 500 moments | 0.04° |

Meeus' method leaves out small wobbles of a few hundredths of a degree, which fits the second row.

**Shadows against a separate method.** `tools/illumination rays` walks toward the Sun from 12,000
random points and moments, on the exact sphere. 99.5% agree within a tenth of the Sun's disk, and
none are opposite.

**Sunlight against NASA's map**, averaged over 18.6 years at 2,000 moments. The first two columns
average the simulator's grid over each 60 m pixel. The last one uses a single point per pixel.

| | 10 m grid, 15 km | 40 m grid, 41 km | One point per pixel, 15 km |
| --- | --- | --- | --- |
| Typical difference, percentage points | 1.6 | 2.1 | 1.5 |
| Correlation | 0.944 | 0.954 | 0.947 |
| Permanently shadowed, simulator | 38.5% | 16.9% | 38.3% |
| Permanently shadowed, NASA | 38.9% | 16.9% | 38.4% |
| Pixels with the same answer | 97.4% | 98.3% | 97.3% |
| Average of the brightest places (NASA above 60%), simulator | 41% | 52% | 62% |
| Average of the brightest places, NASA | 68% | 67% | 68% |

**The brightest places do not match well.** They are narrow crests. With 10 m terrain, much of a 60 m
pixel on a crest is slope that loses the Sun for half the month, so its average is lower. Using one
point per pixel closes most of the gap, which supports this. A gap of 6 points remains unexplained.

NASA's 2016 map also has dark specks and a dark patch near the top that this simulator does not show.
The terrain it was made from is older than the terrain used here, which is a likely cause but was
not checked.

**One lunar day**

![Sunlight over one lunar day](../images/lunar-day.png)

## Assumptions and limits

- Terrain beyond 164 km is ignored.
- Within a grid, the direction to the Sun is treated as constant across the map.
- Shadows on the ground use 10 m data beyond the camera's surroundings, coarser than the ground drawn.
- Small craters cast shadows only near the camera, and those craters are synthesized.
- The rover's shadow has hard edges, and the rover does not shade itself.
- Earthshine ignores terrain shadows. Light bounced between slopes is left out, so shadows look
  blacker than they would on the Moon.
- The date is not part of a recording yet. It will be when power depends on sunlight.

## Interview questions

**1. Why not use the game engine's shadows?**
They cover a few kilometers with the detail falling off. Here a mountain 150 km away matters, and
the Sun sits so low that shadows stretch for kilometers.

**2. How does the sweep handle long shadows cheaply?**
Each point only looks at the line before it, because the shadow height already sums up everything
closer to the Sun. The cost depends on the number of points, not on shadow length.

**3. How do you know the Sun is in the right place?**
Two methods with different data agree within 0.04 degrees, about a twelfth of the Sun's width.

**4. What makes a place permanently shadowed?**
The Moon's axis is tilted only 1.5 degrees, so the Sun never climbs high enough to see over the rim
into deep craters. Those floors stay cold enough to keep ice.

**5. Where does your result disagree with NASA's, and why?**
On the narrow crests that get the most sun. Average sunlight there depends on the detail of the
terrain, so a map of 60 m pixels and a map of 10 m pixels give different answers.
