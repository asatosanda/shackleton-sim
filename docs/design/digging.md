# Digging and moving soil

## What it does

The rover has a blade with a bucket between its front wheels. It cuts soil, carries it, and dumps it.
Loose soil slides until it is stable. **No soil is ever lost or created**, down to the last height step.

## Model

**The soil layer.** Changes are stored on a 5 cm grid on top of NASA's terrain, only where something has
changed. Heights are whole numbers of 1/65,536 m, about 15 micrometers. Moving soil takes a whole number
from one place and adds the same number to another, so rounding cannot leak soil.

**Cutting.** Soil above the blade's edge goes into the bucket, which holds 100 liters. The deepest cut is
8 cm below the wheels.

**Force on the blade (McKyes).** The blade pushes up a wedge of soil:

    F = w · (ρ g d² Nγ + c d Nc + cₐ d Nₐ) · sin(rake + δ)

d is the depth, w the width, and the N factors follow from the angles. The wedge angle is the one that
needs least force. This force slows the rover, so digging uphill can stall it.

**Sliding.** Where loose soil is steeper than 35°, half the excess moves to the neighbor with the steepest
drop. This repeats until nothing is too steep, with up to 3,000 slides per tick. Ground that is
naturally steeper stays as it is.

**Tracks.** Wheels press the soil down by their sinkage. This is stored apart from moved soil, because
pressing packs soil tighter rather than moving it.

**Load.** Soil in the bucket weighs 1,680 kg per cubic meter. A full bucket adds 168 kg.

## Sources

- McKyes (1985), "Soil Cutting and Tillage", as given for the Moon by Wilkinson and DeGennaro (2007),
  "Digging and pushing lunar regolith", J. Terramechanics 44, 133–152. Density, cohesion (170 Pa),
  adhesion (1,930 Pa), friction (35°) and tool friction (10°) are from their table 1.

## Validation

| Check | Result |
| --- | --- |
| 15,000 random moves on random slopes, then settling | Total exactly unchanged |
| Dig, drive and dump, checked every tick | Ground plus bucket exactly zero |
| A 0.1 m³ pile on level ground | Settles to slopes of 35° or less, with the height expected of a cone |
| Blade force, 1 m wide and 15 cm deep, on the Moon | Within 3% of the 246 N in Wilkinson and DeGennaro |

**The blade force has not been compared with a measurement.** The same paper shows that published models
disagree by a factor of two or more, and says tests on the Moon are needed.

## Assumptions and limits

- Dug soil keeps its density. Real soil loosens and takes up more space.
- The angle where soil slides is set equal to its friction angle. Undisturbed lunar soil can stand much
  steeper, as the trenches dug on Apollo did.
- The adhesion value is high and drives most of the force in shallow cuts.
- Soil pushed ahead of the blade and sideways out of tracks is not modeled.
- Tracks and piles are drawn within 25 m of the rover.

## Interview questions

**1. How do you guarantee that soil is conserved?**
Heights are whole numbers, and every move subtracts and adds the same one. The tests check the total
after thousands of random moves.

**2. Why a separate layer instead of editing the terrain?**
NASA's data stays untouched, and only changed ground uses memory. A recording can also store just the
changes.

**3. Why does digging make the wheels slip?**
The blade's drag has to be matched by extra pull, and wheels only pull harder by slipping more.

**4. Why is digging harder on the Moon in some ways?**
The rover weighs one sixth as much, so its wheels grip less. Sticky forces such as cohesion do not
shrink with gravity.

**5. How does the pile find its shape?**
Each point looks at its eight neighbors and sends soil down the steepest drop. Repeating that gives a
cone at the angle of repose.
