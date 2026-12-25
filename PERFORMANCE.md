# Performance

## Goals for the web player

| | Goal | Status |
| --- | --- | --- |
| Frame rate on a laptop | 60 fps, which is 16.7 ms per frame | 120 fps on a Mac with an Apple M3, at 1x and 8x speed |
| Simulation | Under 2 ms per frame at 60 fps and 8x speed | 0.40 ms at 120 fps on that Mac, so about 0.8 ms at 60 fps |
| Download before the first view | Under 30 MB | 24.2 MB |

120 fps is probably the limit of that Mac's screen, so the real headroom is not known. No other computer
with a graphics card has been tested. Phones are not supported.

## On a Mac

Apple M3, 1920 × 1200 pixels, from the published page on 25 December 2026, using the speed check below.
The player was ready 8.4 s after it started.

| | Frame rate | Middle frame | Slowest 1% | Worst frame | Simulation per frame |
| --- | --- | --- | --- | --- | --- |
| Standing still | 120 fps | 8 ms | 10 ms | 13 ms | 0.05 ms |
| Driving, 1x | 120 fps | 8 ms | 9 ms | 10 ms | 0.06 ms |
| Driving, 8x | 120 fps | 8 ms | 10 ms | 18 ms | 0.40 ms |

Each row covers 15 seconds. One frame at 8x speed took longer than the 16.7 ms goal.

## On a cloud machine

Measured on 25 December 2026 on a cloud machine with 4 processor cores and no graphics card.

| | Result |
| --- | --- |
| One simulation tick (0.02 s), plain .NET | 0.17 ms |
| One simulation tick, Chrome | 0.20 ms |
| A whole 50-minute mission, Chrome, without drawing | About 30 s |
| Working out all long-range shadows for one Sun position, .NET | 189 ms, spread over many frames |
| First view, from a local server | 24.2 MB in 151 files, ready in 5.5 to 7 s |
| Whole published site | 62 MB. Terrain loads as you get near it |

The tick times average the autopilot's whole mission, including digging. Without a graphics card, drawing
takes about 0.3 s per frame on that machine, so its frame rate says nothing about a normal computer.

## Measure your computer

Open the [player with `?check=speed`](https://asatosanda.github.io/shackleton-sim/?check=speed) and keep the tab
in front for a minute. It measures frame times standing still, driving at normal speed and driving at eight
times speed. The result appears on screen and downloads as a text file.

## What keeps it fast

- **Terrain:** tiles get coarser with distance, so the number of triangles stays about the same everywhere.
- **Shadows:** the work is cut into slices of about 5 ms per frame. The Sun moves slowly enough to hide this.
- **Simulation:** it stops for the frame after about 12 ms. On a slow computer the clock runs slower instead of
  the picture freezing. Results do not change.
- **Digging:** only changed ground is stored and sent to the graphics card, at most 20 times a second.
- **Nothing runs on several threads**, because Unity's web player has none for C#.
