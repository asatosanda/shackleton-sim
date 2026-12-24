"""Turn the NASA height maps into tiles the simulator can load.

    python -m tools.terrain.build

See docs/design/terrain-import.md for the method and its limits.
"""
import argparse
import hashlib
import json
import math
from pathlib import Path

import numpy as np
import rasterio
from rasterio.windows import from_bounds

from tools.terrain.fetch import fetch_whole, fetch_window

ROOT = Path(__file__).resolve().parents[2]
CONFIG = Path(__file__).with_name("config.json")
DATA = ROOT / "data"
OUTPUT = ROOT / "unity" / "Assets" / "StreamingAssets" / "terrain"


class Raster:
    """Heights at pixel centers, with row 0 at the south edge."""

    def __init__(self, heights, spacing, x0, y0):
        self.heights, self.spacing, self.x0, self.y0 = heights, spacing, x0, y0

    @classmethod
    def read(cls, path, bounds=None):
        with rasterio.open(path) as source:
            window = None
            if bounds:
                window = from_bounds(*bounds, source.transform).round_offsets().round_lengths()
            heights = source.read(1, window=window)[::-1].astype(np.float64)
            left, bottom, _, _ = source.window_bounds(window) if window else source.bounds
            res = source.res[0]
        if not np.isfinite(heights).all():
            raise ValueError(f"{path} has missing heights in the requested area")
        return cls(heights, res, left + res / 2, bottom + res / 2)

    def coarsen(self, factor):
        """Average factor x factor blocks."""
        if factor == 1:
            return self
        rows, cols = (n // factor * factor for n in self.heights.shape)
        blocks = self.heights[:rows, :cols].reshape(rows // factor, factor, cols // factor, factor)
        shift = (factor - 1) / 2 * self.spacing
        return Raster(blocks.mean((1, 3)), self.spacing * factor, self.x0 + shift, self.y0 + shift)

    def sample(self, xs, ys):
        """Bilinear heights on the grid ys x xs. Points outside are clamped to the edge."""
        def axis(values, start, count):
            position = np.clip((values - start) / self.spacing, 0, count - 1)
            low = np.minimum(position.astype(int), count - 2)
            return low, position - low
        row, v = axis(ys, self.y0, self.heights.shape[0])
        col, u = axis(xs, self.x0, self.heights.shape[1])
        south = self.heights[np.ix_(row, col)] * (1 - u) + self.heights[np.ix_(row, col + 1)] * u
        north = self.heights[np.ix_(row + 1, col)] * (1 - u) + self.heights[np.ix_(row + 1, col + 1)] * u
        return south * (1 - v)[:, None] + north * v[:, None]


def rim_weight(xs, ys, box, blend):
    """1 inside the rim box, falling smoothly to 0 at its edge over `blend` meters."""
    def ramp(values, low, high):
        t = np.clip(np.minimum(values - low, high - values) / blend, 0, 1)
        return t * t * (3 - 2 * t)
    return ramp(ys, box[1], box[3])[:, None] * ramp(xs, box[0], box[2])[None, :]


def level_axes(config, level, border=0):
    cells, spacing = config["tile_cells"], level["spacing_m"]
    return [config["origin_m"][a]
            + (level["first_tile"][a] * cells
               + np.arange(-border, level["tiles"][a] * cells + 1 + border)) * spacing
            for a in (0, 1)]


def level_heights(config, level, rim, region, far):
    """Heights for a whole level, plus one extra sample on every side."""
    xs, ys = level_axes(config, level, border=1)
    spacing = level["spacing_m"]
    if level.get("source") == "far":
        return far.coarsen(round(spacing / far.spacing)).sample(xs, ys)
    finest = level_axes(config, config["levels"][0])
    box = (finest[0][0], finest[1][0], finest[0][-1], finest[1][-1])
    weight = rim_weight(xs, ys, box, config["blend_m"])
    fine = rim.coarsen(max(1, round(spacing / rim.spacing))).sample(xs, ys)
    coarse = region.coarsen(max(1, round(spacing / region.spacing))).sample(xs, ys)
    return weight * fine + (1 - weight) * coarse


def write_level(output, index, level, heights, cells):
    """Write tiles as little-endian uint16, south row first.

    Each tile holds its own cells + 1 samples a side, plus a one-sample border so that
    its surface normals match its neighbors'.
    """
    low, high = float(heights.min()), float(heights.max())
    # Multiples of 1/1024 m are exact in both JSON and binary, so every reader gets the same heights.
    low = math.floor(low * 1024) / 1024
    step = math.ceil((high - low) / 65535 * 1024) / 1024
    codes = np.rint((heights - low) / step).astype("<u2")
    folder = output / str(index)
    folder.mkdir(parents=True, exist_ok=True)
    for row in range(level["tiles"][1]):
        for col in range(level["tiles"][0]):
            tile = codes[row * cells:(row + 1) * cells + 3, col * cells:(col + 1) * cells + 3]
            x, y = level["first_tile"][0] + col, level["first_tile"][1] + row
            (folder / f"{x}_{y}.bytes").write_bytes(tile.tobytes())
    return {**level, "height_min_m": low, "height_step_m": step}


def finest_digest(output, config, info):
    """Identify the ground a recording was made on."""
    digest = hashlib.sha256(json.dumps([config["origin_m"], info]).encode())
    for path in sorted((output / "0").glob("*.bytes")):
        digest.update(path.name.encode() + path.read_bytes())
    return digest.hexdigest()[:16]


def source_bounds(config, source):
    """The area needed from "region" or "far", with room for the border."""
    levels = [level for level in config["levels"] if level.get("source", "region") == source]
    axes = [level_axes(config, level) for level in levels]
    pad = 3 * max(level["spacing_m"] for level in levels)
    return (min(a[0][0] for a in axes) - pad, min(a[1][0] for a in axes) - pad,
            max(a[0][-1] for a in axes) + pad, max(a[1][-1] for a in axes) + pad)


def fetch_sources(config, data=DATA):
    rim = {name: fetch_whole(config["rim"]["base_url"] + name, data / name, digest)
           for name, digest in config["rim"]["files"].items()}
    wide = [fetch_window(config[name]["url"], data / Path(config[name]["url"]).name,
                         config[name]["size"], source_bounds(config, name))
            for name in ("region", "far")]
    return rim[config["rim"]["height"]], rim[config["rim"]["slope"]], *wide


def build(config, output=OUTPUT, data=DATA):
    rim_path, _, region_path, far_path = fetch_sources(config, data)
    rim = Raster.read(rim_path)
    region = Raster.read(region_path, source_bounds(config, "region"))
    far = Raster.read(far_path, source_bounds(config, "far"))
    levels = [write_level(output, i, level, level_heights(config, level, rim, region, far),
                          config["tile_cells"])
              for i, level in enumerate(config["levels"])]
    manifest = {
        "origin_x_m": config["origin_m"][0], "origin_y_m": config["origin_m"][1],
        "digest": finest_digest(output, config, levels[0]),
        "tile_cells": config["tile_cells"], "moon_radius_m": 1737400.0,
        "levels": [{"spacing_m": l["spacing_m"],
                    "first_x": l["first_tile"][0], "first_y": l["first_tile"][1],
                    "tiles_x": l["tiles"][0], "tiles_y": l["tiles"][1],
                    "height_min_m": l["height_min_m"], "height_step_m": l["height_step_m"]}
                   for l in levels],
    }
    (output / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
    return manifest


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--output", type=Path, default=OUTPUT)
    result = build(json.loads(CONFIG.read_text()), parser.parse_args().output)
    count = sum(l["tiles_x"] * l["tiles_y"] for l in result["levels"])
    print(f"Wrote {count} tiles in {len(result['levels'])} levels.")
