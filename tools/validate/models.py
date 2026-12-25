"""Draw each model beside its reference, for VALIDATION.md.

    dotnet run -c Release --project tools/curves -- data/curves
    python -m tools.validate.models
"""
import csv
import json

import numpy as np

from tools.terrain import build
from tools.validate.figures import IMAGES, MUTED, plt

MODEL, TEST = "#257de0", "#f47230"
CURVES = build.DATA / "curves"
WHEEL_TESTS = build.ROOT / "tests/core/wheel-tests.csv"


def columns(path):
    with open(path, newline="") as file:
        rows = list(csv.DictReader(file))
    return {name: np.array([float(r[name]) for r in rows]) for name in rows[0]}


def clean(axis):
    axis.spines[["top", "right"]].set_visible(False)


def wheel():
    model = columns(CURVES / "wheel.csv")
    test = np.loadtxt(WHEEL_TESTS, delimiter=",", comments="#")
    quantities = (("Pull (N)", "pull_n", 2, 1), ("Motor torque (N m)", "torque_nm", 3, 1), ("Sinkage (mm)", "sinkage_m", 4, 1000))
    figure, axes = plt.subplots(2, 3, figsize=(10.5, 6), sharex=True, sharey="col", layout="constrained")
    for row, (lug, name) in enumerate(((0.01, "with 1 cm lugs, like the rover"), (0, "smooth wheel"))):
        line, dots = model["lug_m"] == lug, test[:, 0] == lug
        for axis, (title, column, k, scale) in zip(axes[row], quantities):
            axis.plot(model["slip"][line] * 100, model[column][line] * scale, color=MODEL, linewidth=2, label="Simulator")
            axis.plot(test[dots, 1] * 100, test[dots, k] * scale, "o", color=TEST, markeredgecolor="white", markersize=8,
                      label="Ding et al. (2011), measured", clip_on=False, zorder=3)
            axis.set_title(f"{title}, {name}" if axis is axes[row][0] else title)
            axis.set_xlim(0, None)
            clean(axis)
    for axis in axes[1]:
        axis.set_xlabel("Slip (%)")
    axes[0][2].legend(frameon=False, loc="upper left", labelcolor=MUTED)
    figure.savefig(IMAGES / "wheel-tests.png", dpi=130)


def craters():
    c = columns(CURVES / "craters.csv")
    figure, axis = plt.subplots(figsize=(6.4, 4.2), layout="constrained")
    axis.loglog(c["radius_m"], c["law"], color=MODEL, linewidth=2, label="Published law (Minton et al. 2019)")
    axis.loglog(c["radius_m"][::3], c["count"][::3], "o", color=TEST, markeredgecolor="white", markersize=8, label="Craters placed")
    axis.set_title("Synthesized craters in a 1.5 km square")
    axis.set_xlabel("Radius (m)")
    axis.set_ylabel("Craters larger than this")
    axis.set_xticks([1, 2, 4, 7], ["1", "2", "4", "7"])
    axis.minorticks_off()
    axis.legend(frameon=False, labelcolor=MUTED)
    clean(axis)
    figure.savefig(IMAGES / "crater-counts.png", dpi=130)


def pile():
    p = columns(CURVES / "pile.csv")
    slope = 0.7002   # tan 35 degrees
    top = (3 * 0.1 * slope ** 2 / np.pi) ** (1 / 3)
    x = np.linspace(-0.8, 0.8, 321)
    figure, axis = plt.subplots(figsize=(6.8, 3.4), layout="constrained")
    axis.plot(x, np.maximum(0, top - slope * np.abs(x)), color=MODEL, linewidth=2, label="Exact cone with 35° sides")
    axis.plot(p["distance_m"], p["height_m"], "o", color=TEST, markeredgecolor="white", markersize=6, label="Simulated pile")
    axis.set_aspect("equal")
    axis.set_ylim(-0.02, 0.5)
    axis.set_title("A slice through 0.1 m³ of poured soil")
    axis.set_xlabel("Distance from the middle (m)")
    axis.set_ylabel("Height (m)")
    axis.legend(frameon=False, labelcolor=MUTED, loc="upper right", fontsize=9)
    clean(axis)
    figure.savefig(IMAGES / "soil-pile.png", dpi=130)


def slopes():
    """Slopes of the stored tiles against NASA's slope map, away from the blended border."""
    config = json.loads(build.CONFIG.read_text())
    folder = build.ROOT / "unity/Assets/StreamingAssets/terrain"
    manifest = json.loads((folder / "manifest.json").read_text())
    level, n = manifest["levels"][0], manifest["tile_cells"]
    size = level["tiles_x"] * n + 1
    heights = np.empty((size, size))
    for row in range(level["tiles_y"]):
        for col in range(level["tiles_x"]):
            codes = np.frombuffer((folder / f"0/{level['first_x'] + col}_{level['first_y'] + row}.bytes").read_bytes(), "<u2")
            heights[row * n:(row + 1) * n + 1, col * n:(col + 1) * n + 1] = (
                level["height_min_m"] + level["height_step_m"] * codes.reshape(n + 3, n + 3)[1:-1, 1:-1])
    dy, dx = np.gradient(heights, 5.0)
    ours = np.degrees(np.arctan(np.hypot(dx, dy)))
    skip = int(config["blend_m"] / 5)
    nasa = build.Raster.read(build.DATA / config["rim"]["slope"]).heights[64 + skip:64 + size - skip, 64 + skip:64 + size - skip]
    ours = ours[skip:size - skip, skip:size - skip]
    edges = np.arange(0, 41, 1)
    figure, axis = plt.subplots(figsize=(6.8, 4), layout="constrained")
    share = lambda v: np.histogram(v, edges)[0] / v.size * 100
    axis.stairs(share(nasa), edges, color=MODEL, linewidth=2, label="NASA's slope map")
    axis.plot(edges[:-1] + 0.5, share(ours), "o", color=TEST, markeredgecolor="white", markersize=6, label="Simulator's terrain")
    axis.set_title("Slopes on the Shackleton rim map")
    axis.set_xlabel("Slope (degrees)")
    axis.set_ylabel("Share of the ground (%)")
    axis.set_xlim(0, 40)
    axis.set_ylim(0, None)
    axis.legend(frameon=False, labelcolor=MUTED)
    clean(axis)
    figure.savefig(IMAGES / "slopes.png", dpi=130)


if __name__ == "__main__":
    wheel()
    craters()
    pile()
    slopes()
