using System;
using System.IO;
using Shackleton.Core;
using Xunit;

public class SunTests
{
    const double Degree = Math.PI / 180;

    [Fact]
    [Trait("Needs", "terrain")]
    public void InterpolationMatchesTheEphemeris()
    {
        // Written by tests/core/make_sun_cases.py, straight from JPL's DE440 between table rows.
        SunTable table = RealTerrain.Sun();
        double worst = 0;
        foreach (string line in File.ReadAllLines(RealTerrain.TestFile("sun-cases.csv")))
        {
            string[] p = line.Split(',');
            double N(int i) => double.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
            var utc = DateTime.Parse(p[0], null, System.Globalization.DateTimeStyles.AdjustToUniversal
                                                 | System.Globalization.DateTimeStyles.AssumeUniversal);
            SunState s = table.At(utc);
            worst = Math.Max(worst, (s.Sun - new Vec3(N(1), N(2), N(3))).Length);
            Assert.InRange((s.Earth - new Vec3(N(4), N(5), N(6))).Length, 0, 2e-5);
            Assert.InRange(s.Radius - N(7), -1e-8, 1e-8);
        }
        Assert.True(worst / Degree < 0.0001, $"{worst / Degree} degrees");
    }

    static readonly SunState East = new SunState(
        // Along map x (Moon-fixed y), 10 degrees above the horizon at the south pole.
        new Vec3(0, Math.Cos(10 * Degree), -Math.Sin(10 * Degree)), new Vec3(1, 0, 0), 0.0046);

    static ShadowGrid Swept(Func<double, double, double> height, SunState sun, int side = 201, double spacing = 5)
    {
        var grid = new ShadowGrid(side, spacing, null);
        grid.MoveTo(-(side - 1) * spacing / 2, -(side - 1) * spacing / 2);
        for (int row = 0, i = 0; row < side; row++)
            for (int col = 0; col < side; col++, i++)
                grid.Heights[i] = (float)height(grid.West + col * spacing, grid.South + row * spacing);
        grid.Begin(sun);
        while (!grid.Advance(7)) { }
        return grid;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    [InlineData(45)]
    [InlineData(120)]
    [InlineData(200)]
    [InlineData(300)]
    public void WallCastsAShadowOfTheRightLength(double bearing)
    {
        // A 20 m wall across the sun's direction. Its shadow is 20 / tan(10 degrees) = 113.4 m long.
        double ux = Math.Cos(bearing * Degree), uy = Math.Sin(bearing * Degree);
        var sun = new SunState(new Vec3(uy * Math.Cos(10 * Degree), ux * Math.Cos(10 * Degree), -Math.Sin(10 * Degree)), new Vec3(1, 0, 0), 0.0046);
        ShadowGrid grid = Swept((x, y) => Math.Abs(x * ux + y * uy) < 5 ? 20 : 0, sun);
        Assert.Equal(1, grid.Sample(ux * 30, uy * 30));
        Assert.Equal(0, grid.Sample(-ux * 60, -uy * 60));
        Assert.True(grid.Sample(-ux * 95, -uy * 95) < 0.1);
        Assert.True(grid.Sample(-ux * 135, -uy * 135) > 0.9);
    }

    [Fact]
    public void HalfTheDiskShowsWhenTheCenterIsOnTheHorizon()
    {
        // One ridge at the sun-side edge, sized so the ray through the Sun's center grazes x = 0.
        double top = 500 * Math.Tan(10 * Degree);
        ShadowGrid grid = Swept((x, y) => x > 499 ? top : 0, East);
        Assert.InRange(grid.Sample(0, 0), 0.4, 0.6);
    }

    [Fact]
    public void MoonCurvatureHidesDistantGround()
    {
        // With the Sun 0.8 degrees down at the pole, a smooth Moon is lit only far toward the Sun.
        var sun = new SunState(new Vec3(0, Math.Cos(0.8 * Degree), Math.Sin(0.8 * Degree)), new Vec3(1, 0, 0), 0.0046);
        ShadowGrid grid = Swept((x, y) => 0, sun, 401, 160);
        double edge = 0.8 * Degree * PolarMap.MoonRadius;   // 24.3 km
        Assert.Equal(0, grid.Sample(edge - 9000, 0));
        Assert.Equal(1, grid.Sample(edge + 7800, 0));
    }
}
