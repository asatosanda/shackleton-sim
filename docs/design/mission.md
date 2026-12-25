# The mission

## What it does

One mission with a pass or fail result. Fetch soil from a small crater that the Sun does not reach, about
1 km from the base, and bring it back. The date decides how much sunlight there is on the way.

## Rules

| Rule | Value |
| --- | --- |
| Base | The start point on the rim, lit 77% of the time |
| Dig site | A crater floor at map x −2,542.5 m, y −5,087.5 m, 1,015 m from the base |
| Goal | Deliver 50 L of soil from the site to within 10 m of the base |
| Battery at the start | 10% (542 Wh) |
| Time limit | 24 hours |
| Fails when | The battery is empty or time runs out |

Only soil dug within 12 m of the site's center counts. Soil in the bucket is mixed, so dumping part of it
drops the same share of site soil.

**Choosing the site.** The site had no sunlight in any of 2,500 moments spread over 18.6 years in this
simulator's own shadow calculation. It was picked because the rover can reach it on slopes under 13°.
The dark patch is only about 600 m², too small for NASA's 60 m map to show, and 5 m terrain data can miss
or invent features this small.

**The battery level was chosen** so that a direct trip is only just possible with sunlight. It is a design
choice, not taken from a real mission.

## Telemetry

Every mission is logged as CSV: a row each 10 seconds awake and each 10 minutes asleep. It has the time,
position, slope, slip, sunlight, power, battery, soil and result. Press C to save it.

## Playing it without graphics

`tools/mission` plans a route with A* on a 2 m grid, avoiding slopes over 13°, and follows it with a
simple autopilot. The route is 1,150 m each way.

```
dotnet run -c Release --project tools/mission -- run 2026-12-23 542 build/mission
dotnet run -c Release --project tools/mission -- sweep 2026-12-23 365 72 build/sweep.csv
python -m tools.mission.plot build/sweep.csv LIT/telemetry.csv DARK/telemetry.csv
```

## Results

![Battery during the same drive on two dates](../images/mission-battery.png)

The drive is identical on both dates. Only the sunlight differs. On January 6 the way back is in shadow,
and the battery runs out about 240 m short of the base.

![Mission result by start date](../images/mission-sweep.png)

The autopilot tried every third day for a year, 122 dates, with two rules.

| Rule | Delivered | Battery empty | Too late |
| --- | --- | --- | --- |
| Leave at once with 10% battery | 91 | 31 | 0 |
| Sleep until 30%, then leave | 85 | 26 | 11 |

- Failures return about once a month, as the Sun moves around the horizon and high ground blocks it.
- **Charging first is safer on the drive but not overall.** All 37 of its failures never left the base, because
  the base was too dark to charge in time. Every mission that set off arrived, with 983 Wh or more left.
- Leaving at once passed with 6 to 186 Wh left. Two of those had under 15 Wh, so the small shadows that the
  battery model misses (about 10 Wh on one drive) could change them.

## Validation

| Check | Result |
| --- | --- |
| Whole autopilot mission played without graphics, then replayed in Chrome | All 150,561 ticks identical |
| The CSV files from both | Same text, byte for byte |
| Site through a full year, every 7 hours | Always dark |
| Soil from anywhere else | Does not count |

**The mission itself is made up.** It tests whether the parts work together. It does not predict what a
real rover could do.

## Assumptions and limits

- The autopilot does not plan around shadows or turn its panels to the Sun. A careful player can do better.
- An empty battery ends the mission even if the Sun would return.
- Nothing stands at the base, and the rover cannot crash into anything.

## Interview questions

**1. What decides whether the mission passes?**
Sunlight on the way back. The drive costs about the same energy on every date.

**2. How do you know the browser and the headless run agree?**
Both play the same inputs, and a fingerprint of the full state is compared every 250 ticks. The CSV files
are also compared.

**3. Why a simple autopilot?**
A fixed rule makes runs comparable. If the rule changed with the date, the sweep would mix the effect of
sunlight with the effect of the driver.

**4. How does the route planner work?**
A* explores the cheapest squares first. A steeper square costs more, and one over 13° is closed.

**5. What would you improve first?**
Planning with the shadows of the coming hours, so the rover waits or takes a sunnier way.
