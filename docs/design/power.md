# Solar power and battery

## What it does

The rover runs on a battery that solar panels refill. Power coming in depends on the date, the
shadows and which way the rover faces. Power going out depends on what it is doing. An empty battery
ends the drive for good.

## Model

**Sunlight at the panels.** The program walks from the panels toward the Sun over NASA's terrain, out to
the edge of the far map, and keeps the steepest rise it meets. That is the horizon. Comparing it with the
Sun's position gives the share s of the Sun's disk that is visible, from 0 to 1. The Moon's curve lowers
ground at distance d by d² / 2R.

**Panels.** There are three upright panels: left, right and back. Each gives

    P = 320 W · s · (r₀ / r)² · cos(angle between the panel and the Sun)

r is the distance to the Sun and r₀ its average. A panel facing away gives nothing. The Sun is always low
here, so upright panels work well. With a rear corner toward the Sun, two panels work at once.

**Battery.** Each tick, energy in minus energy out is added, between zero and full.

**Loads.**

| State | Load |
| --- | --- |
| Asleep | 108 W |
| Awake | 502 W |
| Driving | adds the power at the wheels, from the soil model, divided by 0.7 |
| Digging or dumping | adds 100 W |

**Sleep.** A parked rover can sleep. Each tick then covers 30 s instead of 0.02 s, so charging for hours
takes seconds.

## Where the numbers come from

[NASA's VIPER briefing (2025)](https://assets.science.nasa.gov/content/dam/science/psd/lunar-science/documents/2025-02-13_VIPER_Updated_Technical_Briefing_Presentation-Shared.pdf)
gives 320 W per array, 450 W facing a corner, a 5,420 Wh battery, 9 hours of work in shadow with
drilling, 50 hours or more asleep, and 50 to 150 W for the drill.

NASA gives no table of loads. These are worked out from its figures:

- Asleep: 5,420 Wh / 50 h = 108 W.
- Working: 5,420 Wh / 9 h = 602 W. Taking off 100 W for the drill leaves 502 W awake.

This assumes that those hours use the whole battery. If NASA keeps a reserve, the true loads are lower.

## Validation

| Check | Result |
| --- | --- |
| One panel facing the Sun | 320 W, as set |
| A rear corner facing the Sun | 452.5 W. NASA says about 450 W, and this number was not put in |
| Visible Sun against slow ray tracing on the exact sphere, at 12,000 random places and times | 100.0% agree within a tenth of the disk, 0.0001 mean difference |
| Full battery, asleep in the dark | Lasts 50 hours, as set |
| Energy in, minus energy out | Equals the change in the battery |

**The loads have not been checked against a real rover's measurements.**

## Assumptions and limits

- The motors and gears pass on 70% of the battery's power. This is a guess, not a published value.
- The awake load of 502 W is more than the panels can give. So the rover only gains charge asleep.
- This rover drives up to 1 m/s and VIPER 0.2 m/s. Crossing the same ground uses less energy here,
  because the computers and heaters run for less time.
- Sunlight is checked once a second while awake.
- Shadows come from terrain on a 10 m grid, so small bumps and craters nearby are missed. Along the
  autopilot's drive on 23 December 2026 the panels count as lit 97.4% of the time, and 93.3% with the finest
  ground included. That is worth about 10 Wh. On the two other dates tried, the gap was 1.4 points or less.
- The panels can be lit while the ground at the wheels is dark, because they sit 0.6 m up.
- The rover's own shadow, and soil it has piled up, do not shade the panels.
- The battery does not age, lose energy while charging, or lose capacity in the cold.
- Temperature is not modeled. Heaters are part of the fixed loads.
- Earthshine and light reflected from the ground give no power.

## Interview questions

**1. Why are the panels upright?**
At the pole the Sun circles near the horizon. A flat panel would catch almost none of it.

**2. Why 450 W at a corner and not 640 W?**
Each panel is turned 45° from the Sun, so each gives 71% of 320 W. Two of those make 452 W.

**3. Why not reuse the shadows drawn on screen?**
They are spread over many frames, so their timing depends on the computer. The battery must come out the
same in every replay.

**4. Which number would you check first?**
The awake load. It decides how far the rover gets, and it is worked out from battery life, not measured.

**5. Why does the rover sleep to charge?**
Awake it uses more than the panels can make. Asleep it uses 108 W, so up to about 340 W goes into the
battery.
