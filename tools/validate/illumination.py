"""Compare the simulator's sunlight with NASA's illumination maps.

    dotnet run -c Release --project tools/illumination -- average data/illumination/average
    python -m tools.validate.illumination
"""
import sys
from pathlib import Path

import numpy as np
import rasterio
from rasterio.windows import from_bounds

from tools.terrain.build import DATA
from tools.terrain.fetch import fetch_whole

NASA = "https://pgda.gsfc.nasa.gov/data/MoonIllumination/"
MAPS = {
    "AVGVISIB_85S_060M_201608.TIF": "ccf67d4f39e0a970c111196da7d6551ffcf50d075470b93067fb3904c0b05806",
    "LPSR_85S_060M_201608.TIF": "e9544c081dd4e36f079e92bc3a376d0913857a61a4a53c209175c081762de43c",
}


def nasa_map(name, bounds):
    path = fetch_whole(NASA + name, DATA / name, MAPS[name])
    with rasterio.open(path) as source:
        window = from_bounds(*bounds, source.transform).round_offsets().round_lengths()
        values = source.read(1, window=window) * source.scales[0] + source.offsets[0]
        t = source.window_transform(window)
    xs = t.c + (np.arange(values.shape[1]) + 0.5) * t.a
    ys = t.f + (np.arange(values.shape[0]) + 0.5) * t.e
    return values, xs, ys


def load(folder, spacing):
    path = next(Path(folder).glob(f"{spacing}m_*.f32"))
    _, side, west, south = path.stem.split("_")
    side = int(side)
    return np.fromfile(path, "<f4").reshape(side, side), float(west), float(south), spacing


def resample(grid, xs, ys, width=60):
    """Mean of the grid inside each NASA pixel."""
    values, west, south, spacing = grid
    k = max(1, round(width / spacing))
    offsets = ((np.arange(k) + 0.5) / k - 0.5) * width
    total = 0
    for dy in offsets:
        for dx in offsets:
            c = np.rint((xs + dx - west) / spacing).astype(int)
            r = np.rint((ys + dy - south) / spacing).astype(int)
            total = total + values[np.ix_(r, c)]
    return total / k ** 2


def compare(folder, spacing, margin=100):
    grid = load(folder, spacing)
    values, west, south, _ = grid
    size = (values.shape[0] - 1) * spacing
    if spacing == 60:
        margin = -30   # These points are NASA's pixel centers.
    bounds = (west + margin, south + margin, west + size - margin, south + size - margin)
    nasa, xs, ys = nasa_map("AVGVISIB_85S_060M_201608.TIF", bounds)
    dark, _, _ = nasa_map("LPSR_85S_060M_201608.TIF", bounds)
    ours = resample(grid, xs, ys)
    return {"nasa": nasa, "ours": ours, "nasa_dark": dark, "xs": xs, "ys": ys}


def summary(c):
    bright = c["nasa"] > 0.6
    difference = c["ours"] - c["nasa"]
    ours_dark, nasa_dark = c["ours"] < DARK, c["nasa_dark"] > 0.5
    return {
        "mean difference": difference.mean(),
        "typical difference": np.median(np.abs(difference)),
        "95th percentile": np.percentile(np.abs(difference), 95),
        "correlation": np.corrcoef(c["ours"].ravel(), c["nasa"].ravel())[0, 1],
        "brightest places, ours": c["ours"][bright].mean(),
        "brightest places, NASA": c["nasa"][bright].mean(),
        "permanent shadow, ours": ours_dark.mean(),
        "permanent shadow, NASA": nasa_dark.mean(),
        "same dark or lit": (ours_dark == nasa_dark).mean(),
    }


# The average of a place that is never lit. Above zero only to allow for pixels at the edge.
DARK = 0.0005


if __name__ == "__main__":
    good = True
    for spacing in (10, 40, 60):
        print(f"{spacing} m grid")
        result = summary(compare(DATA / "illumination/average", spacing))
        for name, value in result.items():
            print(f"  {name}: {value:.4f}")
        good &= abs(result["mean difference"]) < 0.02 and result["correlation"] > 0.93
        good &= result["same dark or lit"] > 0.96
    sys.exit(0 if good else 1)
