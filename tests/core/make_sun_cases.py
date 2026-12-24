"""Write sun-cases.csv: exact ephemeris values at odd times. Run: python tests/core/make_sun_cases.py"""
import datetime as dt
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from tools.sun import ephemeris

ephemeris.load_kernels()
lines = []
for i in range(300):
    when = ephemeris.START + dt.timedelta(minutes=35023 * i + 97)
    sun, distance = ephemeris.directions(ephemeris.et(when))
    earth, _ = ephemeris.directions(ephemeris.et(when), "EARTH")
    radius = ephemeris.np.arcsin(ephemeris.SUN_RADIUS_KM / distance)
    lines.append(",".join([when.strftime("%Y-%m-%dT%H:%M:%SZ")]
                          + [repr(float(v)) for v in (*sun[0], *earth[0], radius[0])]))
Path(__file__).with_name("sun-cases.csv").write_text("\n".join(lines) + "\n")
