"""Fast checks on made-up terrain. These need no download."""
import numpy as np

from tools.terrain.build import Raster, rim_weight, write_level


def plane(spacing=5.0, n=64):
    xs = ys = np.arange(n) * spacing
    return Raster(0.3 * xs[None, :] - 0.2 * ys[:, None] + 7, spacing, 0.0, 0.0)


def test_sampling_is_exact_on_a_plane():
    xs, ys = np.array([1.0, 17.3, 200.0]), np.array([0.0, 99.9])
    expected = 0.3 * xs[None, :] - 0.2 * ys[:, None] + 7
    np.testing.assert_allclose(plane().sample(xs, ys), expected, atol=1e-9)


def test_coarsening_keeps_a_plane_in_place():
    xs = ys = np.array([30.0, 111.0])
    np.testing.assert_allclose(plane().coarsen(4).sample(xs, ys), plane().sample(xs, ys), atol=1e-9)


def test_rim_weight_is_zero_at_the_edge_and_one_inside():
    axis = np.array([0.0, 50.0, 100.0, 500.0, 1000.0])
    weight = rim_weight(axis, axis, (0, 0, 1000, 1000), 100)
    assert weight[0].max() == 0 and weight[:, -1].max() == 0
    assert weight[3, 3] == 1 and 0 < weight[1, 3] < 1


def test_tiles_overlap_and_round_to_half_a_step(tmp_path):
    level = {"spacing_m": 5, "first_tile": [-1, 0], "tiles": [2, 1]}
    heights = np.random.default_rng(1).uniform(-50, 90, (11, 19))
    info = write_level(tmp_path, 0, level, heights, 8)
    west, east = (np.frombuffer((tmp_path / "0" / f"{x}_0.bytes").read_bytes(), "<u2").reshape(11, 11)
                  for x in (-1, 0))
    # The shared edge and one sample either side of it appear in both tiles.
    np.testing.assert_array_equal(west[:, -3:], east[:, :3])
    decoded = info["height_min_m"] + info["height_step_m"] * west
    assert np.abs(decoded - heights[:, :11]).max() <= info["height_step_m"] / 2 + 1e-9
