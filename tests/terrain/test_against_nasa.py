"""Compare the finished tiles with NASA's maps. Downloads about 250 MB on first run."""
import json

import numpy as np
import pytest

from tools.terrain import build

pytestmark = pytest.mark.nasa
CONFIG = json.loads(build.CONFIG.read_text())


@pytest.fixture(scope="module")
def tiles(tmp_path_factory):
    output = tmp_path_factory.mktemp("terrain")
    return output, build.build(CONFIG, output)


def load_level(tiles, index):
    output, manifest = tiles
    level, n = manifest["levels"][index], manifest["tile_cells"]
    heights = np.empty((level["tiles_y"] * n + 1, level["tiles_x"] * n + 1))
    for row in range(level["tiles_y"]):
        for col in range(level["tiles_x"]):
            name = f"{level['first_x'] + col}_{level['first_y'] + row}.bytes"
            codes = np.frombuffer((output / str(index) / name).read_bytes(), "<u2")
            heights[row * n:(row + 1) * n + 1, col * n:(col + 1) * n + 1] = (
                level["height_min_m"]
                + level["height_step_m"] * codes.reshape(n + 3, n + 3)[1:-1, 1:-1])
    return heights, level


def rim_interior():
    """Slices of the NASA rim grid and of level 0 that skip the blended border."""
    skip = int(CONFIG["blend_m"] / 5)
    size = CONFIG["levels"][0]["tiles"][0] * CONFIG["tile_cells"] + 1
    level = slice(skip, size - skip)
    return slice(64 + skip, 64 + size - skip), level


def test_heights_match_the_rim_map(tiles):
    heights, level = load_level(tiles, 0)
    source = build.Raster.read(build.DATA / CONFIG["rim"]["height"]).heights
    nasa, ours = rim_interior()
    error = np.abs(heights[ours, ours] - source[nasa, nasa]).max()
    print(f"\nLargest height error: {error:.4f} m")
    assert error <= level["height_step_m"] / 2 + 1e-6


def test_slopes_match_nasas_slope_map(tiles):
    heights, _ = load_level(tiles, 0)
    dy, dx = np.gradient(heights, 5.0)
    slope = np.degrees(np.arctan(np.hypot(dx, dy)))
    published = build.Raster.read(build.DATA / CONFIG["rim"]["slope"]).heights
    nasa, ours = rim_interior()
    error = np.abs(slope[ours, ours] - published[nasa, nasa])
    print(f"\nSlope difference: median {np.median(error):.3f} deg, 99th percentile "
          f"{np.percentile(error, 99):.3f} deg, max {error.max():.3f} deg")
    assert np.percentile(error, 99) < 0.6


@pytest.mark.parametrize("index", [1, 2, 3, 4, 5])
def test_levels_agree_with_each_other(tiles, index):
    """A coarse level should follow the finer one closely where both exist."""
    fine, f = load_level(tiles, index - 1)
    coarse, c = load_level(tiles, index)
    n = CONFIG["tile_cells"]
    col, row = ((f[k] - 2 * c[k]) * n // 2 for k in ("first_x", "first_y"))
    rows, cols = (s // 2 + 1 for s in fine.shape)
    difference = fine[::2, ::2] - coarse[row:row + rows, col:col + cols]
    print(f"\nLevel {index}: median offset {np.median(difference):.3f} m, "
          f"99th percentile {np.percentile(np.abs(difference), 99):.2f} m")
    assert abs(np.median(difference)) < 0.2
