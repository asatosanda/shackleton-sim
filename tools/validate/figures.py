"""Draw the figures in docs/images. Run tools/illumination "average" and "month" first.

    python -m tools.validate.figures
"""
import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.colors import LinearSegmentedColormap

from tools.terrain.build import DATA, ROOT
from tools.validate.illumination import compare, load

IMAGES = ROOT / "docs/images"
INK, MUTED = "#191919", "#666666"
SUN = LinearSegmentedColormap.from_list("sun", ["#0b1f3f", "#257de0", "#ffffff"])
DIFFERENCE = LinearSegmentedColormap.from_list("difference", ["#257de0", "#e6e6e6", "#f47230"])

plt.rcParams.update({"font.size": 10, "text.color": INK, "axes.labelcolor": MUTED, "axes.edgecolor": "#cccccc",
                     "xtick.color": MUTED, "ytick.color": MUTED, "axes.titlesize": 11, "axes.titlelocation": "left"})


def show(axis, values, bounds, title, **style):
    image = axis.imshow(values, extent=[b / 1000 for b in bounds], **style)
    axis.set_title(title)
    axis.set_xlabel("Map x (km)")
    return image


def average():
    c = compare(DATA / "illumination/average", 60)
    x, y = c["xs"], c["ys"]
    bounds = (x[0] - 30, x[-1] + 30, y[-1] - 30, y[0] + 30)
    figure, axes = plt.subplots(1, 3, figsize=(13, 4.6), sharey=True, layout="constrained")
    show(axes[0], c["nasa"] * 100, bounds, "NASA, average sunlight", cmap=SUN, vmin=0, vmax=60)
    lit = show(axes[1], c["ours"] * 100, bounds, "This simulator", cmap=SUN, vmin=0, vmax=60)
    off = show(axes[2], (c["ours"] - c["nasa"]) * 100, bounds, "Simulator minus NASA", cmap=DIFFERENCE, vmin=-20, vmax=20)
    axes[0].set_ylabel("Map y (km)")
    figure.colorbar(lit, ax=axes[:2], label="Share of the Sun visible (%)", shrink=0.85, extend="max")
    figure.colorbar(off, ax=axes[2], label="Percentage points", shrink=0.85, extend="both")
    figure.savefig(IMAGES / "average-sunlight.png", dpi=130)


def lunar_day():
    values, west, south, spacing = load(DATA / "illumination/month", 10)
    size = (values.shape[0] - 1) * spacing
    figure, axis = plt.subplots(figsize=(6.6, 5.6), layout="constrained")
    image = show(axis, values * 100, (west, west + size, south, south + size),
                 "Sunlight over one lunar day, from 10 December 2026", cmap=SUN, vmin=0, vmax=100, origin="lower")
    axis.set_ylabel("Map y (km)")
    axis.plot(-2.6875, -6.0925, "o", color="#f47230", markeredgecolor="white", markersize=8)
    axis.annotate("Start", (-2.6875, -6.0925), xytext=(8, 6), textcoords="offset points", color=INK,
                  bbox={"facecolor": "white", "edgecolor": "none", "pad": 1.5})
    figure.colorbar(image, label="Share of the Sun visible (%)", shrink=0.9)
    figure.savefig(IMAGES / "lunar-day.png", dpi=130)


if __name__ == "__main__":
    IMAGES.mkdir(parents=True, exist_ok=True)
    average()
    lunar_day()
