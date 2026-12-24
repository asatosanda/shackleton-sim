# Level of detail

## What it does

The view covers 328 km but shows ground under the rover every 31 cm. Drawing all of it that finely
would take about 2 trillion triangles, so the ground is split into patches that are finer near the
viewer.

## Method

**Patches.** Every patch is 64 × 64 cells. There are twelve levels, from 0.31 m to 640 m
spacing. Levels 0 to 5 use NASA tiles directly. Coarser levels skip samples. Finer ones follow a smooth
Catmull-Rom surface through the 5 m heights and add [small craters](small-craters.md).

**Choosing.** `PatchSelector` walks a quadtree. A patch splits into four when the viewer is within
1.6 patch widths, and only if all four children are ready. Until then the parent stays, so the
ground never has holes while data loads.

**Blending.** Each vertex also stores the height and normal that the next coarser level has at that
place. Between 75% and 100% of a level's range, the shader slides from one to the other. A patch
already matches its replacement when the switch happens, which hides the change. The idea comes
from Strugar (2009), "Continuous Distance-Dependent Level of Detail for Rendering Heightmaps".

**Skirts.** A strip hangs from each patch edge to cover small gaps between levels.

**Loading.** Patches are built for at most 4 ms per frame, coarse ones first.

## Assumptions and limits

- Distance is measured across the ground and up from it, so a tall wall opposite the viewer counts
  as if it were flat.
- The blend can still be moving at the edge of a coarser patch. Skirts cover the small gap.
- When patches load late, detail can appear suddenly.

## Validation

| Check | Result |
| --- | --- |
| Neighboring patches at every level | Edges meet within 2 mm, or 0.02% of the spacing if larger |
| A fully blended patch against its coarser parent | Within 2 cm, or 0.05% of the coarser spacing if larger |
| Finest patch against the ground the rover drives on | Within 1 mm |
| Coverage from four viewpoints | Every place drawn exactly once |

## Interview questions

**1. Why not use Unity's Terrain?**
It expects flat ground of one resolution. This needs twelve resolutions, NASA's tiles, and the Moon's
curve.

**2. What causes popping, and how is it avoided?**
Popping is a sudden change of shape when detail switches. Here each vertex moves to its coarser
position before the switch.

**3. How do you keep holes from appearing while data downloads?**
A patch is only replaced when all four children are ready.

**4. Does the rover drive on what is drawn?**
No. The simulation always uses the finest ground, wherever the camera is. Otherwise looking around
would change the physics.

**5. What would you improve first?**
Build patches on a background thread on desktop. Browsers do not allow that here.
