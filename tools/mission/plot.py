"""Draw the mission figures in docs/images from the CSV files that tools/mission writes.

    python -m tools.mission.plot SWEEP_CSV LIT_TELEMETRY_CSV DARK_TELEMETRY_CSV
"""
import csv
import sys
from datetime import datetime

import matplotlib.dates as dates

from tools.validate.figures import IMAGES, INK, MUTED, plt

GOOD, BAD = "#257de0", "#f47230"


def read(path):
    with open(path, newline="") as file:
        return list(csv.DictReader(file))


def when(text):
    return datetime.fromisoformat(text.replace("Z", "+00:00"))


def clean(axis):
    axis.spines[["top", "right"]].set_visible(False)


def two_missions(lit, dark):
    """The same drive on two dates: battery left, and when the panels had sunlight."""
    figure, axis = plt.subplots(figsize=(7.4, 4.2), layout="constrained")
    for path, color in ((lit, GOOD), (dark, BAD)):
        rows = read(path)
        start = when(rows[0]["utc"])
        minutes = [(when(r["utc"]) - start).total_seconds() / 60 for r in rows]
        charge = [float(r["charge_wh"]) for r in rows]
        axis.plot(minutes, charge, color=color, linewidth=2)
        passed = rows[-1]["mission"] == "Passed"
        axis.plot(minutes[-1], charge[-1], "o" if passed else "X", color=color, markersize=9, markeredgecolor="white", clip_on=False)
        text = f"{start:%d %b %Y}: " + ("delivered" if passed else "battery empty")
        middle = len(rows) * 2 // 5
        axis.annotate(text, (minutes[middle], charge[middle]), xytext=(10, 6) if passed else (-10, -10),
                      textcoords="offset points", ha="left" if passed else "right", va="bottom" if passed else "top", color=INK)
    axis.set_title("The same drive on two dates")
    axis.set_xlabel("Minutes since leaving the base")
    axis.set_ylabel("Battery (Wh)")
    axis.set_xlim(0, None)
    axis.set_ylim(0, None)
    clean(axis)
    figure.savefig(IMAGES / "mission-battery.png", dpi=130)


def sweep(path):
    """Every start date tried, and how each mission ended."""
    rows = read(path)
    levels = sorted({float(r["leave_with"]) for r in rows})
    figure, axis = plt.subplots(figsize=(9, 2.9), layout="constrained")
    for i, level in enumerate(levels):
        runs = [r for r in rows if float(r["leave_with"]) == level]
        for passed, color, marker in ((True, GOOD, "o"), (False, BAD, "X")):
            days = [when(r["start_utc"]) for r in runs if (r["result"] == "Passed") == passed]
            axis.scatter(days, [i] * len(days), color=color, marker=marker, s=34, edgecolors="white", linewidths=0.6,
                         label=("Delivered" if passed else "Failed") if i == 0 else None)
        good = sum(r["result"] == "Passed" for r in runs)
        axis.annotate(f"{good} of {len(runs)}", (1.01, i), xycoords=("axes fraction", "data"), va="center", color=INK)
    axis.set_yticks(range(len(levels)), [f"Leave at once\nwith {l:.0%} battery" if l == levels[0] else f"Charge to {l:.0%}\nfirst" for l in levels])
    axis.set_ylim(-0.6, len(levels) - 0.4)
    axis.set_title("Mission result by start date", pad=24)
    axis.xaxis.set_major_locator(dates.MonthLocator())
    axis.xaxis.set_major_formatter(dates.ConciseDateFormatter(axis.xaxis.get_major_locator()))
    axis.legend(frameon=False, ncols=2, loc="lower left", bbox_to_anchor=(0, 0.98), borderaxespad=0, labelcolor=MUTED)
    clean(axis)
    figure.savefig(IMAGES / "mission-sweep.png", dpi=130)


if __name__ == "__main__":
    if len(sys.argv) != 4:
        sys.exit(__doc__)
    IMAGES.mkdir(parents=True, exist_ok=True)
    sweep(sys.argv[1])
    two_missions(sys.argv[2], sys.argv[3])
