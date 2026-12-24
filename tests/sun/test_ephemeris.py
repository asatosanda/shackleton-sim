"""Check the sun directions against an independent method. Downloads 45 MB on first run."""
import datetime as dt
import math

import ephem
import numpy as np
import pytest

from tools.sun import ephemeris

pytestmark = pytest.mark.nasa


def meeus_subsolar(jde):
    """Latitude and longitude under the Sun, from Meeus, Astronomical Algorithms, chapter 53.

    Uses the Moon's position from PyEphem's lunar theory, not JPL's. It leaves out physical
    librations, which are a few hundredths of a degree.
    """
    t = (jde - 2451545) / 36525
    argument = math.radians((93.2720950 + 483202.0175233 * t - 0.0036539 * t * t) % 360)
    node = math.radians((125.0445479 - 1934.1362891 * t + 0.0020754 * t * t) % 360)
    tilt = math.radians(1.54242)
    anomaly = math.radians(357.5291092 + 35999.0502909 * t)
    center = ((1.914602 - 0.004817 * t) * math.sin(anomaly) + 0.019993 * math.sin(2 * anomaly)
              + 0.000289 * math.sin(3 * anomaly))
    sun = math.radians(280.46646 + 36000.76983 * t + center - 0.00569)

    date = ephem.Date(jde - 2415020)
    moon = ephem.Moon()
    moon.compute(date, epoch=date)
    ecliptic = ephem.Ecliptic(ephem.Equatorial(moon.g_ra, moon.g_dec, epoch=date), epoch=date)
    ratio = moon.earth_distance / (1.000001018 * (1 - 0.0167 * math.cos(anomaly)))
    lon = sun + math.pi + ratio * math.cos(ecliptic.lat) * math.sin(sun - ecliptic.lon)
    lat = ratio * ecliptic.lat

    w = lon - node
    a = math.atan2(math.sin(w) * math.cos(lat) * math.cos(tilt) - math.sin(lat) * math.sin(tilt),
                   math.cos(w) * math.cos(lat))
    b = math.asin(-math.sin(w) * math.cos(lat) * math.sin(tilt) - math.sin(lat) * math.cos(tilt))
    return b, a - argument


def test_matches_an_independent_calculation():
    ephemeris.load_kernels()
    errors = []
    for i in range(500):
        when = ephemeris.START + dt.timedelta(days=7.31 * i % 7300)
        time = ephemeris.et(when)
        x, y, z = ephemeris.directions(time)[0][0]
        lat, lon = meeus_subsolar(2451545 + time / 86400)
        errors.append([math.asin(z) - lat, math.remainder(math.atan2(y, x) - lon, 2 * math.pi)])
    largest = np.degrees(np.abs(errors)).max(axis=0)
    print(f"\nLargest difference: {largest[0]:.3f} deg latitude, {largest[1]:.3f} deg longitude")
    assert largest.max() < 0.05
