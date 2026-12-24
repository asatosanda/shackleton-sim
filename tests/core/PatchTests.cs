using System;
using System.Collections.Generic;
using System.Linq;
using Shackleton.Core;
using Xunit;

[Trait("Needs", "terrain")]
public class PatchTests
{
    const double X = -2687.5, Y = -6092.5;
    static readonly TerrainStore Store = RealTerrain.Open();
    static readonly LocalFrame Frame = new LocalFrame(X, Y);

    static TileId PatchAt(int level, double x, double y)
    {
        double width = Patch.Cells * Patch.Spacing(Store.Manifest, level);
        return new TileId(level, (int)Math.Floor((x - Store.Manifest.origin_x_m) / width),
                          (int)Math.Floor((y - Store.Manifest.origin_y_m) / width));
    }

    static Vec3 Vertex(Patch p, int row, int col)
    {
        int i = (row * Patch.Side + col) * 3;
        return p.Center + new Vec3(p.Positions[i], p.Positions[i + 1], p.Positions[i + 2]);
    }

    public static IEnumerable<object[]> Levels =>
        Enumerable.Range(Patch.FinestLevel, Patch.CoarsestLevel - Patch.FinestLevel + 1).Select(l => new object[] { l });

    [Theory]
    [MemberData(nameof(Levels))]
    public void NeighborsMeetWithoutGapsOrCreases(int level)
    {
        TileId id = PatchAt(level, X, Y);
        Patch left = Patch.Build(Store, Frame, id), right = Patch.Build(Store, Frame, new TileId(level, id.X + 1, id.Y));
        // Patches 20 km wide and up bend enough with the Moon to differ slightly in direction.
        double crease = level < 6 ? 0.002 : 0.005;
        for (int row = 0; row < Patch.Side; row++)
        {
            Assert.True((Vertex(left, row, Patch.Cells) - Vertex(right, row, 0)).Length < 0.002 * Math.Max(1, Patch.Spacing(Store.Manifest, level) / 10));
            for (int k = 0; k < 3; k++)
                Assert.InRange(left.Normals[(row * Patch.Side + Patch.Cells) * 3 + k] - right.Normals[row * Patch.Side * 3 + k], -crease, crease);
        }
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void FullyBlendedPatchMatchesTheCoarserOne(int level)
    {
        if (level == Patch.CoarsestLevel)
            return;
        TileId id = PatchAt(level, X, Y);
        Patch fine = Patch.Build(Store, Frame, id);
        Patch coarse = Patch.Build(Store, Frame, new TileId(level + 1, id.X >> 1, id.Y >> 1));
        for (int row = 0; row < Patch.Side; row += 2)
            for (int col = 0; col < Patch.Side; col += 2)
            {
                Vec3 blended = Vertex(fine, row, col) + new Vec3(0, 0, fine.CoarseOffsets[row * Patch.Side + col]);
                Vec3 expected = Vertex(coarse, row / 2 + (id.Y & 1) * Patch.Cells / 2, col / 2 + (id.X & 1) * Patch.Cells / 2);
                Assert.InRange((blended - expected).Length, 0, 0.02 * Math.Max(1, Patch.Spacing(Store.Manifest, level) / 40));
            }
    }

    [Fact]
    public void FinestPatchFollowsTheSimulationsGround()
    {
        // At 0.3125 m spacing every crater is fully visible, so the two must agree.
        TileId id = PatchAt(Patch.FinestLevel, X, Y);
        Patch patch = Patch.Build(Store, Frame, id);
        double spacing = Patch.Spacing(Store.Manifest, id.Level);
        double west = Store.Manifest.origin_x_m + id.X * Patch.Cells * spacing, south = Store.Manifest.origin_y_m + id.Y * Patch.Cells * spacing;
        for (int row = 0; row < Patch.Side; row += 5)
            for (int col = 0; col < Patch.Side; col += 5)
            {
                double x = west + col * spacing, y = south + row * spacing;
                Assert.InRange((Vertex(patch, row, col) - Frame.ToLocal(x, y, Store.Height(x, y))).Length, 0, 0.001);
            }
    }

    [Theory]
    [InlineData(X, Y, 2)]
    [InlineData(X, Y, 3000)]
    [InlineData(-8600, -14600, 2)]
    [InlineData(20000, 9000, 10)]
    public void SelectionCoversEverythingOnce(double x, double y, double above)
    {
        var selector = new PatchSelector(Store);
        selector.Select(x, y, above, _ => true);
        Assert.Empty(selector.Wanted);
        // Areas in units of the finest patch: full coverage without overlap fills the top level exactly.
        long area = selector.Draw.Sum(id => 1L << (2 * (id.Level - Patch.FinestLevel)));
        Assert.Equal(64L << (2 * (Patch.CoarsestLevel - Patch.FinestLevel)), area);
        Assert.Equal(selector.Draw.Count, selector.Draw.Distinct().Count());
        var drawn = new HashSet<TileId>(selector.Draw);
        foreach (TileId id in selector.Draw)
            for (var up = new TileId(id.Level + 1, id.X >> 1, id.Y >> 1); up.Level <= Patch.CoarsestLevel; up = new TileId(up.Level + 1, up.X >> 1, up.Y >> 1))
                Assert.DoesNotContain(up, drawn);
        Assert.InRange(selector.Draw.Count, 64, 700);
    }

    [Fact]
    public void KeepsThePatchUntilAllItsChildrenAreReady()
    {
        var selector = new PatchSelector(Store);
        var ready = new HashSet<TileId>();
        long full = 64L << (2 * (Patch.CoarsestLevel - Patch.FinestLevel));
        for (int pass = 0; pass < 1000; pass++)
        {
            selector.Select(X, Y, 2, ready.Contains);
            if (ready.Count >= 64)
                Assert.Equal(full, selector.Draw.Sum(id => 1L << (2 * (id.Level - Patch.FinestLevel))));
            if (selector.Wanted.Count == 0)
                return;
            foreach (TileId id in selector.Wanted.Take(3).ToList())
                ready.Add(id);
        }
        Assert.Fail("Selection never settled.");
    }
}
