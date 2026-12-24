"""Directions to the Sun and Earth from the Moon, from JPL's DE440 ephemeris.

    python -m tools.sun.ephemeris

Writes a table the simulator interpolates. See docs/design/sun-and-shadows.md.
"""
import argparse
import datetime as dt
import struct
from pathlib import Path

import numpy as np
import spiceypy as spice

from tools.terrain.build import DATA, OUTPUT
from tools.terrain.fetch import fetch_whole

NAIF = "https://naif.jpl.nasa.gov/pub/naif/generic_kernels/"
KERNELS = {
    "lsk/naif0012.tls": "678e32bdb5a744117a467cd9601cd6b373f0e9bc9bbde1371d5eee39600a039b",
    "spk/planets/de440s.bsp": "c1c7feeab882263fc493a9d5a5b2ddd71b54826cdf65d8d17a76126b260a49f2",
    "pck/moon_pa_de440_200625.bpc": "60cd55aa401ea2ea97360636f567554bfe4e37bb829f901b4460a455dfaf783f",
    "fk/satellites/moon_de440_250416.tf": "a47c71e9c9f33796bdafb2c9d69a7ee447b6016ecad80f71cd6f3e479f9cf768",
}
# DE440 positions in the frame of the DE421 maps, which NASA's terrain files use.
FRAME = "MOON_ME_DE440_ME421"
SUN_RADIUS_KM = 695700.0
START, END, STEP_HOURS = dt.datetime(2026, 1, 1), dt.datetime(2046, 1, 1), 6
TABLE = OUTPUT.parent / "sun.bytes"


def load_kernels():
    for name, digest in KERNELS.items():
        spice.furnsh(str(fetch_whole(NAIF + name, DATA / "kernels" / Path(name).name, digest)))


def et(when):
    """Seconds of ephemeris time for a UTC datetime."""
    return spice.str2et(when.strftime("%Y-%m-%dT%H:%M:%S.%f"))


def directions(times, body="SUN"):
    """Unit vectors in the Moon-fixed frame, and distances in km. Light time is included."""
    positions = spice.spkpos(body, np.atleast_1d(times), FRAME, "LT+S", "MOON")[0]
    distance = np.linalg.norm(positions, axis=1)
    return positions / distance[:, None], distance


def write_table(path=TABLE):
    count = int((END - START) / dt.timedelta(hours=STEP_HOURS)) + 1
    times = np.array([et(START + dt.timedelta(hours=STEP_HOURS * i)) for i in range(count)])
    sun, sun_distance = directions(times)
    earth, _ = directions(times, "EARTH")
    rows = np.column_stack([sun, earth, np.arcsin(SUN_RADIUS_KM / sun_distance)]).astype("<f4")
    start = int(START.replace(tzinfo=dt.timezone.utc).timestamp())
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(b"SUNTABL1" + struct.pack("<qii", start, STEP_HOURS * 3600, count) + rows.tobytes())
    return count


if __name__ == "__main__":
    argparse.ArgumentParser(description=__doc__.splitlines()[0]).parse_args()
    load_kernels()
    print(f"Wrote {write_table()} sun positions from {START:%Y-%m-%d} to {END:%Y-%m-%d}.")
