# Terrain import

## What it does

`tools/terrain` turns two NASA height maps into square tiles at four levels of detail.
`unity/Assets/Core` reads the tiles and places them on a round Moon.

| Level | Spacing | Area covered | Source |
| --- | --- | --- | --- |
| 0 | 5 m | 15.4 × 15.4 km | Rim map |
| 1 | 10 m | 15.4 × 15.4 km | Rim map, averaged |
| 2 | 20 m | 41 × 41 km | Rim map averaged inside, regional map outside |
| 3 | 40 m | 82 × 82 km | Both, averaged |

Each tile covers 256 × 256 cells, so it has 257 × 257 heights and shares its edges with its
neighbors. A one-sample border is stored around it so that shading matches across the edge. One
tile covers the same ground as four tiles of the next finer level.

## Method

**Projection.** Both maps use a south polar stereographic projection on a sphere of radius
R = 1737.4 km. For a point at angle c from the pole and longitude λ:

    ρ = 2R tan(c / 2),   x = ρ sin λ,   y = ρ cos λ

Heights are measured from the sphere. `LocalFrame` converts map positions to a flat frame that
touches the Moon at one point, so distant ground drops by about d² / 2R. That is 460 m at 40 km.

**Joining the maps.** Over the outer 640 m of level 0, heights change smoothly from the rim map
to the regional map with weight w = t²(3 − 2t). Averaged to 20 m, the two maps differ by a median
of 0.04 m with a standard deviation of 0.68 m. Single points near the border differ by up to 17 m,
which the gradual change spreads out.

**Storage.** Heights are 16-bit whole numbers with one offset and step per level. The step at
level 0 is 0.071 m.

**Download.** The regional file is 2.7 GB. The importer reads its index and fetches only the
pieces it needs, about 50 MB.

**Drawing.** `TerrainSelector` starts from the coarsest tiles and splits a tile into its four
children when the start point is closer to it than one tile width. The scene draws 139 tiles.
Level 0 uses every height, and the other levels use every second one. A strip hangs below each
tile's edge to hide gaps between levels. The choice of tiles is fixed for now, and following the
camera is part of milestone 2.

## Source

Barker et al. (2021) for the rim map and Barker et al. (2023) for the regional map. See
[CREDITS.md](../../CREDITS.md).

## Assumptions and limits

- **5 m is the grid, not the real detail.** 91% of the rim map's pixels hold no laser return and
  were interpolated by its authors. They give a median height error of 0.37 m and a median slope
  error of 1.9°.
- The Moon is treated as a sphere, as the source maps do.
- Map distances are treated as true distances when slopes are calculated. On the rim
  map the scale error is below 0.01%.

## Validation

`python -m pytest -s` prints these numbers. They were measured on December 24, 2026, away from the
blended border.

| Check | Result |
| --- | --- |
| Tile heights against the rim map | Largest error 0.035 m, which is half a storage step |
| Tile slopes against NASA's slope map | Median 0.10°, 99th percentile 0.34°, largest 0.53° |
| Projection against PROJ | Within 0.001 m at four points |

**What the slope check shows:** NASA's slope map was made from the same heights, so agreement
shows the import is correct. It is not independent evidence about the terrain. The remaining
difference comes from 16-bit storage. The original heights reproduce NASA's slopes to within
0.001° at the 99th percentile.

## Interview questions

**1. Why use a polar stereographic map instead of latitude and longitude?**
Longitude lines meet at the pole, so a latitude and longitude grid is badly stretched there. The
stereographic map keeps angles correct and has almost no scale error near the pole.

**2. How much of the 5 m terrain is real?**
About 9% of the pixels contain a laser return. The rest is interpolated between tracks, so
features between tracks can be missing.

**3. Your slopes match NASA's. Does that prove the terrain is right?**
No. Both come from the same heights. It proves the download, tiling, storage and reading steps
do not damage the data.

**4. Why do neighboring tiles store the same edge heights twice?**
So each tile can be drawn alone and still meet its neighbor exactly. Using one offset and step
for the whole level keeps the shared values identical.

**5. Why convert to a local frame before drawing?**
The map is flat but the Moon curves. Without the conversion, ground 40 km away would appear
460 m too high, which would give wrong horizons and shadows.
