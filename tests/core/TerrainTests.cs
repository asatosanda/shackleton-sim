using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Shackleton.Core;
using Xunit;

public class TerrainTests
{
    static readonly TerrainManifest Small = new TerrainManifest
    {
        origin_x_m = 100, origin_y_m = 200, tile_cells = 2,
        levels = new[]
        {
            new TerrainLevel { spacing_m = 5, height_min_m = -10, height_step_m = 0.5,
                               first_x = -1, first_y = 0, tiles_x = 2, tiles_y = 1 }
        }
    };

    // A 3 x 3 tile with its border: the code at row r and column c is 256 (r + 1) + c + 1.
    static readonly byte[] Data = MakeTile();

    static byte[] MakeTile()
    {
        var data = new byte[5 * 5 * 2];
        for (int i = 0; i < 25; i++)
            (data[2 * i], data[2 * i + 1]) = ((byte)(i % 5), (byte)(i / 5));
        return data;
    }

    [Fact]
    public void ReadsLittleEndianHeightsFromTheSouthWestCorner()
    {
        var tile = new TerrainTile(Small, 0, -1, 0, Data);
        Assert.Equal(90, tile.West);
        Assert.Equal(200, tile.South);
        Assert.Equal(-10, tile.HeightAt(-1, -1));
        Assert.Equal(118.5, tile.HeightAt(0, 0));
        Assert.Equal(119, tile.HeightAt(0, 1));
        Assert.Equal(246.5, tile.HeightAt(1, 0));
        Assert.Equal(118.75 + 64, tile.Sample(92.5, 202.5), 9);
        Assert.Equal(tile.HeightAt(2, 2), tile.Sample(100, 210), 9);
    }

    [Fact]
    public void RejectsBadTiles()
    {
        Assert.Throws<ArgumentException>(() => new TerrainTile(Small, 0, 1, 0, Data));
        Assert.Throws<ArgumentException>(() => new TerrainTile(Small, 0, 0, 0, new byte[4]));
        var tile = new TerrainTile(Small, 0, 0, 0, Data);
        Assert.Throws<ArgumentOutOfRangeException>(() => tile.Sample(99, 205));
        Assert.Throws<ArgumentOutOfRangeException>(() => tile.Sample(double.NaN, 205));
    }

    // Reads the real tiles, so build them first: python -m tools.terrain.build
    [Fact]
    [Trait("Needs", "terrain")]
    public void RealTilesMatchHeightsReadByPython()
    {
        string root = Path.Combine(SourceFolder(), "../../unity/Assets/StreamingAssets/terrain");
        var manifest = JsonSerializer.Deserialize<TerrainManifest>(
            File.ReadAllText(Path.Combine(root, "manifest.json")),
            new JsonSerializerOptions { IncludeFields = true });
        TerrainTile Load(int level, int x, int y) => new TerrainTile(
            manifest, level, x, y, File.ReadAllBytes(Path.Combine(root, $"{level}/{x}_{y}.bytes")));

        // Pixel centers in Site04_final_adj_5mpp_surf.tif, read with rasterio.
        AssertClose(771.043, Load(0, 5, 5).Sample(-1002.5, -7002.5));
        AssertClose(-1463.743, Load(0, 9, 3).Sample(3997.5, -10002.5));
        AssertClose(565.232, Load(0, 2, 9).Sample(-5002.5, -2002.5));
    }

    // Half of the 0.071 m storage step, plus rounding of the expected values.
    static void AssertClose(double expected, double actual) =>
        Assert.InRange(actual, expected - 0.037, expected + 0.037);

    static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path);

    static readonly TerrainManifest TwoLevels = new TerrainManifest
    {
        tile_cells = 10,
        levels = new[]
        {
            new TerrainLevel { spacing_m = 1, first_x = 0, first_y = 0, tiles_x = 4, tiles_y = 4 },
            new TerrainLevel { spacing_m = 2, first_x = -1, first_y = -1, tiles_x = 4, tiles_y = 4 }
        }
    };

    [Theory]
    [InlineData(5, 5)]
    [InlineData(20, 20)]
    [InlineData(-19, 55)]
    public void SelectionCoversTheAreaOnce(double x, double y)
    {
        var tiles = TerrainSelector.Select(TwoLevels, x, y, 0.5);
        for (double px = -19; px < 60; px += 2)
            for (double py = -19; py < 60; py += 2)
            {
                int hits = 0;
                foreach (TileId t in tiles)
                {
                    double size = t.Level == 0 ? 10 : 20;
                    if (px >= t.X * size && px < (t.X + 1) * size && py >= t.Y * size && py < (t.Y + 1) * size)
                        hits++;
                }
                Assert.Equal(1, hits);
            }
    }

    [Fact]
    public void SelectionUsesFineTilesOnlyNearby()
    {
        var tiles = TerrainSelector.Select(TwoLevels, 5, 5, 0.25);
        Assert.Contains(new TileId(0, 0, 0), tiles);
        Assert.Contains(new TileId(1, 1, 1), tiles);
        Assert.DoesNotContain(new TileId(1, 0, 0), tiles);
    }
}
