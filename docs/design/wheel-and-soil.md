# Wheels on soft soil

## What it does

A wheel on lunar soil sinks, slips, and has to push soil out of its way. This model turns the load on
a wheel and its slip into the sinkage, the pull and the motor torque. The rover's motion comes from
those forces, so it slows on climbs, slides on side slopes, and gets stuck on slopes that are too
steep.

## Model

**Slip** compares the rim's speed with the ground speed. At 0 the wheel rolls freely, at 1 it spins in
place.

**Pressure (Bekker).** Deeper soil pushes back harder. For sinkage z under a wheel of width b:

    p = (kc / b + kφ) · zⁿ

**Pressure around the wheel (Wong and Reece).** Pressure is highest partway along the contact arc, at
the angle (c₁ + c₂ · slip) · θ₁, where θ₁ is the angle at which the wheel meets the soil.

**Grip (Janosi and Hanamoto).** Soil needs to be sheared by a distance j before it grips fully:

    τ = (c + p · tan φ) · (1 − e^(−j / K))

**Slip digs.** The exponent n grows with slip: n = n₀ + n₁ · slip (Ding et al.). A spinning wheel digs
itself in.

**Adding up.** The program finds the θ₁ at which the upward force carries the load, then adds up the
pressure and grip around the arc. That gives pull, sideways force and torque.

**The rover.** The four wheels share the weight, and slopes shift it downhill. Each tick, the pull, the
sideways force, gravity and the blade's drag change the rover's speed. Forces change steeply with
speed, so the step takes that slope into account and stays stable.

## Values

| | Lunar soil | Simulant used for validation |
| --- | --- | --- |
| kc | 1,400 N/m² | 15,600 |
| kφ | 820,000 N/m³ | 2,407,400 |
| n₀, n₁ | 1, 1.16 | 0.81, 1.16 |
| Cohesion c | 170 Pa | 251 Pa |
| Friction angle φ | 35° | 31.9° |
| Shear distance K | 18 mm | 11 mm |
| c₁, c₂ | 0.5, −0.3 | 0.5, −0.3 |

| Rover | Value |
| --- | --- |
| Mass | 450 kg, plus the soil it carries |
| Wheels | 0.50 m across, 0.20 m wide, 1 cm lugs |
| Center of mass | 0.60 m up |
| Top speed | 1 m/s, five times VIPER's, so that driving is not tedious |
| Gravity | 1.62 m/s² |

## Sources

- Lunar soil: Mitchell et al. (1974), "Apollo soil mechanics experiment S-200", NASA CR-134306, as listed
  in [doi:10.3389/fspas.2026.1764826](https://www.frontiersin.org/journals/astronomy-and-space-sciences/articles/10.3389/fspas.2026.1764826/pdf).
  K is from Heiken et al., "Lunar Sourcebook", as cited in
  [arXiv:2606.21755](https://arxiv.org/abs/2606.21755).
- Simulant, n₁, c₁ and c₂: Ding et al. (2009), IROS,
  [paper 1](https://k-nagatani.org/pdf/2009-IROS-Ding1-online.pdf) and
  [paper 2](https://k-nagatani.org/pdf/2009-IROS-Ding2-online.pdf).
- Wheel tests: Ding et al. (2011), "Experimental study and analysis on driving wheels' performance for
  planetary exploration rovers moving in deformable soil", J. Terramechanics 48, 27–45.
- Sideways grip follows the idea in Yoshida and Ishigami (2004), IROS.
- Rover mass, wheel size and slope target:
  [NASA's VIPER mobility slides](https://ntrs.nasa.gov/api/citations/20240013903/downloads/LSIC_2024-Tech%20Infusion_Panel-VIPER_Mob-HW.pdf).

## Validation

**Against wheel tests on Earth.** A wheel of 157 mm radius with an 80 N load. No value was tuned to
these numbers.

With 1 cm lugs, like the rover's:

| Slip | Pull, model (test) | Torque, model (test) | Sinkage, model (test) |
| --- | --- | --- | --- |
| 0 | −7.9 (−6.5) N | 0.2 (0) N m | 4.0 (4.5) mm |
| 0.1 | 0.5 (14) | 1.9 (3.5) | 6.4 (5) |
| 0.2 | 9.6 (20) | 3.7 (5.0) | 9.5 (7.5) |
| 0.3 | 17.0 (22) | 5.2 (5.8) | 13.1 (10.5) |
| 0.4 | 22.0 (23) | 6.3 (6.3) | 17.4 (14) |
| 0.6 | 25.8 (24.5) | 7.4 (7.2) | 27.5 (27) |

| Median error | Pull | Torque | Sinkage |
| --- | --- | --- | --- |
| With lugs | 22% | 10% | 25% |
| Smooth wheel | 39% | 19% | 29% |

**The model is weak at low slip**, where it gives far too little pull. The real rover would likely slip
less on gentle ground than this one does. The smooth wheel fits worse at high slip.

The test values were read off the paper's figures by
[RoverDevKit](https://huggingface.co/datasets/PINNeAPPle-Labs/single-wheel-tests), so they are
approximate. The simulant's values were measured by the same research group, partly with similar wheels, so
this is not a fully independent test.

**Slopes.** At 0.3 m/s rim speed on lunar soil:

| Slope | Slip | Sinkage | Power at the wheels |
| --- | --- | --- | --- |
| 0° | 6% | 2.8 cm | 53 W |
| 10° | 19% | 3.8 cm | 97 W |
| 15° | 35% | 5.1 cm | 120 W |
| 16° | 42% | 5.7 cm | 126 W |
| 17° | Slides back | | |

NASA requires VIPER, with similar mass and wheels, to climb 15°. That is a plausibility check, not a
validation.

## Assumptions and limits

- **Low gravity.** Bekker's constants depend on gravity, because soil that weighs less resists less.
  Wong (2012, J. Terramechanics 49, 49–61) predicts several times more sinkage at one sixth of Earth's
  gravity for the same load. Flight tests by Kobayashi et al. (2010) support that above about half of
  Earth's gravity, but are too noisy at the Moon's to confirm it. This model adds no gravity correction, so
  real sinkage on the Moon may be larger. The wheel tests above check the method on Earth, not on the Moon. The lunar values come from Apollo, but how
  much of their gravity effect they include was not checked.
- n₁, c₁ and c₂ come from the simulant. No lunar values were found.
- Every wheel steers along its own path, so all four share one slip value.
- Suspension keeps all wheels on the ground. The rover cannot tip over.
- Motors always have enough torque.
- Rear wheels do not benefit from the front wheels' tracks.
- A stopped rover holds on slopes up to 31°, just under the soil's friction angle.

## Interview questions

**1. Why not the game engine's wheel collider?**
It is made for tires on roads. It has no sinkage, no soil, and no published lunar values to put in.

**2. Why does a spinning wheel sink?**
It carries soil out from under itself. Here the pressure exponent grows with slip, which lets the wheel
sink further before the soil holds it.

**3. What limits how steep a slope the rover climbs?**
Pull rises with slip, but so do sinkage and drag. Pull peaks at about 30% of the load, which is a slope
of about 16 degrees.

**4. How good is the model?**
Typical errors are 10 to 25% for a wheel like the rover's, but at 10% slip it misses most of the pull.
It suits comparing routes more than predicting exact numbers.

**5. Why solve for speed in a special way?**
At low speed a tiny change in speed changes the force a lot. A plain step would overshoot and shake.
Using the slope of the force keeps it steady at 50 ticks a second.
