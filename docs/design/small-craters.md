# Small craters

## What it does

NASA's map cannot show craters a few meters wide, but a rover feels them. `Craters` adds craters
2 to 16 m in diameter. **They are synthesized, not observed.** The same place always has the same
craters, on every machine.

## Model

**How many.** On old lunar ground, new craters erase old ones at the same rate, so the number of
small craters settles. The count per square meter with radius above r is

    n(>r) = 0.0084 / r²

This is fit 1 in Minton et al. (2019) to Apollo 15 craters.

**How deep.** Craters soften with age. Minton et al. (equation 8) relate depth d and diameter D to
age K / r²:

    d/D = 0.07² / (K/r² + 0.15)²

Ages are drawn evenly between a fresh crater, d/D = 0.14, and one too faint to count,
d/D = 0.05. Stopar et al. (2017) measured 0.11 to 0.17 for fresh craters under 400 m, so 0.14 is
the middle of their range.

**Shape.** The bowl is a parabola from the floor to the rim. A fresh rim stands 0.04 r high, and
ejecta outside it thins with the cube of distance (McGetchin et al., 1973, as used by Minton et
al.). The ejecta is shifted to reach zero at 2r. Rims lower in proportion to depth as craters age.

**Placement.** The map is divided into cells. Each cell's coordinates seed a SplitMix64 random
generator, which gives the number of craters (Poisson), then each one's position, size and age.

**Drawing.** A grid cannot show craters narrower than a few samples, so each level of detail fades
out craters with a radius below about three times its spacing.

## Sources

- Minton et al. (2019), "The equilibrium size-frequency distribution of small craters reveals the
  effects of distal ejecta on lunar landscape morphology", Icarus.
  [arXiv:1902.07746](https://arxiv.org/abs/1902.07746)
- Stopar et al. (2017), "Relative depths of simple craters and the nature of the lunar regolith",
  Icarus 298, 34–48.

## Assumptions and limits

- **The law is extrapolated.** It was fitted to craters of 10 to 50 m radius at the Apollo 15 mare
  site. Here it is used for 1 to 8 m radius on a polar highland rim. No published count at this
  site and size was used.
- An even spread of ages is this project's assumption.
- Craters are placed independently, and overlapping ones add their depths.
- Craters appear only inside the 15.4 km square with 5 m data.
- Some craters near 16 m may already show faintly in NASA's data, and would be counted twice.
- Rocks are not included. They are on the "if time allows" list.

## Validation

| Check | Result |
| --- | --- |
| Crater counts above 1, 1.5, 3 and 5 m radius over 2.25 km² | Within 4 standard deviations of the law |
| Every depth-to-diameter ratio | Between 0.05 and 0.14 |

These show the code follows the published model. **They do not show that this ground looks like
the real rim**, so treat the craters as unvalidated against the site.

## Interview questions

**1. Why not just use random noise?**
Noise has no physical scale. A crater law sets how many holes of each size a rover meets, and it
can be compared with counts from images.

**2. Why does the count fall as 1 / r²?**
In equilibrium every size covers the same share of the ground. Crater area grows as r², so the
count must fall as 1 / r².

**3. How is the ground the same on every machine?**
Each cell seeds its own integer random generator from its coordinates, so the order of loading does
not matter. The rest is arithmetic and square roots, which the floating-point standard defines
exactly.

**4. What is the weakest part of this model?**
Using a law fitted to larger craters at a mare site. Counts from high-resolution polar images would
be the way to check it.

**5. Why fade out small craters with distance?**
A coarse grid would catch a crater at one or two points, which looks like flickering spikes.
