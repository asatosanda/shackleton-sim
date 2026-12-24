using System;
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
        TerrainStore store = RealTerrain.Open();
        TerrainTile Load(int level, int x, int y) => store.Get(new TileId(level, x, y));

        // Pixel centers in Site04_final_adj_5mpp_surf.tif, read with rasterio.
        AssertClose(771.043, Load(0, 5, 5).Sample(-1002.5, -7002.5));
        AssertClose(-1463.743, Load(0, 9, 3).Sample(3997.5, -10002.5));
        AssertClose(565.232, Load(0, 2, 9).Sample(-5002.5, -2002.5));
    }

    // Half of the 0.071 m storage step, plus rounding of the expected values.
    static void AssertClose(double expected, double actual) =>
        Assert.InRange(actual, expected - 0.037, expected + 0.037);
}
