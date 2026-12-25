# Soil reflectance

## What it does

Decides how bright the ground looks for a given Sun and viewer. Lunar soil is not matte. It is rough
and full of holes, so it looks brightest with the Sun behind you, when every grain hides its own
shadow. The same effect makes the full Moon look flat rather than round.

![Brightness against phase angle](../images/soil-curve.png)

## Model

Hapke's reflectance model, with μ₀ and μ the cosines of the angles from straight up to the Sun and to
the viewer, and g the phase angle between them:

    I/F = (w / 4) · μ₀ₑ / (μ₀ₑ + μₑ) · [ p(g) (1 + B(g)) + H(μ₀ₑ) H(μₑ) − 1 ] · S

| Part | Meaning |
| --- | --- |
| w | Share of light a grain scatters rather than absorbs |
| p(g) | How one grain spreads light: two Henyey-Greenstein lobes, backward and forward |
| B(g) = B₀ / (1 + tan(g/2) / h) | Opposition effect: shadows between grains vanish near g = 0 |
| H | Light scattered more than once, from Hapke's 2002 approximation |
| μ₀ₑ, μₑ, S | Correction for slopes too small to draw, from Hapke (1984) |

I/F is brightness relative to a white matte surface facing the Sun.

**Values**

| w | b | c | B₀ | h | Mean slope |
| --- | --- | --- | --- | --- | --- |
| 0.3257 | 0.23955 | 0.30452 | 1.80238 | 0.07145 | 23.4° |

`Soil.cginc` runs on the graphics card. `Hapke.cs` is the same model in C#, used to check it.

**Camera.** Exposure is a plain multiplier, set in stops: each stop doubles the brightness. Anything
above white clips. There is no air on the Moon, so there is no haze or sky light.

## Sources

- Hapke (1984), "Bidirectional reflectance spectroscopy 3", Icarus 59, 41–59, and Hapke (2002),
  "Bidirectional reflectance spectroscopy 5", Icarus 157, 523–534.
- Sato et al. (2014), "Resolved Hapke parameter maps of the Moon", JGR Planets 119, 1775–1805,
  [doi:10.1002/2013JE004580](https://doi.org/10.1002/2013JE004580). The original measurements.
- [arXiv:2410.04371](https://arxiv.org/abs/2410.04371), Table 1. A lunar simulator paper that averages
  them for human vision. The values here come from this table.

**One value was corrected.** The table prints w = 0.03257. That gives a brightness of 0.018 with the
Sun overhead, darker than coal, while the Moon's average is about 0.12. With 0.3257 the model gives
0.19, in the range of bright lunar highlands. So this project reads it as a misplaced decimal point.

**The original data confirms it.** These are medians from the parameter maps that Sato et al.
[archived with NASA](https://pds.lroc.im-ldi.com/data/LRO-L-LROC-5-RDR-V1.0/LROLRC_2001/DATA/SDP/WAC_HAPKEPARAMMAP/WAC_HAPKEPARAMMAP_README.TXT),
in green light (566 nm):

| | w | b | c | B₀ | h | Mean slope |
| --- | --- | --- | --- | --- | --- | --- |
| 30°S to 30°N | 0.329 | 0.239 | 0.306 | 1.755 | 0.072 | 23.7° |
| 60°S to 70°S | 0.361 | 0.203 | 0.696 | 1.602 | 0.033 | 23.7° |
| Used here | 0.326 | 0.240 | 0.305 | 1.802 | 0.071 | 23.4° |

The second row is the closest measured ground to the pole. Its soil is brighter and its opposition
effect is narrower. The simulator does not use it yet.

## Validation

| Check | Result |
| --- | --- |
| Shader against the C# model, 48,600 angle pairs in Chrome | Largest difference 0.00008 in I/F, where values run up to about 0.2 |
| Swapping Sun and viewer follows Helmholtz reciprocity | Exact to 9 decimals |
| Disk of the full Moon | Nearly flat, as seen from Earth |

These show that the shader follows the published model. **They do not show that this ground matches the
real rim.** The values were measured within 30° of the equator, and the maps stop at 70° south.

## Assumptions and limits

- The soil has the same color and brightness everywhere.
- Coherent backscatter, a second and narrower opposition effect, is left out, as in the source table.
- Soil porosity is not treated separately (Hapke's K = 1), as in Sato et al..
- The helper light (F key) is not physical. It is off at the start.

## Interview questions

**1. Why not Lambert shading?**
A matte ball fades toward its edge. The full Moon does not, so matte shading gets the most familiar
fact about lunar soil wrong.

**2. What is the opposition effect?**
With the Sun right behind you, each grain covers its own shadow, so no shadows are visible and the
ground brightens sharply. Apollo photos show it as a glow around the astronaut's shadow.

**3. How did you check the shader?**
It draws every pair of angles into an image of raw numbers, which the program compares with the C#
version of the model.

**4. Why did you change a published value?**
The printed one makes the Moon several times too dark. Shifting the decimal point gives a brightness
that fits observations, and the original measurements archived with NASA agree with the shifted value.

**5. Why does exposure matter here?**
With the Sun one degree up, level ground gets under 2% of overhead sunlight, while slopes facing the
Sun get nearly all of it. No single exposure shows both well.
