# Simulation core and replay

## What it does

The simulation is plain C# with no Unity code. It advances in fixed ticks of 0.02 s. A session can
be recorded and replayed with identical results, in the browser or without graphics.

## Method

**Fixed ticks.** The view runs at any frame rate and asks for as many ticks as time has passed. If
ground is still downloading, the clock waits. Results depend only on the start and the inputs.

**Inputs.** Throttle and steering are whole percentages, so storing them loses nothing.

**Exact arithmetic.** Sine, cosine and powers may round differently between platforms. Addition,
multiplication, division and square root may not, under the IEEE 754 standard. The simulation uses
only those. `ExactMath` builds sine, cosine, exponential and powers from them. Turning uses the rational form of a rotation, with t the tangent of half the angle:

    cos = (1 − t²) / (1 + t²),   sin = 2t / (1 + t²)

**Recordings.** A text file holds fingerprints of the terrain and the sun table, the start, the date, the
battery, the mission, any soil already moved, every input, and a fingerprint of the full state every 250 ticks. A replay that differs by one bit is caught.

## Replay without graphics

```
dotnet run --project tools/replay -- shackleton-recording.txt telemetry.csv
```

The second file is optional. It gets the same log that C saves in the browser.

To test the other way round, open the page with `?check=mission`. It replays a mission that was played
without graphics and writes the result to the browser's console.

## Assumptions and limits

- The half-angle is used in place of its tangent, which turns the rover very slightly less than
  asked. At full speed and steer the error is under 10⁻⁶ rad per tick.
- Changing the terrain, the craters or the simulation code makes old recordings differ.
- A compiler that fuses a multiply and an add into one rounding could still break exactness on some
  hardware. Only the platforms listed below have been compared.

## Validation

| Check | Result |
| --- | --- |
| 15,000 ticks recorded, saved, loaded and replayed in .NET | Identical at every fingerprint |
| Start moved by 10⁻¹² m | Detected |
| Turning circle against the exact answer | Agrees to 10⁻⁶ rad |
| 1,770 ticks of driving, digging and sleeping recorded in Chrome (WebAssembly), replayed in .NET on Linux | Identical at every fingerprint |
| 150,561 ticks of a whole mission played in .NET on Linux, replayed in Chrome | Identical at every fingerprint |

The Chrome recording is kept as a test, so any change that breaks it is noticed. Mac and Windows
desktop builds have not been compared yet.

## Interview questions

**1. Why a fixed time step?**
With a variable step, results depend on frame rate, so no two runs match and tests mean little.

**2. Why avoid `Math.Sin`?**
The standard does not say how it must round. Two libraries can differ in the last bit, and small
differences grow.

**3. How do you know a replay is identical and not just close?**
The fingerprint covers every bit of the state. A shift of 10⁻¹² m changes it.

**4. What happens if a tile downloads slowly?**
The simulation stops ticking until it arrives. Wall-clock time passes, simulated time does not.

**5. What is a headless run good for?**
Tests and parameter sweeps, which run far faster than real time and need no screen.
